using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;
using MonProfAI.Infrastructure.Services;
using Xunit;

namespace MonProfAI.Tests.LevelChecks;

/// <summary>The diagnostic of a chapter or a subject: real API, in-memory database, scripted model.</summary>
public class LevelCheckEndpointTests : IDisposable
{
    private const string JwtSecret = "your-super-secret-key-change-this-in-production-at-least-32-characters-long!";

    private readonly ScriptedAi _ai = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly Guid _fractions;
    private readonly List<Guid> _notions;

    /// <summary>Writes the same three questions for every notion; corrects a short answer as a calculation slip.</summary>
    private sealed class ScriptedAi : IAiChatService
    {
        public int Corrections;

        public const string Questions = """
            [{"niveau":1,"type":"qcm","question":"Facile ?","choix":["Bonne","Calcul faux","Pas compris","Méthode"],"erreurs":["","calcul","notion","methode"],"bonne":0,"explication":"Parce que."},
             {"niveau":2,"type":"courte","question":"Écris $\\frac{6}{8}$ simplifiée.","reponse":"3/4","explication":"On divise par 2."},
             {"niveau":3,"type":"qcm","question":"Difficile ?","choix":["Bonne","Calcul faux","Pas compris","Méthode"],"erreurs":["","calcul","notion","methode"],"bonne":0,"explication":"Parce que."}]
            """;

        public async IAsyncEnumerable<string> StreamReplyAsync(
            AiChatRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            if (request.SystemPrompt.Contains("corrige"))
            {
                Interlocked.Increment(ref Corrections);
                yield return """{"juste":false,"erreur":"calcul","commentaire":"Presque : 0,75 = 3/4, mais on attendait une fraction."}""";
            }
            else
                yield return Questions;
        }

