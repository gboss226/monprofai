using System.Text.Json;
using System.Text.RegularExpressions;

namespace MonProfAI.Application.UseCases.Home;

/// <summary>The small computations of the home page, pure and tested.</summary>
public static class HomeRules
{
    /// <summary>Two messages further apart than this are two sessions: the pause is not study time.</summary>
    public static readonly TimeSpan MaxGap = TimeSpan.FromMinutes(10);

    /// <summary>What a single message is worth (reading the answer, thinking) when nothing follows it.</summary>
    public static readonly TimeSpan PerMessage = TimeSpan.FromMinutes(1);

    /// <summary>The student's local time, from the browser's offset (minutes, UTC − local, as <c>Date.getTimezoneOffset</c>).</summary>
    public static DateTime ToLocal(DateTime utc, int offsetMinutes) => utc.AddMinutes(-offsetMinutes);

    /// <summary>Monday of the week of <paramref name="day"/>.</summary>
    public static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>
    /// Minutes of study per day of the week starting on <paramref name="monday"/>, from the times of the messages:
    /// the gaps between messages close enough to belong to one session, plus a minute for the last one of a session.
    /// </summary>
    public static int[] MinutesPerDay(IEnumerable<DateTime> utcTimes, int offsetMinutes, DateOnly monday)
    {
        var seconds = new double[7];
        var times = utcTimes.Select(t => ToLocal(t, offsetMinutes)).OrderBy(t => t).ToList();
        for (var i = 0; i < times.Count; i++)
        {
            var day = DateOnly.FromDateTime(times[i]).DayNumber - monday.DayNumber;
            if (day is < 0 or > 6)
                continue;
            var gap = i + 1 < times.Count ? times[i + 1] - times[i] : TimeSpan.MaxValue;
            seconds[day] += (gap <= MaxGap ? gap : PerMessage).TotalSeconds;
        }
        return seconds.Select(s => (int)Math.Round(s / 60)).ToArray();
    }

    /// <summary>How far back the series of days in a row is looked for: a year.</summary>
    public const int StreakLookbackDays = 366;

    /// <summary>
    /// Days of work in a row, in the student's local time: the days with at least one message, counted back from today,
    /// or from yesterday when nothing was done yet today (the series is not lost before the day is over). Weeks do not
    /// matter: a series started on a Friday goes on past Monday.
    /// </summary>
    public static int Streak(IEnumerable<DateTime> utcTimes, int offsetMinutes, DateOnly today)
    {
        var days = utcTimes.Select(t => DateOnly.FromDateTime(ToLocal(t, offsetMinutes))).ToHashSet();
        var day = days.Contains(today) ? today : today.AddDays(-1);
        var count = 0;
        while (days.Contains(day))
        {
            count++;
            day = day.AddDays(-1);
        }
        return count;
    }

    /// <summary>Minutes spent in one course, from the times of its messages (same rule as <see cref="MinutesPerDay"/>).</summary>
    public static int SessionMinutes(IEnumerable<DateTime> times)
    {
        var ordered = times.OrderBy(t => t).ToList();
        var seconds = 0.0;
        for (var i = 0; i < ordered.Count; i++)
        {
            var gap = i + 1 < ordered.Count ? ordered[i + 1] - ordered[i] : TimeSpan.MaxValue;
            seconds += (gap <= MaxGap ? gap : PerMessage).TotalSeconds;
        }
        return (int)Math.Round(seconds / 60);
    }

    /// <summary>« 1 h 20 », « 45 min ».</summary>
    public static string Duration(int minutes) =>
        minutes >= 60 ? $"{minutes / 60} h{(minutes % 60 == 0 ? "" : $" {minutes % 60:00}")}" : $"{minutes} min";

    /// <summary>
    /// How far the student is in a chapter: the mean mastery of its notions, never-worked ones counting 0. Null when
    /// he never worked on any of them (« pas commencé »).
    /// </summary>
    public static double? ChapterMastery(IEnumerable<Guid> notionIds, IReadOnlyDictionary<Guid, double> masteries)
    {
        var ids = notionIds.ToList();
        if (ids.Count == 0 || !ids.Any(masteries.ContainsKey))
            return null;
        return ids.Average(id => masteries.TryGetValue(id, out var s) ? s : 0);
    }

    /// <summary>The last question the tutor asked in a message (« Tu peux calculer $(x^3)'$ ? »), to say where the course stopped.</summary>
    public static string? LastQuestion(string? tutorText)
    {
        if (string.IsNullOrWhiteSpace(tutorText))
            return null;
        // Sentences, keeping formulas whole ($…$ may contain dots).
        var sentences = Regex.Matches(tutorText.ReplaceLineEndings(" "), @"(?:\$[^$]*\$|[^.!?$])+[.!?]+")
            .Select(m => m.Value.Trim())
            .Where(s => s.Length > 0)
            .ToList();
        var question = sentences.LastOrDefault(s => s.EndsWith('?'));
        if (question is null)
            return null;
        question = Regex.Replace(question, @"^[*_#>\-\s]+", "").Replace("**", "");
        return question.Length <= 160 ? question : null;
    }

    /// <summary>The last formulas written on the board (most recent last), from the saved board actions of the messages.</summary>
    public static IReadOnlyList<string> LastFormulas(IEnumerable<string?> boardsOldestFirst, int count = 3)
    {
        var formulas = new List<string>();
        foreach (var board in boardsOldestFirst)
        {
            if (string.IsNullOrEmpty(board))
                continue;
            try
            {
                using var doc = JsonDocument.Parse(board);
                foreach (var action in doc.RootElement.EnumerateArray())
                {
                    var type = action.TryGetProperty("type", out var t) ? t.GetString() : null;
                    if (type == "formule" && action.TryGetProperty("latex", out var latex) && latex.GetString() is { Length: > 0 } l)
                        formulas.Add(l);
                    else if (type == "effacer" && action.TryGetProperty("cible", out var c) && c.GetString() is "tout" or "formules")
                        formulas.Clear();
                }
            }
            catch (JsonException)
            {
                // an old or broken board: nothing to show from it
            }
        }
        return formulas.TakeLast(count).ToList();
    }

    /// <summary>A short name for an exercise in a list: its first line, cut at a word.</summary>
    public static string ExerciseLabel(string statement, int max = 48)
    {
        var line = statement.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? "Exercice";
        // A formula is never cut in the middle: past the limit, the label stops before it.
        if (line.Length <= max)
            return line;
        var cut = line[..max];
        if (cut.Count(ch => ch == '$') % 2 == 1)
            cut = cut[..cut.LastIndexOf('$')];
        var space = cut.LastIndexOf(' ');
        return (space > 10 ? cut[..space] : cut).TrimEnd(' ', ',', ':', ';') + "…";
    }

    /// <summary>« lundi », « mardi »… for « tu as eu du mal mardi ».</summary>
    public static string DayName(DateTime local, DateTime todayLocal)
    {
        var days = DateOnly.FromDateTime(todayLocal).DayNumber - DateOnly.FromDateTime(local).DayNumber;
        return days switch
        {
            0 => "aujourd'hui",
            1 => "hier",
            < 7 => local.ToString("dddd", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")),
            _ => "la semaine dernière",
        };
    }

    /// <summary>A rough time for a review: half a minute a card, at least 2 minutes.</summary>
    public static int FlashcardMinutes(int cards) => Math.Max(2, (int)Math.Ceiling(cards * 0.5));
}
