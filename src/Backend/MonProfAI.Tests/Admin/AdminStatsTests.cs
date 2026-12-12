using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Admin;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Ai;
using MonProfAI.Infrastructure.Data;
using MonProfAI.Infrastructure.Services;
using MonProfAI.Tests.Ai;
using Xunit;

namespace MonProfAI.Tests.Admin;

/// <summary>The administrator's statistics: what each AI call costs, and the counts per day.</summary>
public class AdminStatsTests
{
    private sealed class Recorder : IAiUsageRecorder
    {
        public List<AiUsageRecord> Calls { get; } = new();

        public Task RecordAsync(AiUsageRecord usage)
        {
            Calls.Add(usage);
            return Task.CompletedTask;
        }
    }

    private static readonly AiChatRequest Question = new("Tu es un prof.", [new AiChatMessage(AiChatRole.User, "Bonjour")]);

    [Fact]
    public void AClaudeCall_CostsItsTokensAtTheListPrice()
    {
        var cost = new AiPrices().Cost(new AiUsageRecord(
            "anthropic", "claude-opus-5-5", AiUsageKind.Chat,
            InputTokens: 1_000_000, CacheReadTokens: 1_000_000, CacheWriteTokens: 1_000_000, OutputTokens: 1_000_000));

        Assert.Equal(4m + 0.20m + 5m + 20m, cost);
    }

    [Fact]
    public void AModelWithoutPrice_HasNoCost_UntilTheConfigurationGivesOne()
    {
        var call = new AiUsageRecord("elevenlabs", "eleven_v4_turbo", AiUsageKind.Speech, Characters: 2_000);

        Assert.Null(new AiPrices().Cost(call));
        Assert.Equal(0.06m, new AiPrices(new Dictionary<string, ModelPrice> { ["eleven_v4_turbo"] = new() { Characters = 30m } }).Cost(call));
    }

    [Fact]
    public async Task Claude_RecordsTheTokensOfEachAnswer()
    {
        var recorder = new Recorder();
        var service = new AnthropicChatService(
            "sk-ant-api03-test", new AiOptions(), NullLogger<AnthropicChatService>.Instance,
            new HttpClient(FakeAnthropicHandler.Streaming("Bonjour")), recorder);

        await foreach (var _ in service.StreamReplyAsync(Question)) { }

        var call = Assert.Single(recorder.Calls);
        Assert.Equal(("anthropic", "claude-opus-5-5", AiUsageKind.Chat), (call.Provider, call.Model, call.Kind));
        Assert.Equal((12, 7), (call.InputTokens, call.OutputTokens));
    }

    [Fact]
    public async Task OpenAi_RecordsTheTokens_WithoutCountingTheCachedInputTwice()
    {
        var recorder = new Recorder();
        var completed = new JsonObject
        {
            ["type"] = "response.completed",
            ["response"] = new JsonObject
            {
                ["status"] = "completed",
                ["model"] = "gpt-5.5",
                ["usage"] = new JsonObject
                {
                    ["input_tokens"] = 100, ["output_tokens"] = 30, ["input_tokens_details"] = new JsonObject { ["cached_tokens"] = 40 },
                },
            },
        };
        var text = new JsonObject { ["type"] = "response.output_text.delta", ["delta"] = "Salut" };
        var sse = string.Concat(new[] { text, completed }.Select(e => $"data: {e.ToJsonString()}\n\n"));
        var service = new OpenAiChatService(
            "sk-test", new AiOptions(), NullLogger<OpenAiChatService>.Instance,
            new HttpClient(FakeAnthropicHandler.Returning(HttpStatusCode.OK, sse, "text/event-stream")), recorder);

        await foreach (var _ in service.StreamReplyAsync(Question)) { }

        var call = Assert.Single(recorder.Calls);
        Assert.Equal(("openai", "gpt-5.5"), (call.Provider, call.Model));
        Assert.Equal((60, 40, 30), (call.InputTokens, call.CacheReadTokens, call.OutputTokens));
    }

