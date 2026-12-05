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

namespace MonProfAI.Tests.CoursePlans;

/// <summary>
/// The adaptive plan on the real API and an in-memory database: a scripted model calls the plan tools, the page skips
/// and goes back, and an interrupted course resumes its plan.
/// </summary>
public class CoursePlanEndpointTests : IDisposable
{
    private const string JwtSecret = "your-super-secret-key-change-this-in-production-at-least-32-characters-long!";

    private readonly Guid _argument = Guid.NewGuid();
    private readonly Guid _module = Guid.NewGuid();
    private readonly ScriptedAgent _ai = new();
    private readonly WebApplicationFactory<Program> _factory;

    private sealed class ScriptedAgent : IAiChatService
    {
        public Queue<List<(string Name, string Input)>> Turns { get; } = new();
        public List<AiToolCalled> Calls { get; } = new();
        public AiChatRequest? LastRequest { get; private set; }
        public IReadOnlyList<AiTool>? LastTools { get; private set; }

        public IAsyncEnumerable<string> StreamReplyAsync(AiChatRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public async IAsyncEnumerable<AiAgentEvent> RunAgentAsync(
            AiChatRequest request, IReadOnlyList<AiTool> tools, AiToolExecutor executeTool, int maxSteps = 8,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            LastTools = tools;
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

    public CoursePlanEndpointTests()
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
        var chapter = new Chapter
        {
            Subject = new Subject { Code = "maths", Name = "Mathématiques" },
            Title = "Nombres complexes", SchoolLevel = SchoolLevel.Terminale, Order = 3,
        };
        chapter.Notions.Add(new Notion { Id = _module, Title = "Module d'un nombre complexe", Order = 1 });
        var argument = new Notion { Id = _argument, Title = "Argument d'un nombre complexe", Order = 2 };
        argument.Prerequisites.Add(new NotionPrerequisite { NotionId = _argument, PrerequisiteNotionId = _module });
        chapter.Notions.Add(argument);
        db.Add(chapter);
        db.SaveChanges();
    }

    public void Dispose() => _factory.Dispose();

    private async Task<(HttpClient Client, Guid UserId)> Student(double? argument = null, double? module = null)
    {
        var userId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MonProfAIDbContext>();
            foreach (var (notion, score) in new[] { (_argument, argument), (_module, module) })
                if (score is { } s)
                    db.NotionMasteries.Add(new NotionMastery { UserId = userId, NotionId = notion, MasteryScore = s, CreatedAt = DateTime.UtcNow, LastActivity = DateTime.UtcNow });
            db.SaveChanges();
        }
        var client = _factory.CreateClient();
        var (token, _) = await new AuthService(JwtSecret).GenerateTokensAsync(userId);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (client, userId);
    }

    private async Task<(Guid ConversationId, string Body)> Start(HttpClient client, string message, params (string, string)[] turn)
    {
        _ai.Turns.Enqueue(turn.ToList());
        var body = await (await client.PostAsJsonAsync("/api/tutor/ask", new { message, mode = "course" })).Content.ReadAsStringAsync();
        return (Guid.Parse(Regex.Match(body, "\"conversationId\":\"([0-9a-f-]+)\"").Groups[1].Value), body);
    }

    private async Task<string> Say(HttpClient client, Guid conversationId, string message, params (string, string)[] turn)
    {
        _ai.Turns.Enqueue(turn.ToList());
        return await (await client.PostAsJsonAsync("/api/tutor/ask", new { message, conversationId })).Content.ReadAsStringAsync();
    }

    private (string, string) CreatePlan(string intention = "notion") => ("creer_plan", $$"""{"intention":"{{intention}}","notion_id":"{{_argument}}"}""");

    private sealed record StepBody(string Id, string Type, string Titre, string Raison, string Statut, string? Resultat, bool Ajoutee);

    private sealed record PlanBody(Guid Id, string Type, string Titre, List<StepBody> Etapes);

    private sealed record CourseBody(Guid? NotionId, PlanBody? Plan);

    private async Task<PlanBody?> PlanOf(HttpClient client, Guid conversationId) =>
        (await client.GetFromJsonAsync<CourseBody>($"/api/conversations/{conversationId}/course"))!.Plan;

    private static string States(PlanBody plan) => string.Join(" ", plan.Etapes.Select(s => $"{s.Type}:{s.Statut}"));

