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
using MonProfAI.Application.UseCases.Course;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;
using MonProfAI.Infrastructure.Services;
using Xunit;

namespace MonProfAI.Tests.Course;

/// <summary>
/// The guided course on the real API and an in-memory database. A scripted model calls the course tools, so the
/// server-side rules (notion choice, exercises, hint ladder, mastery) are tested without any real model call.
/// </summary>
public class CourseEndpointTests : IDisposable
{
    private const string JwtSecret = "your-super-secret-key-change-this-in-production-at-least-32-characters-long!";

    private readonly Guid _notionId = Guid.NewGuid();
    private readonly ScriptedAgent _ai = new();
    private readonly WebApplicationFactory<Program> _factory;

    /// <summary>Plays one script of tool calls per question. "{EX}" stands for the last exercise id it was given.</summary>
    private sealed class ScriptedAgent : IAiChatService
    {
        public Queue<List<(string Name, string Input)>> Turns { get; } = new();
        public List<AiToolCalled> Calls { get; } = new();
        public AiChatRequest? LastRequest { get; private set; }
        public IReadOnlyList<AiTool>? LastTools { get; private set; }
        private string? _exerciseId;

        public IAsyncEnumerable<string> StreamReplyAsync(AiChatRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public async IAsyncEnumerable<AiAgentEvent> RunAgentAsync(
            AiChatRequest request, IReadOnlyList<AiTool> tools, AiToolExecutor executeTool, int maxSteps = 8,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            LastTools = tools;
            var script = Turns.Count > 0 ? Turns.Dequeue() : new List<(string, string)>();
            foreach (var (name, json) in script)
            {
                var input = JsonDocument.Parse(json.Replace("{EX}", _exerciseId)).RootElement.Clone();
                var outcome = await executeTool(name, input, cancellationToken);
                if (outcome.Payload is CourseEventPayload { Data: var data } && data["type"]?.GetValue<string>() == "exercice")
                    _exerciseId = data["exercice_id"]!.GetValue<string>();
                var called = new AiToolCalled(name, input, outcome);
                Calls.Add(called);
                yield return called;
            }
            yield return new AiTextDelta("D'accord.");
        }
    }

    public CourseEndpointTests()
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
        chapter.Notions.Add(new Notion { Id = _notionId, Title = "Forme trigonométrique d'un nombre complexe", Order = 4 });
        db.Add(chapter);
        db.SaveChanges();
    }

    public void Dispose() => _factory.Dispose();