    [Fact]
    public void TheDays_CountStudents_Sessions_AndCost_InTheAdminsTimeZone()
    {
        var now = new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc);
        Guid ana = Guid.NewGuid(), bob = Guid.NewGuid(), course1 = Guid.NewGuid(), course2 = Guid.NewGuid(), course3 = Guid.NewGuid();
        var messages = new[]
        {
            new StudentMessageRow(ana, course1, now.AddHours(-1)),
            new StudentMessageRow(ana, course1, now.AddMinutes(-30)),
            new StudentMessageRow(ana, course2, now.AddMinutes(-10)),
            new StudentMessageRow(bob, course3, now.AddDays(-1)),
            // 23:30 in Paris on the 11th, 22:30 UTC: still the 11th there, not the 12th.
            new StudentMessageRow(bob, course3, new DateTime(2026, 12, 11, 22, 30, 0, DateTimeKind.Utc)),
            new StudentMessageRow(bob, course1, now.AddDays(-40)), // too old
        };
        var usage = new[]
        {
            new AiUsage { CreatedAt = now.AddMinutes(-5), Provider = "anthropic", Model = "claude-opus-5-5", CostUsd = 0.10m },
            new AiUsage { CreatedAt = now.AddMinutes(-4), Provider = "anthropic", Model = "claude-opus-5-5", CostUsd = 0.05m },
            new AiUsage { CreatedAt = now.AddDays(-3), Provider = "elevenlabs", Model = "eleven_v4_turbo", Kind = AiUsageKind.Speech, CostUsd = null },
        };
        var signups = new[] { now.AddDays(-2), now.AddDays(-100) };

        var stats = AdminStatsRules.Build(now, offsetMinutes: -60, messages, usage, signups);

        Assert.Equal(AdminStatsRules.Days, stats.Days.Count);
        var today = stats.Days[^1];
        Assert.Equal(new DateOnly(2026, 12, 12), today.Date);
        Assert.Equal((1, 2, 3), (today.ActiveStudents, today.Sessions, today.Messages));
        Assert.Equal(0.15m, today.Cost);
        var yesterday = stats.Days[^2];
        Assert.Equal((1, 1, 2), (yesterday.ActiveStudents, yesterday.Sessions, yesterday.Messages));

        var s = stats.Summary;
        Assert.Equal((2, 1), (s.Students, s.NewStudents7));
        Assert.Equal((1, 2, 2), (s.ActiveToday, s.Active7, s.Active30));
        Assert.Equal((2, 3), (s.SessionsToday, s.Sessions30));
        Assert.Equal((0.15m, 0.15m), (s.CostToday, s.Cost30));
        Assert.Equal(0.075m, s.CostPerActiveStudent);
        Assert.Equal(1, s.UnpricedCalls);
        Assert.Equal("claude-opus-5-5", stats.Models[0].Model);
        Assert.Equal(1, stats.Models.Single(m => m.Model == "eleven_v4_turbo").UnpricedCalls);
    }
}

/// <summary>Only an administrator reads the statistics.</summary>
public class AdminEndpointTests : IDisposable
{
    private const string JwtSecret = "your-super-secret-key-change-this-in-production-at-least-32-characters-long!";

    private readonly WebApplicationFactory<Program> _factory;

    public AdminEndpointTests()
    {
        var databaseName = Guid.NewGuid().ToString();
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<MonProfAIDbContext>>();
                services.AddDbContext<MonProfAIDbContext>(o => o.UseInMemoryDatabase(databaseName));
            });
        });
    }

    public void Dispose() => _factory.Dispose();

    private async Task<HttpClient> Account(UserRole role)
    {
        Guid id;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MonProfAIDbContext>();
            var user = new User { Email = $"{Guid.NewGuid()}@example.test", FullName = "X", PasswordHash = "x", Role = role, CreatedAt = DateTime.UtcNow };
            db.Add(user);
            db.SaveChanges();
            id = user.Id;
        }
        var client = _factory.CreateClient();
        var (token, _) = await new AuthService(JwtSecret).GenerateTokensAsync(id);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Theory]
    [InlineData(UserRole.Student)]
    [InlineData(UserRole.Parent)]
    [InlineData(UserRole.Teacher)]
    public async Task AnyoneElse_IsRefused(UserRole role)
    {
        var response = await (await Account(role)).GetAsync("/api/admin/stats?tzOffset=-60");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task TheAdmin_ReadsTheStatistics_WithTheRecordedCost()
    {
        var recorder = _factory.Services.GetRequiredService<IAiUsageRecorder>();
        await recorder.RecordAsync(new AiUsageRecord("anthropic", "claude-opus-5-5", AiUsageKind.Chat, InputTokens: 1000, OutputTokens: 500));

        var stats = await (await Account(UserRole.Admin)).GetFromJsonAsync<AdminStatsDto>("/api/admin/stats?tzOffset=-60");

        Assert.NotNull(stats);
        Assert.Equal(30, stats!.Days.Count);
        // 1 000 × 4 $ + 500 × 20 $ per million tokens.
        Assert.Equal(0.014m, stats.Summary.CostToday);
        Assert.Equal("claude-opus-5-5", Assert.Single(stats.Models).Model);
    }
}
