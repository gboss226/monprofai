using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Home;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Admin;

/// <param name="OffsetMinutes">The browser's time-zone offset (<c>Date.getTimezoneOffset()</c>): days are the admin's days.</param>
public sealed record GetAdminStatsQuery(int OffsetMinutes) : IRequest<AdminStatsDto>;

/// <summary>Whether the app is used, and what the AI costs.</summary>
/// <param name="Days">The last <see cref="AdminStatsRules.Days"/> days, oldest first.</param>
public sealed record AdminStatsDto(
    AdminSummaryDto Summary,
    IReadOnlyList<AdminDayDto> Days,
    IReadOnlyList<AdminModelCostDto> Models);

/// <param name="Students">Active student accounts.</param>
/// <param name="ActiveToday">Students who sent at least one message today (7 days, 30 days for the others).</param>
/// <param name="CostPerActiveStudent">Cost of the last 30 days divided by the students active over them; null with none.</param>
/// <param name="CostMonthEstimate">The mean cost of the last 7 days, over 30 days.</param>
/// <param name="UnpricedCalls">AI calls of the last 30 days whose model has no price: their cost is not counted.</param>
public sealed record AdminSummaryDto(
    int Students,
    int NewStudents7,
    int ActiveToday,
    int Active7,
    int Active30,
    int SessionsToday,
    int Sessions7,
    int Sessions30,
    decimal CostToday,
    decimal Cost7,
    decimal Cost30,
    decimal? CostPerActiveStudent,
    decimal CostMonthEstimate,
    int UnpricedCalls);

/// <param name="Sessions">Courses or chats with at least one message from the student that day.</param>
public sealed record AdminDayDto(
    DateOnly Date, int ActiveStudents, int Sessions, int Messages, int NewStudents, decimal Cost, int AiCalls);

/// <summary>What one model (or voice) used and cost over the last 30 days.</summary>
public sealed record AdminModelCostDto(
    string Provider,
    string Model,
    string Kind,
    int Calls,
    long InputTokens,
    long CacheReadTokens,
    long CacheWriteTokens,
    long OutputTokens,
    long Characters,
    decimal Cost,
    int UnpricedCalls);

public class GetAdminStatsQueryHandler(IAdminStatsRepository stats) : IRequestHandler<GetAdminStatsQuery, AdminStatsDto>
{
    public async Task<AdminStatsDto> Handle(GetAdminStatsQuery request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        // One day more than shown: the oldest local day may start before 30 × 24 h ago.
        var from = now.AddDays(-(AdminStatsRules.Days + 1));
        var messages = await stats.ListStudentMessagesAsync(from, ct);
        var usage = await stats.ListAiUsageAsync(from, ct);
        var signups = await stats.ListStudentSignupsAsync(ct);
        return AdminStatsRules.Build(now, request.OffsetMinutes, messages, usage, signups);
    }
}

/// <summary>The counts of the administrator's page, from the raw rows (pure, so it can be tested).</summary>
public static class AdminStatsRules
{
    public const int Days = 30;

    public static AdminStatsDto Build(
        DateTime nowUtc,
        int offsetMinutes,
        IReadOnlyList<StudentMessageRow> messages,
        IReadOnlyList<AiUsage> usage,
        IReadOnlyList<DateTime> signups)
    {
        DateOnly Day(DateTime utc) => DateOnly.FromDateTime(HomeRules.ToLocal(utc, offsetMinutes));

        var today = Day(nowUtc);
        var first = today.AddDays(-(Days - 1));
        bool Shown(DateOnly day) => day >= first && day <= today;

        var shownMessages = messages.Select(m => (Day: Day(m.CreatedAt), m.UserId, m.ConversationId)).Where(m => Shown(m.Day)).ToList();
        var shownUsage = usage.Select(u => (Day: Day(u.CreatedAt), Usage: u)).Where(u => Shown(u.Day)).ToList();
        var shownSignups = signups.Select(Day).Where(Shown).ToList();

        var messagesByDay = shownMessages.ToLookup(m => m.Day);
        var usageByDay = shownUsage.ToLookup(u => u.Day);
        var days = Enumerable.Range(0, Days).Select(i => first.AddDays(i)).Select(day =>
        {
            var dayMessages = messagesByDay[day].ToList();
            var dayUsage = usageByDay[day].ToList();
            return new AdminDayDto(
                day,
                dayMessages.Select(m => m.UserId).Distinct().Count(),
                dayMessages.Select(m => m.ConversationId).Distinct().Count(),
                dayMessages.Count,
                shownSignups.Count(s => s == day),
                Round(dayUsage.Sum(u => u.Usage.CostUsd ?? 0m)),
                dayUsage.Count);
        }).ToList();

        // Over a period: distinct students, and a session counted once per day it was worked on.
        int Active(int lastDays) => shownMessages.Where(m => m.Day > today.AddDays(-lastDays)).Select(m => m.UserId).Distinct().Count();
        int Sessions(int lastDays) => days.Where(d => d.Date > today.AddDays(-lastDays)).Sum(d => d.Sessions);
        decimal Cost(int lastDays) => days.Where(d => d.Date > today.AddDays(-lastDays)).Sum(d => d.Cost);

        var active30 = Active(Days);
        var cost30 = Cost(Days);
        var summary = new AdminSummaryDto(
            Students: signups.Count,
            NewStudents7: shownSignups.Count(s => s > today.AddDays(-7)),
            ActiveToday: Active(1),
            Active7: Active(7),
            Active30: active30,
            SessionsToday: Sessions(1),
            Sessions7: Sessions(7),
            Sessions30: Sessions(Days),
            CostToday: Cost(1),
            Cost7: Cost(7),
            Cost30: cost30,
            CostPerActiveStudent: active30 == 0 ? null : Round(cost30 / active30),
            CostMonthEstimate: Round(Cost(7) / 7m * 30m),
            UnpricedCalls: shownUsage.Count(u => u.Usage.CostUsd is null));

        var models = shownUsage
            .GroupBy(u => (u.Usage.Provider, u.Usage.Model, u.Usage.Kind))
            .Select(g => new AdminModelCostDto(
                g.Key.Provider,
                g.Key.Model,
                g.Key.Kind.ToString(),
                g.Count(),
                g.Sum(u => u.Usage.InputTokens),
                g.Sum(u => u.Usage.CacheReadTokens),
                g.Sum(u => u.Usage.CacheWriteTokens),
                g.Sum(u => u.Usage.OutputTokens),
                g.Sum(u => u.Usage.Characters),
                Round(g.Sum(u => u.Usage.CostUsd ?? 0m)),
                g.Count(u => u.Usage.CostUsd is null)))
            .OrderByDescending(m => m.Cost).ThenByDescending(m => m.Calls)
            .ToList();

        return new AdminStatsDto(summary, days, models);
    }

    /// <summary>To the hundredth of a cent: small calls stay visible, totals stay readable.</summary>
    private static decimal Round(decimal dollars) => Math.Round(dollars, 4, MidpointRounding.AwayFromZero);
}