    private async Task<HttpClient> Student()
    {
        var client = _factory.CreateClient();
        var (token, _) = await new AuthService(JwtSecret).GenerateTokensAsync(Guid.NewGuid());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static Guid ConversationIdFrom(string sse) =>
        Guid.Parse(Regex.Match(sse, "\"conversationId\":\"([0-9a-f-]+)\"").Groups[1].Value);

    private async Task<(Guid ConversationId, string Body)> StartCourse(HttpClient client, Guid? notionId, params (string, string)[] firstTurn)
    {
        _ai.Turns.Enqueue(firstTurn.ToList());
        var body = await (await client.PostAsJsonAsync("/api/tutor/ask",
            new { message = "Je suis prêt.", mode = "course", notionId })).Content.ReadAsStringAsync();
        return (ConversationIdFrom(body), body);
    }

    private async Task<string> Say(HttpClient client, Guid conversationId, string message, params (string, string)[] turn)
    {
        _ai.Turns.Enqueue(turn.ToList());
        return await (await client.PostAsJsonAsync("/api/tutor/ask", new { message, conversationId })).Content.ReadAsStringAsync();
    }

    private sealed record ResultBody(bool Succeeded, int HintsUsed, int Attempts, double MasteryBefore, double MasteryAfter);

    private sealed record HintBody(int Level, string Content);

    private sealed record ExerciseBody(Guid Id, string Statement, string Status, List<HintBody> Hints, List<JsonElement> Attempts, ResultBody? Result);

    private sealed record CourseBody(Guid? NotionId, string? NotionTitle, List<ExerciseBody> Exercises);

    [Fact]
    public async Task FromHome_TheTutorReadsTheProgress_AndChoosesTheNotion()
    {
        var client = await Student();

        var (conversationId, body) = await StartCourse(client, null,
            ("lire_progression", "{}"),
            ("choisir_notion", $$"""{"notion_id":"{{_notionId}}"}"""));

        Assert.Contains("Aucune notion n'est encore choisie", _ai.LastRequest!.SystemPrompt);
        Assert.Contains(_ai.LastTools!, t => t.Name == "proposer_exercice");
        Assert.Contains(_ai.LastTools!, t => t.Name == "dessiner_repere");
        Assert.Contains("Notions suggérées", _ai.Calls[0].Outcome.Content);
        Assert.Contains(_notionId.ToString(), _ai.Calls[0].Outcome.Content);
        Assert.Contains("event: course\ndata: {\"type\":\"notion\"", body);

        var course = await client.GetFromJsonAsync<CourseBody>($"/api/conversations/{conversationId}/course");
        Assert.Equal(_notionId, course!.NotionId);
        Assert.Equal("Forme trigonométrique d'un nombre complexe", course.NotionTitle);
        var conversation = await client.GetStringAsync($"/api/conversations/{conversationId}");
        Assert.Contains("\"mode\":\"course\"", conversation);
    }

    [Fact]
    public async Task AGuidedExercise_FollowsTheHintLadder_AndUpdatesMastery()
    {
        var client = await Student();
        var (conversationId, _) = await StartCourse(client, _notionId,
            ("proposer_exercice", """{"enonce":"Écris $z = 1 + i$ sous forme trigonométrique."}"""));

        await Say(client, conversationId, "r = 2 ?",
            ("enregistrer_reponse", """{"exercice_id":"{EX}","reponse":"r = 2","juste":false,"commentaire":"Le module est mal calculé."}"""),
            ("donner_indice", """{"exercice_id":"{EX}","niveau":2,"contenu":"Méthode..."}"""),
            ("donner_indice", """{"exercice_id":"{EX}","niveau":1,"contenu":"Le module vaut $\\sqrt{a^2+b^2}$."}"""));
        Assert.True(_ai.Calls[^2].Outcome.IsError);           // level 2 before level 1: refused
        Assert.Contains("Débloque d'abord l'indice 1", _ai.Calls[^2].Outcome.Content);
        Assert.False(_ai.Calls[^1].Outcome.IsError);

        var body = await Say(client, conversationId, "$\\sqrt{2}(\\cos(\\pi/4) + i\\sin(\\pi/4))$",
            ("enregistrer_reponse", """{"exercice_id":"{EX}","reponse":"√2(cos π/4 + i sin π/4)","juste":true}"""));
        Assert.Contains("\"resultat\":{\"reussi\":true", body);

        var course = await client.GetFromJsonAsync<CourseBody>($"/api/conversations/{conversationId}/course");
        var exercise = Assert.Single(course!.Exercises);
        Assert.Equal("Solved", exercise.Status);
        Assert.Equal(new[] { 1 }, exercise.Hints.Select(h => h.Level));
        Assert.Equal(2, exercise.Attempts.Count);
        // MasteryRule: 0.3 → success with 1 hint and 2 answers = 0.3 + 0.35 × 0.9 × 0.7.
        Assert.Equal(0.5205, exercise.Result!.MasteryAfter, precision: 6);
        var progress = await client.GetStringAsync("/api/progress");
        Assert.Contains("\"score\":0.5205", progress);
    }

    [Fact]
    public async Task TheSolution_IsRefusedFirst_ThenAllowedAfterThreeWrongAnswers_AndCountsAsAFailure()
    {
        var client = await Student();
        var (conversationId, _) = await StartCourse(client, _notionId,
            ("proposer_exercice", """{"enonce":"Calcule le module de $3 + 4i$."}"""),
            ("donner_indice", """{"exercice_id":"{EX}","niveau":4,"contenu":"La solution."}"""));
        Assert.True(_ai.Calls[^1].Outcome.IsError);
        Assert.Contains("La solution complète se débloque", _ai.Calls[^1].Outcome.Content);

        var wrong = """{"exercice_id":"{EX}","reponse":"7","juste":false}""";
        await Say(client, conversationId, "7", ("enregistrer_reponse", wrong), ("enregistrer_reponse", wrong), ("enregistrer_reponse", wrong),
            ("donner_indice", """{"exercice_id":"{EX}","niveau":4,"contenu":"$|3+4i| = \\sqrt{9+16} = 5$"}"""));
        Assert.False(_ai.Calls[^1].Outcome.IsError);

        var course = await client.GetFromJsonAsync<CourseBody>($"/api/conversations/{conversationId}/course");
        var result = course!.Exercises.Single().Result!;
        Assert.False(result.Succeeded);
        Assert.True(result.MasteryAfter < result.MasteryBefore);
    }

    [Fact]
    public async Task ProposingAnExercise_NeedsANotion()
    {
        var client = await Student();

        await StartCourse(client, null, ("proposer_exercice", """{"enonce":"Un exercice."}"""));

        Assert.True(_ai.Calls[^1].Outcome.IsError);
        Assert.Contains("choisis d'abord la notion", _ai.Calls[^1].Outcome.Content);
    }

    [Fact]
    public async Task AnExerciseFromAnotherCourse_IsRefused()
    {
        var client = await Student();
        await StartCourse(client, _notionId, ("proposer_exercice", """{"enonce":"Exercice du premier cours."}"""));

        // A second course of the same student tries to record an answer on the first course's exercise.
        await StartCourse(client, _notionId, ("enregistrer_reponse", """{"exercice_id":"{EX}","reponse":"5","juste":true}"""));

        Assert.True(_ai.Calls[^1].Outcome.IsError);
        Assert.Contains("n'existe pas dans ce cours", _ai.Calls[^1].Outcome.Content);
    }

    [Fact]
    public async Task TheAnalysis_IsSaved_AndMethodErrorsShowInTheProgress()
    {
        var client = await Student();
        var (conversationId, _) = await StartCourse(client, _notionId,
            ("proposer_exercice", """{"enonce":"Écris $z = 1 + i$ sous forme trigonométrique."}"""));

        await Say(client, conversationId, "r = 1 + 1 = 2, puis...",
            ("enregistrer_reponse", """{"exercice_id":"{EX}","reponse":"r = 2","analyse":"erreur_methode","commentaire":"Le module n'est pas la somme."}"""),
            ("enregistrer_reponse", """{"exercice_id":"{EX}","reponse":"r = √1 + 1","analyse":"erreur_calcul"}"""),
            ("enregistrer_reponse", """{"exercice_id":"{EX}","reponse":"r = √2","analyse":"juste","finale":false}"""),
            ("enregistrer_reponse", """{"exercice_id":"{EX}","reponse":"?","analyse":"peut-etre"}"""),
            ("lire_progression", "{}"));

        Assert.Contains("Étape juste", _ai.Calls[^3].Outcome.Content);
        Assert.True(_ai.Calls[^2].Outcome.IsError);
        Assert.Contains("Erreurs de méthode récentes", _ai.Calls[^1].Outcome.Content);
        Assert.Contains("Forme trigonométrique d'un nombre complexe", _ai.Calls[^1].Outcome.Content);

        var course = await client.GetFromJsonAsync<CourseBody>($"/api/conversations/{conversationId}/course");
        var exercise = Assert.Single(course!.Exercises);
        Assert.Equal("InProgress", exercise.Status);                // the right intermediate step finished nothing
        Assert.Equal(2, exercise.Attempts.Count);
        Assert.Equal("methode", exercise.Attempts[0].GetProperty("errorKind").GetString());
        Assert.Equal("Forme trigonométrique d'un nombre complexe", exercise.Attempts[0].GetProperty("difficultyNotion").GetString());
        Assert.Equal("calcul", exercise.Attempts[1].GetProperty("errorKind").GetString());
        Assert.Equal(JsonValueKind.Null, exercise.Attempts[1].GetProperty("difficultyNotion").ValueKind);
    }

    [Fact]
    public async Task TheTimer_IsSentToThePage_AndChecked()
    {
        var client = await Student();
        var (_, body) = await StartCourse(client, _notionId,
            ("chrono", """{"action":"demarrer","mode":"examen","libelle":"Examen","parties":[{"libelle":"Exercice 1","minutes":10},{"libelle":"Exercice 2","minutes":15}]}"""),
            ("chrono", """{"action":"demarrer","mode":"defi","minutes":300}"""),
            ("chrono", """{"action":"demarrer","mode":"defi","minutes":0.2}"""),
            ("chrono", """{"action":"demarrer","mode":"sprint","minutes":5}"""),
            ("chrono", """{"action":"arreter"}"""));

        Assert.False(_ai.Calls[0].Outcome.IsError);
        Assert.Contains("25 min en 2 partie(s)", _ai.Calls[0].Outcome.Content);
        Assert.Contains("\"type\":\"chrono\",\"action\":\"demarrer\",\"mode\":\"examen\"", body);
        Assert.Contains("\"parties\":[{\"libelle\":\"Exercice 1\",\"minutes\":10}", body);
        Assert.True(_ai.Calls[1].Outcome.IsError);                  // more than 240 minutes
        Assert.True(_ai.Calls[2].Outcome.IsError);                  // less than a minute
        Assert.True(_ai.Calls[3].Outcome.IsError);                  // unknown mode
        Assert.Contains("\"type\":\"chrono\",\"action\":\"arreter\"", body);
    }

    [Fact]
    public async Task AnExamExercise_CanBeOnAnotherNotion_ButNotAnUnknownOne()
    {
        var client = await Student();
        await StartCourse(client, null,
            ("proposer_exercice", $$"""{"enonce":"Un exercice d'examen.","notion_id":"{{_notionId}}"}"""),
            ("proposer_exercice", $$"""{"enonce":"Un autre.","notion_id":"{{Guid.NewGuid()}}"}"""));

        Assert.False(_ai.Calls[0].Outcome.IsError);
        Assert.True(_ai.Calls[1].Outcome.IsError);
        Assert.Contains("cette notion n'existe pas", _ai.Calls[1].Outcome.Content);
    }

    [Fact]
    public async Task AnUnknownMode_Returns400()
    {
        var client = await Student();

        var response = await client.PostAsJsonAsync("/api/tutor/ask", new { message = "Salut", mode = "karaoke" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AnotherStudentsCourse_IsNotFound()
    {
        var (conversationId, _) = await StartCourse(await Student(), _notionId);

        var response = await (await Student()).GetAsync($"/api/conversations/{conversationId}/course");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
