using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Course;
using MonProfAI.Application.UseCases.Flashcards;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;
using MonProfAI.Infrastructure.Services;
using Xunit;

namespace MonProfAI.Tests.Sessions;

/// <summary>Search in past sessions (pure).</summary>
public class SessionSearchTests
{
    private static SessionText Session(string name, int daysAgo, string? summary = null, params string[] exercises) =>
        new(Guid.NewGuid(), DateTime.UtcNow.AddDays(-daysAgo), name, null, null, summary, exercises);

    [Fact]
    public void Find_IgnoresAccentsPluralAndSmallWords_AndPutsTheBestFirst()
    {
        var pizza = Session("Cours particulier", 5, null, "Une pizza est partagée en 4 : quelle fraction de la pizza mange Léa ?");
        var both = Session("Fractions égales", 2, "Il a compris les fractions égales et la simplification.");
        var other = Session("Le théorème de Pythagore", 1, "Calcul de l'hypoténuse.");

        var found = SessionSearch.Find("les fractions égales", [pizza, both, other]);

        Assert.Equal([both.Id, pizza.Id], found.Select(s => s.Id));
        Assert.Equal([other.Id], SessionSearch.Find("pythagore", [pizza, both, other]).Select(s => s.Id));
        Assert.Empty(SessionSearch.Find("la séance de la dernière fois", [pizza, both, other]));
        Assert.Empty(SessionSearch.Find("conjugaison", [pizza, both, other]));
    }

    [Fact]
    public void Find_KeepsTheMostRecentWhenTheyMatchAsWell()
    {
        var old = Session("Fractions", 30);
        var recent = Session("Fractions", 3);
        Assert.Equal([recent.Id], SessionSearch.Find("fraction", [old, recent], max: 1).Select(s => s.Id));
    }
}

/// <summary>Paul's verdict on a flashcard answer (pure).</summary>
public class FlashcardVerdictTests
{
    [Theory]
    [InlineData("JUSTE\nBravo, c'est la bonne définition.", "juste", "Bravo, c'est la bonne définition.")]
    [InlineData("**Presque**\nIl manque le dénominateur.", "presque", "Il manque le dénominateur.")]
    [InlineData("FAUX.\nC'est $a \\times b$, pas $a + b$.", "faux", "C'est $a \\times b$, pas $a + b$.")]
    [InlineData("JUSTE", "juste", "C'est juste !")]
    [InlineData("Je pense que c'est bien.", "presque", "Je pense que c'est bien.")]
    public void Parse_ReadsTheVerdictOnTheFirstLine(string reply, string verdict, string feedback)
    {
        var dto = CheckFlashcardAnswerCommandHandler.Parse(reply);
        Assert.Equal(verdict, dto.Verdict);
        Assert.Equal(feedback, dto.Feedback);
    }
}

/// <summary>Renaming a session, Paul searching the student's history, and checking a flashcard answer. Real API, scripted model.</summary>
public class SessionHistoryEndpointTests : IDisposable
{
    private const string JwtSecret = "your-super-secret-key-change-this-in-production-at-least-32-characters-long!";

    private readonly ScriptedAi _ai = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly Guid _notion;

    private sealed class ScriptedAi : IAiChatService
    {
        public AiChatRequest? LastRequest { get; private set; }
        public (string Name, string Input)? NextTool { get; set; }
        public AiToolOutcome? LastOutcome { get; private set; }
        public string Reply { get; set; } = "JUSTE\nBravo !";

        public async IAsyncEnumerable<string> StreamReplyAsync(
            AiChatRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            await Task.Yield();
            yield return Reply;
        }

        public async IAsyncEnumerable<AiAgentEvent> RunAgentAsync(
            AiChatRequest request, IReadOnlyList<AiTool> tools, AiToolExecutor executeTool, int maxSteps = 8,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            if (NextTool is { } call)
            {
                NextTool = null;
                using var doc = JsonDocument.Parse(call.Input);
                var input = doc.RootElement.Clone();
                LastOutcome = await executeTool(call.Name, input, cancellationToken);
                yield return new AiToolCalled(call.Name, input, LastOutcome);
            }
            yield return new AiTextDelta("D'accord.");
        }
    }

    public SessionHistoryEndpointTests()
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
        fractions.Notions.Add(new Notion { Title = "Fractions égales", Order = 1 });
        db.Add(fractions);
        db.SaveChanges();
        _notion = fractions.Notions.Single().Id;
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

