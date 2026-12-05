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

namespace MonProfAI.Tests.Programme;

/// <summary>
/// The questionnaire drives the programme (home page, referential), and the teacher's course joined to a course ends
/// up in the tutor's prompt. Real API, in-memory database, scripted model.
/// </summary>
public class ProgrammeAndDocumentsEndpointTests : IDisposable
{
    private const string JwtSecret = "your-super-secret-key-change-this-in-production-at-least-32-characters-long!";

    private readonly ScriptedAi _ai = new();
    private readonly WebApplicationFactory<Program> _factory;

    private sealed class ScriptedAi : IAiChatService
    {
        public AiChatRequest? LastRequest { get; private set; }
        public string Transcription { get; set; } = "";

        public async IAsyncEnumerable<string> StreamReplyAsync(
            AiChatRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            await Task.Yield();
            yield return Transcription;
        }

        public async IAsyncEnumerable<AiAgentEvent> RunAgentAsync(
            AiChatRequest request, IReadOnlyList<AiTool> tools, AiToolExecutor executeTool, int maxSteps = 8,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            await Task.Yield();
            yield return new AiTextDelta("D'accord.");
        }
    }

    public ProgrammeAndDocumentsEndpointTests()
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
        var francais = new Subject { Code = "francais", Name = "Français" };
        var sciences = new Subject { Code = "sciences", Name = "Sciences et technologie" };
        Chapter Chapter(Subject subject, SchoolLevel level, int order, string title)
        {
            var c = new Chapter { Subject = subject, SchoolLevel = level, Order = order, Title = title };
            c.Notions.Add(new Notion { Title = $"{title} : notion", Order = 1 });
            return c;
        }
        db.AddRange(
            Chapter(maths, SchoolLevel.Sixieme, 1, "Nombres décimaux"),
            Chapter(maths, SchoolLevel.Sixieme, 2, "Fractions"),
            Chapter(maths, SchoolLevel.Troisieme, 1, "Fonctions"),
            Chapter(francais, SchoolLevel.Sixieme, 1, "Le conte"),
            Chapter(sciences, SchoolLevel.Sixieme, 1, "Le vivant"));
        db.SaveChanges();
    }

    public void Dispose() => _factory.Dispose();

    private async Task<HttpClient> Student(SchoolLevel level, params string[] subjects)
    {
        var userId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MonProfAIDbContext>();
            db.LearnerProfiles.Add(new LearnerProfile
            {
                UserId = userId, SchoolLevel = level, StrugglingSubjects = subjects.ToList(), OnboardingCompleted = true,
                CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
            });
            db.SaveChanges();
        }
        var client = _factory.CreateClient();
        var (token, _) = await new AuthService(JwtSecret).GenerateTokensAsync(userId);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<HttpResponseMessage> Upload(HttpClient client, string name, byte[] content, string type)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(type);
        form.Add(file, "file", name);
        return await client.PostAsync("/api/course/documents", form);
    }

    [Fact]
    public async Task TheHomePage_ShowsTheProgrammeOfHisClass_InHisSubjects()
    {
        var client = await Student(SchoolLevel.Sixieme, "Français", "SVT", "Anglais", "Autre");

        var home = await client.GetFromJsonAsync<JsonElement>("/api/home?tzOffset=0");

        var programme = home.GetProperty("programme").EnumerateArray()
            .Select(c => $"{c.GetProperty("subject").GetString()} {c.GetProperty("number").GetInt32()} {c.GetProperty("title").GetString()}")
            .ToList();
        Assert.Equal(new[] { "Français 1 Le conte", "Sciences et technologie 1 Le vivant" }, programme);
        Assert.Equal(new[] { "Anglais", "Autre" }, home.GetProperty("missingSubjects").EnumerateArray().Select(s => s.GetString()));
    }

    [Fact]
    public async Task TheReferential_HasHisSubjects_UpToHisClass()
    {
        var client = await Student(SchoolLevel.Sixieme, "Mathématiques");

        var subjects = await client.GetFromJsonAsync<JsonElement>("/api/notions");

        var subject = Assert.Single(subjects.EnumerateArray());
        Assert.Equal("maths", subject.GetProperty("code").GetString());
        Assert.Equal(new[] { "Nombres décimaux", "Fractions" },
            subject.GetProperty("chapters").EnumerateArray().Select(c => c.GetProperty("title").GetString()));
    }

    [Fact]
    public async Task TheTeachersCourse_JoinedToACourse_IsInPaulsPrompt()
    {
        var client = await Student(SchoolLevel.Sixieme, "Mathématiques");
        var upload = await Upload(client, "cours fractions.txt",
            Encoding.UTF8.GetBytes("Chapitre 3 : les fractions\n\nDéfinition : a/b est le nombre qui, multiplié par b, donne a."), "text/plain");
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var document = await upload.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("texte", document.GetProperty("kind").GetString());
        var documentId = document.GetProperty("id").GetGuid();

        var body = await (await client.PostAsJsonAsync("/api/tutor/ask",
            new { message = "Voici le cours de mon prof", mode = "course", documentIds = new[] { documentId } })).Content.ReadAsStringAsync();
        var conversationId = Guid.Parse(Regex.Match(body, "\"conversationId\":\"([0-9a-f-]+)\"").Groups[1].Value);

        Assert.Contains("<support fichier=\"cours fractions.txt\">", _ai.LastRequest!.SystemPrompt);
        Assert.Contains("multiplié par b, donne a", _ai.LastRequest.SystemPrompt);
        Assert.Contains("[Support de cours joint : cours fractions.txt]", _ai.LastRequest.Messages[^1].Content);

        // The next answers still follow it, and the course page lists it.
        await client.PostAsJsonAsync("/api/tutor/ask", new { message = "On commence ?", conversationId });
        Assert.Contains("multiplié par b, donne a", _ai.LastRequest.SystemPrompt);
        var course = await client.GetFromJsonAsync<JsonElement>($"/api/conversations/{conversationId}/course");
        Assert.Equal("cours fractions.txt", Assert.Single(course.GetProperty("documents").EnumerateArray()).GetProperty("fileName").GetString());

        // Another student cannot join it to his course.
        var other = await Student(SchoolLevel.Sixieme);
        await other.PostAsJsonAsync("/api/tutor/ask", new { message = "Salut", mode = "course", documentIds = new[] { documentId } });
        Assert.DoesNotContain("<support", _ai.LastRequest.SystemPrompt);
    }

    [Fact]
    public async Task APhotoOfTheCourse_IsTranscribed()
    {
        var client = await Student(SchoolLevel.Sixieme, "Mathématiques");
        _ai.Transcription = "Définition : un nombre décimal s'écrit avec une virgule. Exemple : $3{,}25$.";
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

        var upload = await Upload(client, "IMG_2041.png", png, "image/png");

        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var document = await upload.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("image", document.GetProperty("kind").GetString());
        Assert.StartsWith("Définition : un nombre décimal", document.GetProperty("preview").GetString());
        Assert.Equal("image/png", Assert.Single(_ai.LastRequest!.Messages[0].Images!).MediaType);
    }

    [Fact]
    public async Task AnUnknownFile_OrAnEmptyScan_IsRefused_WithTheReason()
    {
        var client = await Student(SchoolLevel.Sixieme);

        var exe = await Upload(client, "jeu.exe", [1, 2, 3], "application/octet-stream");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, exe.StatusCode);
        Assert.Contains("PDF, Word", await exe.Content.ReadAsStringAsync());

        _ai.Transcription = "AUCUN TEXTE";
        var selfie = await Upload(client, "moi.jpg", [0xFF, 0xD8, 0xFF, 0xE0, 1, 2], "image/jpeg");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, selfie.StatusCode);
    }
}
