using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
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

namespace MonProfAI.Tests.StudyPlans;

/// <summary>
/// Flashcards, the mini-diagnostic with its study plan, and the tutor's memory, on the real API and an in-memory
/// database. The model is scripted: its JSON answers and tool calls are given by each test.
/// </summary>
public class StudyFeaturesEndpointTests : IDisposable
{
    private const string JwtSecret = "your-super-secret-key-change-this-in-production-at-least-32-characters-long!";

    private readonly Guid _argument = Guid.NewGuid();
    private readonly Guid _trigo = Guid.NewGuid();
    private readonly Guid _exponential = Guid.NewGuid();
    private readonly ScriptedModel _ai = new();
    private readonly WebApplicationFactory<Program> _factory;

    private sealed class ScriptedModel : IAiChatService
    {
        public Queue<string> Replies { get; } = new();
        public Queue<List<(string Name, string Input)>> Turns { get; } = new();
        public AiChatRequest? LastAgentRequest { get; private set; }
        public List<AiToolCalled> Calls { get; } = new();

        public async IAsyncEnumerable<string> StreamReplyAsync(
            AiChatRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            yield return Replies.Dequeue();
        }

        public async IAsyncEnumerable<AiAgentEvent> RunAgentAsync(
            AiChatRequest request, IReadOnlyList<AiTool> tools, AiToolExecutor executeTool, int maxSteps = 8,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            LastAgentRequest = request;
            foreach (var (name, json) in Turns.Count > 0 ? Turns.Dequeue() : new List<(string, string)>())
            {
                var input = JsonDocument.Parse(json).RootElement.Clone();
                var called = new AiToolCalled(name, input, await executeTool(name, input, cancellationToken));
                Calls.Add(called);
                yield return called;
            }
            yield return new AiTextDelta("D'accord.");
        }
    }