    [Fact]
    public async Task TheTutor_CreatesAPlan_FromTheIntentAndTheProfile()
    {
        var (client, _) = await Student(argument: 0.2, module: 0.3);

        var (conversationId, body) = await Start(client, "je veux travailler l'argument d'un nombre complexe", CreatePlan());

        Assert.Contains("Intention probable du dernier message de l'élève : **notion**", _ai.LastRequest!.SystemPrompt);
        Assert.Contains("Pas encore de plan", _ai.LastRequest.SystemPrompt);
        Assert.Contains(_ai.LastTools!, t => t.Name == "terminer_etape");
        Assert.False(_ai.Calls[0].Outcome.IsError, _ai.Calls[0].Outcome.Content);
        Assert.Contains("event: course\ndata: {\"type\":\"plan\",\"changement\":\"cree\"", body);

        var plan = (await PlanOf(client, conversationId))!;
        Assert.Equal("notion", plan.Type);
        Assert.Equal("diagnostic:en_cours rappel:a_faire cours:a_faire exemple:a_faire exercice_guide:a_faire flashcards:a_faire", States(plan));
        Assert.Equal("Prérequis fragile : maîtrise à 30 %", plan.Etapes[1].Raison);
        var course = await client.GetFromJsonAsync<CourseBody>($"/api/conversations/{conversationId}/course");
        Assert.Equal(_argument, course!.NotionId); // the plan also sets the notion of the course
    }

    [Fact]
    public async Task TwoProfiles_AskingForTheSameNotion_GetDifferentPlans()
    {
        var (beginner, _) = await Student(argument: 0.2, module: 0.3);
        var (confident, _) = await Student(argument: 0.9, module: 0.9);

        var (first, _) = await Start(beginner, "je veux travailler l'argument", CreatePlan());
        var (second, _) = await Start(confident, "je veux travailler l'argument", CreatePlan());

        Assert.NotEqual(States((await PlanOf(beginner, first))!), States((await PlanOf(confident, second))!));
        Assert.Equal("exercice_guide:en_cours flashcards:a_faire", States((await PlanOf(confident, second))!));
    }

    [Fact]
    public async Task TheTutor_AddsSkipsAndFinishesSteps_AndAnAssessedStepMovesTheMastery()
    {
        var (client, _) = await Student(argument: 0.2, module: 0.3);
        var (conversationId, _) = await Start(client, "je veux travailler l'argument", CreatePlan());

        var body = await Say(client, conversationId, "voilà mes réponses",
            ("terminer_etape", """{"etape_id":"e1","resultat":"acquis","commentaire":"Il connaît la définition."}"""),
            ("sauter_etape", """{"etape_id":"e2","raison":"Le module est acquis au diagnostic"}"""),
            ("ajouter_etape", """{"type":"exemple","titre":"Un exemple avec $z = 1 + i$","raison":"Pour voir la méthode sur un cas simple"}"""),
            ("terminer_etape", """{"etape_id":"e1","resultat":"acquis"}"""));

        Assert.All(_ai.Calls.Skip(1).Take(3), c => Assert.False(c.Outcome.IsError, c.Outcome.Content));
        Assert.Contains("Maîtrise de la notion : 20 % → 40 %", _ai.Calls[1].Outcome.Content); // DiagnosticRule: max(0.2, (0.2 + 0.6) / 2)
        Assert.True(_ai.Calls[^1].Outcome.IsError); // a step is finished once
        Assert.Contains("\"changement\":\"ajoutee\"", body);

        var plan = (await PlanOf(client, conversationId))!;
        Assert.Equal("diagnostic:faite rappel:sautee cours:en_cours exemple:a_faire exemple:a_faire exercice_guide:a_faire flashcards:a_faire", States(plan));
        Assert.True(plan.Etapes[3].Ajoutee);
        Assert.Equal("Le module est acquis au diagnostic", plan.Etapes[1].Resultat);
        Assert.Contains("\"score\":0.4", await client.GetStringAsync("/api/progress"));
    }

    [Fact]
    public async Task TheStudent_SkipsAStep_AndGoesBack_OnlyOnHisOwnPlan()
    {
        var (client, _) = await Student(argument: 0.2, module: 0.3);
        var (stranger, _) = await Student();
        var (conversationId, _) = await Start(client, "je veux travailler l'argument", CreatePlan());

        var skipped = await client.PostAsync($"/api/conversations/{conversationId}/plan/steps/e1/skip", null);
        Assert.Equal(HttpStatusCode.OK, skipped.StatusCode);
        Assert.StartsWith("diagnostic:sautee rappel:en_cours", States((await skipped.Content.ReadFromJsonAsync<PlanBody>())!));

        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync($"/api/conversations/{conversationId}/plan/steps/e1/skip", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync($"/api/conversations/{conversationId}/plan/steps/e42/goto", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync($"/api/conversations/{conversationId}/plan/steps/e2/skip", null)).StatusCode);

        var back = await client.PostAsync($"/api/conversations/{conversationId}/plan/steps/e1/goto", null);
        Assert.StartsWith("diagnostic:en_cours rappel:a_faire", States((await back.Content.ReadFromJsonAsync<PlanBody>())!));
    }