    /// <summary>A past course of his on the notion, with a summary and one exercise.</summary>
    private Guid PastCourse(Guid userId, int daysAgo, string summary, string exercise, bool onTheNotion = true)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MonProfAIDbContext>();
        var at = DateTime.UtcNow.AddDays(-daysAgo);
        var course = new Conversation
        {
            UserId = userId, NotionId = onTheNotion ? _notion : null, Mode = ConversationMode.Course, CreatedAt = at, UpdatedAt = at, Summary = summary,
        };
        course.Messages.Add(new ConversationMessage { Role = MessageRole.User, Content = "Bonjour", CreatedAt = at });
        course.Messages.Add(new ConversationMessage { Role = MessageRole.Assistant, Content = "On reprend les fractions ?", CreatedAt = at.AddMinutes(20) });
        db.Conversations.Add(course);
        db.Exercises.Add(new Exercise
        {
            UserId = userId, NotionId = _notion, Statement = exercise, Conversation = course, CreatedAt = at,
        });
        db.SaveChanges();
        return course.Id;
    }

    [Fact]
    public async Task HeRenamesASession_AndAnEmptyNameGivesItsOwnBack()
    {
        var (client, userId) = await Student();
        var id = PastCourse(userId, 2, "Fractions égales vues avec une pizza.", "Une pizza en 4 parts.");

        var renamed = await client.PutAsJsonAsync($"/api/sessions/{id}/title", new { title = "  Révisions   pour le contrôle " });
        Assert.Equal(HttpStatusCode.NoContent, renamed.StatusCode);
        var session = Assert.Single((await client.GetFromJsonAsync<JsonElement>("/api/sessions")).EnumerateArray());
        Assert.Equal("Révisions pour le contrôle", session.GetProperty("title").GetString());
        Assert.True(session.GetProperty("renamed").GetBoolean());

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/sessions/{id}/title", new { title = new string('a', 121) })).StatusCode);
        var (other, _) = await Student();
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"/api/sessions/{id}/title", new { title = "À moi" })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"/api/sessions/{id}/title", new { title = " " })).StatusCode);
        session = Assert.Single((await client.GetFromJsonAsync<JsonElement>("/api/sessions")).EnumerateArray());
        Assert.Equal("Fractions égales", session.GetProperty("title").GetString());
        Assert.False(session.GetProperty("renamed").GetBoolean());
    }

    [Fact]
    public async Task PaulSearchesHisPastSessions_AndIsToldToBuildOnThem()
    {
        var (client, userId) = await Student();
        PastCourse(userId, 9, "Il a compris les fractions égales grâce à la pizza partagée en 4.", "Une pizza est coupée en 4 parts égales : quelle fraction reste-t-il ?");
        PastCourse(userId, 3, "Le théorème de Pythagore, il confond encore l'hypoténuse.", "Calcule l'hypoténuse d'un triangle rectangle de côtés 3 et 4.", onTheNotion: false);

        var body = await (await client.PostAsJsonAsync("/api/tutor/ask", new { message = "Bonjour", mode = "course" })).Content.ReadAsStringAsync();
        var conversationId = Guid.Parse(Regex.Match(body, "\"conversationId\":\"([0-9a-f-]+)\"").Groups[1].Value);
        Assert.Contains("Suivi personnalisé", _ai.LastRequest!.SystemPrompt);
        Assert.Contains("chercher_seances", _ai.LastRequest.SystemPrompt);

        _ai.NextTool = ("chercher_seances", """{"recherche":"les fractions"}""");
        await client.PostAsJsonAsync("/api/tutor/ask", new { message = "Je comprends pas les fractions", conversationId });
        Assert.False(_ai.LastOutcome!.IsError);
        Assert.Contains("pizza partagée en 4", _ai.LastOutcome.Content);
        Assert.DoesNotContain("hypoténuse", _ai.LastOutcome.Content);

        _ai.NextTool = ("chercher_seances", """{"recherche":"la conjugaison"}""");
        await client.PostAsJsonAsync("/api/tutor/ask", new { message = "Et la conjugaison ?", conversationId });
        Assert.Contains("Aucune de ses 2 séances précédentes", _ai.LastOutcome!.Content);
    }

    private async Task<Guid> Card(Guid userId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MonProfAIDbContext>();
        var card = new Flashcard
        {
            UserId = userId, NotionId = _notion, Front = "Quand deux fractions sont-elles égales ?",
            Back = "Quand on multiplie le numérateur et le dénominateur par le même nombre.", Order = 1,
            DueAt = DateTime.UtcNow, CreatedAt = DateTime.UtcNow,
        };
        db.Flashcards.Add(card);
        db.SaveChanges();
        return card.Id;
    }

    private static Task<HttpResponseMessage> Check(HttpClient client, Guid card, string? answer, (string Name, string Type, byte[] Bytes)? file = null)
    {
        var form = new MultipartFormDataContent();
        if (answer is not null)
            form.Add(new StringContent(answer), "answer");
        if (file is { } f)
        {
            var content = new ByteArrayContent(f.Bytes);
            content.Headers.ContentType = new MediaTypeHeaderValue(f.Type);
            form.Add(content, "file", f.Name);
        }
        return client.PostAsync($"/api/flashcards/{card}/check", form);
    }

    [Fact]
    public async Task PaulChecksAFlashcardAnswer_TypedOrInAPhoto()
    {
        var (client, userId) = await Student();
        var card = await Card(userId);

        _ai.Reply = "PRESQUE\nC'est l'idée, mais il faut le **même** nombre en haut et en bas.";
        var typed = await Check(client, card, "quand on multiplie en haut et en bas");
        Assert.Equal(HttpStatusCode.OK, typed.StatusCode);
        var verdict = await typed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("presque", verdict.GetProperty("verdict").GetString());
        Assert.Contains("même", verdict.GetProperty("feedback").GetString());
        Assert.Contains("<verso>", _ai.LastRequest!.SystemPrompt);
        Assert.Contains("quand on multiplie en haut et en bas", _ai.LastRequest.Messages.Single().Content);

        // A capture of his sheet: the image goes to Paul.
        _ai.Reply = "JUSTE\nParfait.";
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D, 0x49, 0x48, 0x44, 0x52];
        var photo = await Check(client, card, null, ("feuille.png", "image/png", png));
        Assert.Equal(HttpStatusCode.OK, photo.StatusCode);
        Assert.Equal("juste", (await photo.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("verdict").GetString());
        Assert.Equal("image/png", Assert.Single(_ai.LastRequest!.Messages.Single().Images!).MediaType);

        // A text file is read.
        var file = await Check(client, card, null, ("reponse.txt", "text/plain", Encoding.UTF8.GetBytes("On multiplie par le même nombre non nul.")));
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Contains("même nombre non nul", _ai.LastRequest!.Messages.Single().Content);

        Assert.Equal(HttpStatusCode.BadRequest, (await Check(client, card, "  ")).StatusCode);
        var (other, _) = await Student();
        Assert.Equal(HttpStatusCode.NotFound, (await Check(other, card, "réponse")).StatusCode);
    }
}