        public IAsyncEnumerable<AiAgentEvent> RunAgentAsync(
            AiChatRequest request, IReadOnlyList<AiTool> tools, AiToolExecutor executeTool, int maxSteps = 8,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    public LevelCheckEndpointTests()
    {
        var databaseName = Guid.NewGuid().ToString();
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Ai:RateLimit:PermitLimit", "100");
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IAiChatService>(_ai);
                services.RemoveAll<DbContextOptions<MonProfAIDbContext>>();
                services.AddDbContext<MonProfAIDbContext>(o => o.UseInMemoryDatabase(databaseName));
            });
        });

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MonProfAIDbContext>();
        var maths = new Subject { Code = "maths", Name = "Mathématiques" };
        var fractions = new Chapter { Subject = maths, SchoolLevel = SchoolLevel.Sixieme, Order = 1, Title = "Fractions" };
        foreach (var (title, i) in new[] { "Fractions égales", "Comparer des fractions", "Fraction d'une quantité" }.Select((t, i) => (t, i)))
            fractions.Notions.Add(new Notion { Title = title, Order = i + 1 });
        db.Add(fractions);
        db.SaveChanges();
        _fractions = fractions.Id;
        _notions = fractions.Notions.OrderBy(n => n.Order).Select(n => n.Id).ToList();
    }

    public void Dispose() => _factory.Dispose();

    private async Task<(HttpClient Client, Guid UserId)> Student()
    {
        var userId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MonProfAIDbContext>();
            db.LearnerProfiles.Add(new LearnerProfile
            {
                UserId = userId, SchoolLevel = SchoolLevel.Sixieme, StrugglingSubjects = ["Mathématiques"],
                OnboardingCompleted = true, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
            });
            db.SaveChanges();
        }
        var client = _factory.CreateClient();
        var (token, _) = await new AuthService(JwtSecret).GenerateTokensAsync(userId);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (client, userId);
    }

    private static async Task<JsonElement> Answer(HttpClient client, JsonElement state, int? choice = null, string? text = null)
    {
        var current = state.GetProperty("current");
        var response = await client.PostAsJsonAsync($"/api/level-checks/{state.GetProperty("id").GetGuid()}/answers",
            new { questionId = current.GetProperty("id").GetGuid(), choice, text });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>The index of a choice of the question asked.</summary>
    private static int Choice(JsonElement state, string text) =>
        state.GetProperty("current").GetProperty("choices").EnumerateArray().Select(c => c.GetString()).ToList().IndexOf(text);

    private static string Level(JsonElement result, int i) =>
        result.GetProperty("notions")[i].GetProperty("level").GetString()!;

    [Fact]
    public async Task AChapterDiagnostic_AdaptsItsQuestions_ThenGivesEachNotionALevelAndTheKindOfMistakes()
    {
        var (client, userId) = await Student();
        var started = await client.PostAsJsonAsync("/api/level-checks", new { chapterId = _fractions });
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        var state = await started.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Fractions", state.GetProperty("title").GetString());
        var first = state.GetProperty("current");
        Assert.Equal((1, 6), (first.GetProperty("position").GetInt32(), first.GetProperty("total").GetInt32()));
        Assert.Equal("courte", first.GetProperty("kind").GetString());
        Assert.Equal("Fractions égales", first.GetProperty("notionTitle").GetString());
        Assert.DoesNotContain("3/4", state.ToString());

        // A wrong question is refused.
        var other = await client.PostAsJsonAsync($"/api/level-checks/{state.GetProperty("id").GetGuid()}/answers",
            new { questionId = Guid.NewGuid(), text = "3/4" });
        Assert.Equal(HttpStatusCode.Conflict, other.StatusCode);

        // First round, medium questions: right as written, « je ne sais pas », then a different writing Paul corrects.
        state = await Answer(client, state, text: " 3 / 4 ");
        Assert.Equal("Comparer des fractions", state.GetProperty("current").GetProperty("notionTitle").GetString());
        state = await Answer(client, state, text: "");
        state = await Answer(client, state, text: "0,75");
        Assert.Equal(1, _ai.Corrections);

        // Second round: harder after a right answer, easier after a wrong one.
        Assert.Equal("Difficile ?", state.GetProperty("current").GetProperty("question").GetString());
        state = await Answer(client, state, Choice(state, "Bonne"));
        Assert.Equal("Facile ?", state.GetProperty("current").GetProperty("question").GetString());
        state = await Answer(client, state, Choice(state, "Calcul faux"));
        state = await Answer(client, state, Choice(state, "Bonne"));

        Assert.Equal(JsonValueKind.Null, state.GetProperty("current").ValueKind);
        var result = state.GetProperty("result");
        Assert.Equal((3, 6), (result.GetProperty("correct").GetInt32(), result.GetProperty("asked").GetInt32()));
        Assert.Equal(NotionLevelsJson.Mastered, Level(result, 0));
        Assert.Equal(NotionLevelsJson.ToReview, Level(result, 1));
        Assert.Equal(NotionLevelsJson.Fragile, Level(result, 2));
        var errors = Assert.Single(result.GetProperty("errors").EnumerateArray());
        Assert.Equal(("calcul", 2), (errors.GetProperty("type").GetString(), errors.GetProperty("count").GetInt32()));
        var corrected = result.GetProperty("corrections").EnumerateArray().Single(c => c.GetProperty("answer").GetString() == "0,75");
        Assert.Equal("3/4", corrected.GetProperty("rightAnswer").GetString());
        Assert.Contains("on attendait une fraction", corrected.GetProperty("feedback").GetString());
        Assert.Equal("Je ne sais pas", result.GetProperty("corrections")[1].GetProperty("answer").GetString());

        // His mastery follows.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MonProfAIDbContext>();
            var mastery = db.NotionMasteries.Where(m => m.UserId == userId).ToDictionary(m => m.NotionId, m => m.MasteryScore);
            Assert.Equal(0.8, mastery[_notions[0]], 3);
            Assert.Equal(0.15, mastery[_notions[1]], 3);
            Assert.Equal(0.45, mastery[_notions[2]], 3);
        }

        // Done: no more answers; it reads again as it ended.
        var again = await client.PostAsJsonAsync($"/api/level-checks/{state.GetProperty("id").GetGuid()}/answers",
            new { questionId = Guid.NewGuid(), choice = -1 });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        var read = await client.GetFromJsonAsync<JsonElement>($"/api/level-checks/{state.GetProperty("id").GetGuid()}");
        Assert.Equal(3, read.GetProperty("result").GetProperty("notions").GetArrayLength());

        // A second diagnostic of the chapter compares with the first.
        var second = await (await client.PostAsJsonAsync("/api/level-checks", new { chapterId = _fractions })).Content.ReadFromJsonAsync<JsonElement>();
        while (second.GetProperty("current").ValueKind != JsonValueKind.Null)
            second = await Answer(client, second, choice: -1, text: "");
        var compared = second.GetProperty("result");
        Assert.All(Enumerable.Range(0, 3), i => Assert.Equal(NotionLevelsJson.ToReview, Level(compared, i)));
        Assert.Equal(NotionLevelsJson.Mastered, compared.GetProperty("notions")[0].GetProperty("previousLevel").GetString());
        var past = Assert.Single(compared.GetProperty("history").EnumerateArray());
        Assert.Equal((1, 1, 1), (past.GetProperty("mastered").GetInt32(), past.GetProperty("fragile").GetInt32(), past.GetProperty("toReview").GetInt32()));
        Assert.Empty(compared.GetProperty("errors").EnumerateArray());
    }

    [Fact]
    public async Task AFailedNotion_IsFollowedByQuestionsOnItsPrerequisites_AndTheGapGetsAReminder()
    {
        // 5ème « Additionner » rests on 6ème « Fractions égales » (failed here) and « Fraction d'une quantité » (holds).
        Guid chapterId, notionId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MonProfAIDbContext>();
            var chapter = new Chapter { SubjectId = db.Subjects.Single().Id, SchoolLevel = SchoolLevel.Cinquieme, Order = 1, Title = "Fractions de 5ème" };
            chapter.Notions.Add(new Notion { Title = "Additionner des fractions", Order = 1 });
            db.Add(chapter);
            db.SaveChanges();
            (chapterId, notionId) = (chapter.Id, chapter.Notions.Single().Id);
            db.Add(new NotionPrerequisite { NotionId = notionId, PrerequisiteNotionId = _notions[0] });
            db.Add(new NotionPrerequisite { NotionId = notionId, PrerequisiteNotionId = _notions[2] });
            db.SaveChanges();
        }
        var (client, _) = await Student();
        var state = await (await client.PostAsJsonAsync("/api/level-checks", new { chapterId })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, state.GetProperty("current").GetProperty("probeFor").ValueKind);
        state = await Answer(client, state, text: "");
        state = await Answer(client, state, choice: -1);

        // Both wrong: Paul goes up to 6ème.
        var probe = state.GetProperty("current");
        Assert.Equal("Fractions égales", probe.GetProperty("notionTitle").GetString());
        Assert.Equal(("Additionner des fractions", "6ème"), (probe.GetProperty("probeFor").GetString(), probe.GetProperty("probeLevel").GetString()));
        Assert.Equal(3, probe.GetProperty("position").GetInt32());
        state = await Answer(client, state, text: "");
        state = await Answer(client, state, choice: -1);
        Assert.Equal("Fraction d'une quantité", state.GetProperty("current").GetProperty("notionTitle").GetString());
        state = await Answer(client, state, text: "3/4"); // right: one question is enough

        var id = state.GetProperty("id").GetGuid();
        foreach (var result in new[] { state, await client.GetFromJsonAsync<JsonElement>($"/api/level-checks/{id}") }.Select(x => x.GetProperty("result")))
        {
            Assert.Equal("Additionner des fractions", Assert.Single(result.GetProperty("notions").EnumerateArray()).GetProperty("title").GetString());
            var gap = Assert.Single(result.GetProperty("gaps").EnumerateArray());
            Assert.Equal((_notions[0], "6ème"), (gap.GetProperty("root").GetProperty("notionId").GetGuid(), gap.GetProperty("root").GetProperty("level").GetString()));
            Assert.True(gap.GetProperty("earlierClass").GetBoolean());
            Assert.Equal("Fraction d'une quantité", Assert.Single(result.GetProperty("solid").EnumerateArray()).GetString());
        }

        // The gap is known from now on: behind the notion, and not for someone else.
        var behind = await client.GetFromJsonAsync<JsonElement>($"/api/knowledge-graph/gaps?notionId={notionId}");
        Assert.Equal("Fractions égales", Assert.Single(behind.EnumerateArray()).GetProperty("root").GetProperty("title").GetString());
        var (other, _) = await Student();
        Assert.Empty((await other.GetFromJsonAsync<JsonElement>($"/api/knowledge-graph/gaps?notionId={notionId}")).EnumerateArray());
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/knowledge-graph/gaps")).StatusCode);
    }

    [Fact]
    public async Task ASubjectDiagnostic_TakesItsName_AndAnUnknownScopeIsRefused()
    {
        var (client, _) = await Student();
        var started = await client.PostAsJsonAsync("/api/level-checks", new { subject = "Mathématiques" });
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        var state = await started.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(("Mathématiques", "maths"), (state.GetProperty("title").GetString(), state.GetProperty("subjectCode").GetString()));
        Assert.Equal(JsonValueKind.Null, state.GetProperty("chapterId").ValueKind);

        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await client.PostAsJsonAsync("/api/level-checks", new { subject = "Astrologie" })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await client.PostAsJsonAsync("/api/level-checks", new { chapterId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/level-checks", new { })).StatusCode);

        // Someone else's diagnostic stays hidden.
        var (stranger, _) = await Student();
        Assert.Equal(HttpStatusCode.NotFound,
            (await stranger.GetAsync($"/api/level-checks/{state.GetProperty("id").GetGuid()}")).StatusCode);
    }

    private static class NotionLevelsJson
    {
        public const string Mastered = "acquis";
        public const string Fragile = "fragile";
        public const string ToReview = "a_revoir";
    }
}