    [Fact]
    public async Task AnInterruptedCourse_ResumesItsPlan_AndAReplacedPlanIsOfferedLater()
    {
        var (client, _) = await Student(argument: 0.2, module: 0.3);
        var (conversationId, _) = await Start(client, "je veux travailler l'argument", CreatePlan());
        await Say(client, conversationId, "ok", ("terminer_etape", """{"etape_id":"e1","resultat":"fragile"}"""));

        // Later, in the same course: the tutor sees where it stopped, and a second plan is refused.
        await Say(client, conversationId, "je suis de retour", CreatePlan());
        Assert.Contains("**Plan de la séance**", _ai.LastRequest!.SystemPrompt);
        Assert.Contains("e2 [EN COURS] rappel", _ai.LastRequest.SystemPrompt);
        Assert.True(_ai.Calls[^1].Outcome.IsError);
        Assert.Contains("remplacer_plan", _ai.Calls[^1].Outcome.Content);

        // He changes his mind: the plan is replaced, the old one is kept.
        var body = await Say(client, conversationId, "finalement je préfère m'entraîner",
            ("remplacer_plan", $$"""{"intention":"entrainement","notion_id":"{{_argument}}","raison":"Il veut s'entraîner"}"""));
        Assert.Contains("Il semble vouloir changer de sujet", _ai.LastRequest.SystemPrompt);
        Assert.Contains("\"changement\":\"remplace\"", body);
        Assert.Equal("entrainement", (await PlanOf(client, conversationId))!.Type);

        // A new course: the unfinished plan is offered, and can be taken up.
        var notionPlan = (await Start(client, "salut")).ConversationId;
        Assert.Contains("Plan non terminé d'une séance précédente", _ai.LastRequest.SystemPrompt);
        var planId = Regex.Match(_ai.LastRequest.SystemPrompt, @"plan_id ([0-9a-f-]+)").Groups[1].Value;
        await Say(client, notionPlan, "oui on reprend", ("creer_plan", $$"""{"intention":"notion","reprendre_plan_id":"{{planId}}"}"""));
        Assert.False(_ai.Calls[^1].Outcome.IsError, _ai.Calls[^1].Outcome.Content);
        Assert.Equal("rappel:en_cours cours:a_faire exemple:a_faire exercice_guide:a_faire flashcards:a_faire",
            States((await PlanOf(client, notionPlan))!));
    }

    [Fact]
    public async Task WithoutPlan_ThePageGetsThreeSuggestions()
    {
        var (client, _) = await Student(argument: 0.5, module: 0.2);
        var (conversationId, _) = await Start(client, "salut");

        Assert.Null(await PlanOf(client, conversationId));
        var suggestions = await client.GetFromJsonAsync<List<JsonElement>>("/api/course/suggestions");
        Assert.InRange(suggestions!.Count, 1, 3);
        Assert.All(suggestions, s => Assert.StartsWith("Je veux", s.GetProperty("message").GetString()));
    }

    [Fact]
    public async Task TheHomePage_ShowsTheTest_WhereTheCourseStopped_AndTheWeek()
    {
        var (client, _) = await Student(argument: 0.2, module: 0.3);
        var due = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(6).ToString("yyyy-MM-dd");
        var (conversationId, _) = await Start(client, "j'ai un DS jeudi sur les complexes",
            ("creer_plan", $$"""{"intention":"revision","notion_id":"{{_argument}}","echeance":"{{due}}"}"""));
        Assert.Contains("passe sa date dans « echeance »", _ai.LastRequest!.SystemPrompt);
        Assert.False(_ai.Calls[^1].Outcome.IsError, _ai.Calls[^1].Outcome.Content);
        await Say(client, conversationId, "ok", ("terminer_etape", """{"etape_id":"e1","resultat":"fragile"}"""));

        var home = await client.GetFromJsonAsync<JsonElement>("/api/home?tzOffset=-60");

        Assert.Equal(due, home.GetProperty("nextTest").GetProperty("date").GetString());
        Assert.Equal("nombres complexes", home.GetProperty("nextTest").GetProperty("topic").GetString());
        var resume = home.GetProperty("resume");
        Assert.Equal(conversationId, resume.GetProperty("conversationId").GetGuid());
        Assert.Equal("Ch. 1 Nombres complexes", resume.GetProperty("chapter").GetString());
        Assert.StartsWith("Reprise : ", resume.GetProperty("step").GetString());
        Assert.Contains("étape 2 sur", resume.GetProperty("step").GetString());
        var chapter = Assert.Single(home.GetProperty("programme").EnumerateArray());
        Assert.True(chapter.GetProperty("current").GetBoolean());
        Assert.Equal(7, home.GetProperty("week").GetProperty("days").GetArrayLength());
        Assert.True(home.GetProperty("week").GetProperty("totalMinutes").GetInt32() >= 1);
    }

    [Fact]
    public async Task ATestDate_InThePast_IsRefused()
    {
        var (client, _) = await Student();
        await Start(client, "j'ai un DS sur les complexes",
            ("creer_plan", $$"""{"intention":"revision","notion_id":"{{_argument}}","echeance":"2020-01-01"}"""));
        Assert.True(_ai.Calls[^1].Outcome.IsError);
        Assert.Contains("echeance", _ai.Calls[^1].Outcome.Content);
    }
}