    public StudyFeaturesEndpointTests()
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
        var complexes = new Chapter
        {
            Subject = new Subject { Code = "maths", Name = "Mathématiques" },
            Title = "Nombres complexes", SchoolLevel = SchoolLevel.Terminale, Order = 1,
        };
        complexes.Notions.Add(new Notion { Id = _argument, Title = "Module et argument", Order = 1 });
        complexes.Notions.Add(new Notion { Id = _trigo, Title = "Forme trigonométrique", Order = 2 });
        complexes.Notions.Add(new Notion { Id = _exponential, Title = "Forme exponentielle", Order = 3 });
        db.Add(complexes);
        db.Add(new NotionPrerequisite { NotionId = _trigo, PrerequisiteNotionId = _argument });
        db.SaveChanges();
    }

    public void Dispose() => _factory.Dispose();

    private async Task<(HttpClient Client, Guid UserId)> Student(bool withProfile = true)
    {
        var userId = Guid.NewGuid();
        if (withProfile)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<MonProfAIDbContext>();
            db.LearnerProfiles.Add(new LearnerProfile
            {
                UserId = userId, SchoolLevel = SchoolLevel.Terminale, OnboardingCompleted = true,
                CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
            });
            db.SaveChanges();
        }
        var client = _factory.CreateClient();
        var (token, _) = await new AuthService(JwtSecret).GenerateTokensAsync(userId);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (client, userId);
    }

    private sealed record CardBody(Guid Id, Guid NotionId, string Front, string Back, string Kind, int Box, DateTime DueAt);

    [Fact]
    public async Task Flashcards_AreGeneratedOnce_ReviewedWithLeitnerBoxes_AndPrivate()
    {
        var (client, _) = await Student();
        _ai.Replies.Enqueue("""
            Voici :
            ```json
            [{"type":"definition","recto":"Qu'est-ce que l'argument de $z$ ?","verso":"Un angle $\\theta$ tel que..."},
             {"type":"formule","recto":"Que vaut $|z|$ pour $z=a+ib$ ?","verso":"$\\sqrt{a^2+b^2}$"},
             {"type":"methode","recto":"Comment trouver un argument ?","verso":"On calcule $\\cos\\theta$ et $\\sin\\theta$."},
             {"type":"piege","recto":"Quelle erreur sur $\\arctan(b/a)$ ?","verso":"Oublier le quadrant."},
             {"type":"piege","recto":"Quelle erreur sur $\\arctan(b/a)$ ?","verso":"Doublon"},
             {"type":"inconnu","recto":"Sans verso"}]
            ```
            """);

        var cards = await (await client.PostAsJsonAsync("/api/flashcards/generate", new { notionId = _argument }))
            .Content.ReadFromJsonAsync<List<CardBody>>();
        Assert.Equal(4, cards!.Count);                                   // duplicate and incomplete cards dropped
        Assert.Equal(new[] { "definition", "formule", "methode", "piege" }, cards.Select(c => c.Kind));

        // Asking again returns the same deck without calling the model.
        var again = await client.PostAsJsonAsync("/api/flashcards/generate", new { notionId = _argument });
        Assert.Equal(cards.Select(c => c.Id), (await again.Content.ReadFromJsonAsync<List<CardBody>>())!.Select(c => c.Id));

        var known = await (await client.PostAsJsonAsync($"/api/flashcards/{cards[0].Id}/review", new { known = true }))
            .Content.ReadFromJsonAsync<CardBody>();
        Assert.Equal(2, known!.Box);
        Assert.True(known.DueAt > DateTime.UtcNow.AddHours(20));

        var (other, _) = await Student();
        Assert.Empty((await other.GetFromJsonAsync<List<CardBody>>($"/api/flashcards?notionId={_argument}"))!);
        Assert.Equal(HttpStatusCode.NotFound,
            (await other.PostAsJsonAsync($"/api/flashcards/{cards[0].Id}/review", new { known = true })).StatusCode);
    }

    [Fact]
    public async Task Flashcards_WithTooFewCards_Return502()
    {
        var (client, _) = await Student();
        _ai.Replies.Enqueue("""[{"type":"definition","recto":"Une seule ?","verso":"Oui."}]""");

        var response = await client.PostAsJsonAsync("/api/flashcards/generate", new { notionId = _argument });

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [Fact]
    public async Task TheDiagnostic_SetsMastery_AndMakesAPlan_WithPrerequisitesFirst()
    {
        var (client, _) = await Student();
        _ai.Replies.Enqueue("""
            [{"code":"Q1","question":"Module de $3+4i$ ?","choix":["5","7","25","1"],"bonne":0,"explication":"$\\sqrt{9+16}=5$"},
             {"code":"Q2","question":"Forme trigo de $i$ ?","choix":["a","b","c","d"],"bonne":2,"explication":"..."},
             {"code":"Q3","question":"$e^{i\\pi}$ ?","choix":["-1","1","i","0"],"bonne":0,"explication":"Euler"},
             {"code":"Q9","question":"Code inconnu","choix":["a","b","c","d"],"bonne":0}]
            """);

        var start = await client.PostAsync("/api/study-plan/diagnostic", null);
        Assert.Equal(HttpStatusCode.OK, start.StatusCode);
        var diagnostic = JsonDocument.Parse(await start.Content.ReadAsStringAsync()).RootElement;
        var questions = diagnostic.GetProperty("questions").EnumerateArray().ToList();
        Assert.Equal(3, questions.Count);
        Assert.DoesNotContain("correctIndex", diagnostic.GetRawText());   // the answers stay on the server

        // Right on the argument (whatever the shuffle), wrong on the trigonometric form, "je ne sais pas" on the last.
        var q1 = questions[0];
        var right = q1.GetProperty("choices").EnumerateArray().Select(c => c.GetString()).ToList().IndexOf("5");
        var q2Choices = questions[1].GetProperty("choices").EnumerateArray().Select(c => c.GetString()).ToList();
        var wrong = q2Choices.IndexOf("a");
        var answers = new[]
        {
            new { questionId = q1.GetProperty("id").GetGuid(), choice = right },
            new { questionId = questions[1].GetProperty("id").GetGuid(), choice = wrong },
            new { questionId = questions[2].GetProperty("id").GetGuid(), choice = -1 },
        };

        var submit = await client.PostAsJsonAsync($"/api/study-plan/diagnostic/{diagnostic.GetProperty("id").GetGuid()}",
            new { answers, sessionsPerWeek = 2, sessionMinutes = 30, goal = "Contrôle vendredi" });
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);
        var result = JsonDocument.Parse(await submit.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(1, result.GetProperty("correct").GetInt32());

        var progress = await client.GetStringAsync("/api/progress");
        Assert.Contains("\"score\":0.55", progress);
        Assert.Contains("\"score\":0.25", progress);
        Assert.Contains("\"score\":0.1", progress);

        var plan = JsonDocument.Parse(await client.GetStringAsync("/api/study-plan")).RootElement;
        var items = plan.GetProperty("items").EnumerateArray().ToList();
        // Fragile ones first (two sessions each), each after its unmastered prerequisite; two sessions a week.
        Assert.Equal(
            new[] { "Module et argument", "Forme trigonométrique", "Forme trigonométrique", "Forme exponentielle", "Forme exponentielle" },
            items.Select(i => i.GetProperty("notionTitle").GetString()));
        Assert.StartsWith("Prérequis de « Forme trigonométrique »", items[0].GetProperty("reason").GetString());
        Assert.Equal(new[] { 1, 1, 2, 2, 3 }, items.Select(i => i.GetProperty("week").GetInt32()));
        Assert.Equal("Contrôle vendredi", plan.GetProperty("goal").GetString());
        Assert.Equal(items[0].GetProperty("id").GetGuid(), plan.GetProperty("next").GetProperty("id").GetGuid());

        // A diagnostic is answered once.
        var twice = await client.PostAsJsonAsync($"/api/study-plan/diagnostic/{diagnostic.GetProperty("id").GetGuid()}",
            new { answers, sessionsPerWeek = 2, sessionMinutes = 30 });
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
    }

    [Fact]
    public async Task TheDiagnostic_NeedsAProfile_AndAValidRhythm()
    {
        var (noProfile, _) = await Student(withProfile: false);
        Assert.Equal(HttpStatusCode.Conflict, (await noProfile.PostAsync("/api/study-plan/diagnostic", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await noProfile.GetAsync("/api/study-plan")).StatusCode);

        var (client, _) = await Student();
        _ai.Replies.Enqueue("""[{"code":"Q1","question":"?","choix":["a","b","c","d"],"bonne":0,"explication":"."},{"code":"Q2","question":"?","choix":["a","b","c","d"],"bonne":0,"explication":"."},{"code":"Q3","question":"?","choix":["a","b","c","d"],"bonne":0,"explication":"."}]""");
        var id = JsonDocument.Parse(await (await client.PostAsync("/api/study-plan/diagnostic", null)).Content.ReadAsStringAsync())
            .RootElement.GetProperty("id").GetGuid();
        var response = await client.PostAsJsonAsync($"/api/study-plan/diagnostic/{id}",
            new { answers = Array.Empty<object>(), sessionsPerWeek = 12, sessionMinutes = 30 });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task TheTutor_RemembersThePreviousCourse_AndItsSummary()
    {
        var (client, _) = await Student();
        _ai.Turns.Enqueue(new()
        {
            ("enregistrer_bilan", """{"resume":"On a vu le module. Il a réussi un exercice sur deux.","a_revoir":"l'argument d'un nombre complexe"}"""),
        });
        var first = await (await client.PostAsJsonAsync("/api/tutor/ask",
            new { message = "Bonjour", mode = "course", notionId = _argument })).Content.ReadAsStringAsync();
        Assert.False(_ai.Calls[^1].Outcome.IsError);
        Assert.DoesNotContain("Mémoire des séances précédentes", _ai.LastAgentRequest!.SystemPrompt);

        var last = JsonDocument.Parse(await client.GetStringAsync("/api/progress")).RootElement.GetProperty("lastCourse");
        Assert.EndsWith("À revoir : l'argument d'un nombre complexe", last.GetProperty("summary").GetString());
        Assert.Equal(Regex.Match(first, "\"conversationId\":\"([0-9a-f-]+)\"").Groups[1].Value, last.GetProperty("conversationId").GetString());

        await client.PostAsJsonAsync("/api/tutor/ask", new { message = "Bonjour", mode = "course" });
        var prompt = _ai.LastAgentRequest!.SystemPrompt;
        Assert.Contains("Mémoire des séances précédentes", prompt);
        Assert.Contains("« Module et argument »", prompt);
        Assert.Contains("À revoir : l'argument d'un nombre complexe", prompt);
        Assert.Contains("on reprend 5 minutes avant d'avancer", prompt);
    }

    [Fact]
    public async Task TheReferential_GivesThePrerequisites_ForTheMap()
    {
        var (client, _) = await Student();

        var body = await client.GetStringAsync("/api/notions");

        Assert.Contains($"\"prerequisiteIds\":[\"{_argument}\"]", body);
    }
}
