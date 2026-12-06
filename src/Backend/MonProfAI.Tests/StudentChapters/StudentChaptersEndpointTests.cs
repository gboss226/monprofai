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
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;
using MonProfAI.Infrastructure.Services;
using Xunit;

namespace MonProfAI.Tests.StudentChapters;

/// <summary>
/// « Mes chapitres » and the teacher's course filed under a chapter: Paul builds the course on it, and asks for it once
/// when there is none. Real API, in-memory database, scripted model.
/// </summary>
public class StudentChaptersEndpointTests : IDisposable
{
    private const string JwtSecret = "your-super-secret-key-change-this-in-production-at-least-32-characters-long!";

    private readonly ScriptedAi _ai = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly Guid _fractions;
    private readonly Guid _fractionsNotion;

    /// <summary>Answers « D'accord. », after calling <see cref="NextTool"/> if one is set (once).</summary>
    private sealed class ScriptedAi : IAiChatService
    {
        public AiChatRequest? LastRequest { get; private set; }
        public IReadOnlyList<string> LastTools { get; private set; } = [];
        public (string Name, string Input)? NextTool { get; set; }
        public AiToolOutcome? LastOutcome { get; private set; }

        public async IAsyncEnumerable<string> StreamReplyAsync(
            AiChatRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            await Task.Yield();
            yield return "";
        }

        public async IAsyncEnumerable<AiAgentEvent> RunAgentAsync(
            AiChatRequest request, IReadOnlyList<AiTool> tools, AiToolExecutor executeTool, int maxSteps = 8,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            LastTools = tools.Select(t => t.Name).ToList();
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

    public StudentChaptersEndpointTests()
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
        _fractions = fractions.Id;
        _fractionsNotion = fractions.Notions.Single().Id;
    }

    public void Dispose() => _factory.Dispose();

    private async Task<HttpClient> Student()
    {
        var userId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MonProfAIDbContext>();
            db.LearnerProfiles.Add(new LearnerProfile
            {
                UserId = userId, SchoolLevel = SchoolLevel.Sixieme, StrugglingSubjects = ["Mathématiques", "Histoire-Géographie"],
                OnboardingCompleted = true, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
            });
            db.SaveChanges();
        }
        var client = _factory.CreateClient();
        var (token, _) = await new AuthService(JwtSecret).GenerateTokensAsync(userId);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<HttpResponseMessage> Upload(HttpClient client, string query, string name, string text)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(text));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(file, "file", name);
        return await client.PostAsync($"/api/course/documents{query}", form);
    }

    private static async Task<(Guid Id, string Body)> Ask(HttpClient client, object request)
    {
        var body = await (await client.PostAsJsonAsync("/api/tutor/ask", request)).Content.ReadAsStringAsync();
        var match = Regex.Match(body, "\"conversationId\":\"([0-9a-f-]+)\"");
        return (match.Success ? Guid.Parse(match.Groups[1].Value) : Guid.Empty, body);
    }

    private const string Revolution =
        "La Révolution française\n\n1789 : prise de la Bastille le 14 juillet. La Déclaration des droits de l'homme et du citoyen est votée le 26 août.";

    [Fact]
    public async Task AChapterOfMine_WithMyTeachersCourse_IsWhatPaulBuildsTheCourseOn()
    {
        var client = await Student();
        var created = await client.PostAsJsonAsync("/api/chapters/mine", new { subject = "Histoire-Géographie", title = "  La Révolution   française " });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var chapter = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("La Révolution française", chapter.GetProperty("title").GetString());
        var chapterId = chapter.GetProperty("id").GetGuid();

        var upload = await Upload(client, $"?studentChapterId={chapterId}", "cours revolution.txt", Revolution);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        Assert.True((await upload.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("filed").GetBoolean());

        var mine = await client.GetFromJsonAsync<JsonElement>("/api/chapters/mine");
        var listed = Assert.Single(mine.EnumerateArray());
        Assert.Equal("cours revolution.txt", Assert.Single(listed.GetProperty("documents").EnumerateArray()).GetProperty("fileName").GetString());

        // A course started from the chapter: Paul has the course, and does not ask for it.
        var (conversationId, _) = await Ask(client, new { message = "Bonjour", mode = "course", studentChapterId = chapterId });
        Assert.Contains("<support fichier=\"cours revolution.txt\">", _ai.LastRequest!.SystemPrompt);
        Assert.Contains("prise de la Bastille", _ai.LastRequest.SystemPrompt);
        Assert.Contains("« La Révolution française »", _ai.LastRequest.SystemPrompt);
        Assert.DoesNotContain("demander_support", _ai.LastTools);

        // The course page lists it.
        var course = await client.GetFromJsonAsync<JsonElement>($"/api/conversations/{conversationId}/course");
        Assert.Equal("cours revolution.txt", Assert.Single(course.GetProperty("documents").EnumerateArray()).GetProperty("fileName").GetString());
        Assert.Equal(chapterId, course.GetProperty("studentChapterId").GetGuid());
    }

    [Fact]
    public async Task AChapter_IsChecked_AndRemovedWithItsCourse()
    {
        var client = await Student();
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/chapters/mine", new { subject = "Astrologie", title = "Les signes" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/chapters/mine", new { subject = "Français", title = " " })).StatusCode);

        var chapterId = (await (await client.PostAsJsonAsync("/api/chapters/mine", new { subject = "Français", title = "Le conte" }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Another student can neither file under it nor start a course on it.
        var other = await Student();
        var refused = await Upload(other, $"?studentChapterId={chapterId}", "conte.txt", "Il était une fois un conte de fées assez long.");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Contains("introuvable", await refused.Content.ReadAsStringAsync());
        Assert.Contains("introuvable", (await Ask(other, new { message = "Bonjour", mode = "course", studentChapterId = chapterId })).Body);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/chapters/mine/{chapterId}")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Upload(client, $"?studentChapterId={chapterId}", "conte.txt", "Il était une fois un conte de fées assez long.")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/chapters/mine/{chapterId}")).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<JsonElement>("/api/chapters/mine")).EnumerateArray());
        using var scope = _factory.Services.CreateScope();
        Assert.Empty(scope.ServiceProvider.GetRequiredService<MonProfAIDbContext>().CourseDocuments);
    }

    [Fact]
    public async Task WithoutTheTeachersCourse_PaulAsksForItOnce_ThenBuildsTheCourseHimself()
    {
        var client = await Student();
        var (conversationId, _) = await Ask(client, new { message = "Bonjour", mode = "course" });
        Assert.Contains("appelle demander_support", _ai.LastRequest!.SystemPrompt);
        Assert.Contains("demander_support", _ai.LastTools);

        _ai.NextTool = ("demander_support", """{"sujet":"les fractions"}""");
        var (_, body) = await Ask(client, new { message = "Je veux travailler les fractions", conversationId });
        Assert.False(_ai.LastOutcome!.IsError);
        Assert.Contains("\"type\":\"demande_support\"", body);
        Assert.Contains("les fractions", body);

        // He has none: Paul does not ask again, and builds the course himself.
        _ai.NextTool = ("demander_support", """{"sujet":"les fractions"}""");
        await Ask(client, new { message = "Je n'ai pas de support", conversationId });
        Assert.True(_ai.LastOutcome!.IsError);
        Assert.Contains("ne le redemande pas", _ai.LastRequest!.SystemPrompt);
        Assert.Contains("construis le cours toi-même", _ai.LastRequest.SystemPrompt);
    }

    [Fact]
    public async Task TheCourseFiledUnderAChapterOfTheProgramme_IsUsedByItsCourses_AndPaulCanPickIt()
    {
        var client = await Student();
        var upload = await Upload(client, $"?chapterId={_fractions}", "fractions.txt", "Les fractions : a/b est le quotient de a par b. Deux fractions sont égales si…");
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await Upload(client, $"?chapterId={Guid.NewGuid()}", "x.txt", "Un chapitre qui n'existe pas du tout.")).StatusCode);

        // The chapter page lists it.
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/programme/chapters/{_fractions}");
        Assert.True(Assert.Single(detail.GetProperty("documents").EnumerateArray()).GetProperty("filed").GetBoolean());

        // So does the programme, under its chapter, to add it before starting a course.
        var programme = await client.GetFromJsonAsync<JsonElement>("/api/programme");
        var listed = programme.GetProperty("subjects").EnumerateArray()
            .SelectMany(s => s.GetProperty("chapters").EnumerateArray())
            .Single(c => c.GetProperty("id").GetGuid() == _fractions);
        Assert.Equal("fractions.txt", Assert.Single(listed.GetProperty("documents").EnumerateArray()).GetProperty("fileName").GetString());

        // A course on a notion of the chapter does not ask for the teacher's course again.
        await Ask(client, new { message = "Bonjour", mode = "course", notionId = _fractionsNotion });
        Assert.DoesNotContain("demander_support", _ai.LastTools);

        // A course on a notion of the chapter follows it from the start.
        await Ask(client, new { message = "Bonjour", mode = "course", notionId = _fractionsNotion });
        Assert.Contains("<support fichier=\"fractions.txt\">", _ai.LastRequest!.SystemPrompt);

        // A course started without a notion lists it, and Paul takes it when the subject matches.
        var (conversationId, _) = await Ask(client, new { message = "Bonjour", mode = "course" });
        Assert.Contains($"[chapitre_id {_fractions}] Mathématiques · « Fractions » : fractions.txt", _ai.LastRequest!.SystemPrompt);
        _ai.NextTool = ("utiliser_supports", $$"""{"chapitre_id":"{{_fractions}}"}""");
        var (_, body) = await Ask(client, new { message = "Les fractions", conversationId });
        Assert.False(_ai.LastOutcome!.IsError);
        Assert.Contains("a/b est le quotient", _ai.LastOutcome.Content);
        Assert.Contains("\"type\":\"supports\"", body);
        await Ask(client, new { message = "On y va", conversationId });
        Assert.Contains("<support fichier=\"fractions.txt\">", _ai.LastRequest!.SystemPrompt);

        // Another student's course does not see it.
        var other = await Student();
        await Ask(other, new { message = "Bonjour", mode = "course" });
        Assert.DoesNotContain("fractions.txt", _ai.LastRequest!.SystemPrompt);
    }
}
