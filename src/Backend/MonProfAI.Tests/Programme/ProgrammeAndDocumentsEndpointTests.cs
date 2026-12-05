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

    [Fact]
    public async Task TheProgrammePage_ListsHisChapters_AndAChapterHasItsSheet()
    {
        var client = await Student(SchoolLevel.Sixieme, "Mathématiques");

        var programme = await client.GetFromJsonAsync<JsonElement>("/api/programme");
        var subject = Assert.Single(programme.GetProperty("subjects").EnumerateArray());
        Assert.Equal("Mathématiques", subject.GetProperty("name").GetString());
        var chapters = subject.GetProperty("chapters").EnumerateArray().ToList();
        Assert.Equal(new[] { "Nombres décimaux", "Fractions" }, chapters.Select(c => c.GetProperty("title").GetString()));
        Assert.False(chapters[1].GetProperty("hasSheet").GetBoolean());
        var chapterId = chapters[1].GetProperty("id").GetGuid();

        _ai.Transcription = "## Fraction\n\nUne fraction $\\frac{a}{b}$ est le quotient de $a$ par $b$. " + new string('x', 120);
        var sheet = await client.PostAsync($"/api/programme/chapters/{chapterId}/sheet", null);
        Assert.Equal(HttpStatusCode.OK, sheet.StatusCode);
        Assert.Contains("Fractions", _ai.LastRequest!.Messages[0].Content);
        Assert.Contains("programme de 6ème", _ai.LastRequest.Messages[0].Content);

        // Written once for everyone: another student reads it without asking the model again.
        _ai.Transcription = "autre";
        var other = await Student(SchoolLevel.Sixieme, "Mathématiques");
        var detail = await other.GetFromJsonAsync<JsonElement>($"/api/programme/chapters/{chapterId}");
        Assert.StartsWith("## Fraction", detail.GetProperty("sheet").GetString());
        Assert.True(detail.GetProperty("chapter").GetProperty("hasSheet").GetBoolean());
        Assert.Equal(2, detail.GetProperty("chapter").GetProperty("number").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/programme/chapters/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task MySessions_ListMyCourses_WithTheirDocuments()
    {
        var client = await Student(SchoolLevel.Sixieme, "Mathématiques");
        var upload = await (await Upload(client, "cours.txt", Encoding.UTF8.GetBytes("Définition : une fraction est un quotient de deux entiers."), "text/plain"))
            .Content.ReadFromJsonAsync<JsonElement>();
        await client.PostAsJsonAsync("/api/tutor/ask",
            new { message = "On travaille mon cours", mode = "course", documentIds = new[] { upload.GetProperty("id").GetGuid() } });

        var sessions = await client.GetFromJsonAsync<JsonElement>("/api/sessions");

        var session = Assert.Single(sessions.EnumerateArray());
        Assert.Equal("Cours particulier", session.GetProperty("title").GetString());
        Assert.Equal(new[] { "cours.txt" }, session.GetProperty("documents").EnumerateArray().Select(d => d.GetString()));
        Assert.True(session.GetProperty("minutes").GetInt32() >= 1);
        Assert.Empty((await (await Student(SchoolLevel.Sixieme)).GetFromJsonAsync<JsonElement>("/api/sessions")).EnumerateArray());
    }

    [Fact]
    public async Task ATestInThePlanning_IsOnTheHomePage_AndPaulKnowsIt()
    {
        var client = await Student(SchoolLevel.Sixieme, "Mathématiques");
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(4);

        var added = await client.PostAsJsonAsync("/api/planning/tests", new { date = date.ToString("yyyy-MM-dd"), subject = "Mathématiques", topic = "  les   fractions " });
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        var test = await added.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("les fractions", test.GetProperty("topic").GetString());

        var refused = await client.PostAsJsonAsync("/api/planning/tests", new { date = "2020-01-01", subject = "Mathématiques", topic = "x" });
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/planning/tests", new { date = date.ToString("yyyy-MM-dd"), subject = "Latin", topic = "x" })).StatusCode);

        var home = await client.GetFromJsonAsync<JsonElement>("/api/home?tzOffset=0");
        Assert.Equal("les fractions", home.GetProperty("nextTest").GetProperty("topic").GetString());
        Assert.Equal("Mathématiques", home.GetProperty("nextTest").GetProperty("subject").GetString());

        await client.PostAsJsonAsync("/api/tutor/ask", new { message = "Salut", mode = "course" });
        Assert.Contains("Contrôles notés par l'élève", _ai.LastRequest!.SystemPrompt);
        Assert.Contains("(dans 4 jours) : Mathématiques, « les fractions »", _ai.LastRequest.SystemPrompt);

        var id = test.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await (await Student(SchoolLevel.Sixieme)).DeleteAsync($"/api/planning/tests/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/planning/tests/{id}")).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<JsonElement>("/api/planning/tests")).EnumerateArray());
    }

    [Fact]
    public async Task TheTimetable_IsEditable_ItsBellsAreKept_AndPaulKnowsIt()
    {
        var client = await Student(SchoolLevel.Sixieme, "Mathématiques");
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);

        // A weekly class at school, and a session with Paul tomorrow with its bell on.
        var maths = await client.PostAsJsonAsync("/api/planning/events", new
        {
            kind = "cours", title = "", subject = "Mathématiques", location = " salle  B12 ", weekly = true, dayOfWeek = 1,
            start = "08:00", end = "09:00", reminder = false,
        });
        Assert.Equal(HttpStatusCode.OK, maths.StatusCode);
        var course = await maths.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Mathématiques", course.GetProperty("title").GetString());
        Assert.Equal("salle B12", course.GetProperty("location").GetString());
        Assert.Equal("08:00", course.GetProperty("start").GetString());

        var paul = await client.PostAsJsonAsync("/api/planning/events", new
        {
            kind = "paul", title = "Réviser les fractions", weekly = false, date = tomorrow.ToString("yyyy-MM-dd"),
            start = "17:30", end = "18:15", reminder = true, reminderMinutes = 10,
        });
        var session = await paul.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(session.GetProperty("reminder").GetBoolean());
        Assert.Equal(10, session.GetProperty("reminderMinutes").GetInt32());

        // Refused: the end before the start, an unknown kind, a time that is not one.
        foreach (var bad in new object[]
                 {
                     new { kind = "cours", subject = "Français", weekly = true, dayOfWeek = 2, start = "10:00", end = "09:00" },
                     new { kind = "fete", title = "x", weekly = true, dayOfWeek = 2, start = "10:00", end = "11:00" },
                     new { kind = "autre", title = "Judo", weekly = true, dayOfWeek = 2, start = "midi", end = "13:00" },
                 })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/planning/events", bad)).StatusCode);

        // The bell of the class is switched on.
        var id = course.GetProperty("id").GetGuid();
        var rung = await client.PutAsJsonAsync($"/api/planning/events/{id}", new
        {
            kind = "cours", title = "Mathématiques", subject = "Mathématiques", location = "salle B12", weekly = true, dayOfWeek = 1,
            start = "08:00", end = "09:00", reminder = true, reminderMinutes = 30,
        });
        Assert.True((await rung.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("reminder").GetBoolean());
        var all = (await client.GetFromJsonAsync<JsonElement>("/api/planning/events")).EnumerateArray().ToList();
        Assert.Equal(2, all.Count);
        Assert.All(all, e => Assert.True(e.GetProperty("reminder").GetBoolean()));

        // Paul gets the timetable.
        await client.PostAsJsonAsync("/api/tutor/ask", new { message = "Salut", mode = "course" });
        Assert.Contains("- lundi : Mathématiques 8 h–9 h", _ai.LastRequest!.SystemPrompt);
        Assert.Contains("à 17 h 30 : Réviser les fractions", _ai.LastRequest.SystemPrompt);

        // Somebody else's events can't be seen, changed or deleted.
        var other = await Student(SchoolLevel.Sixieme);
        Assert.Empty((await other.GetFromJsonAsync<JsonElement>("/api/planning/events")).EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"/api/planning/events/{id}", new
        {
            kind = "autre", title = "x", weekly = true, dayOfWeek = 1, start = "08:00", end = "09:00",
        })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/planning/events/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/planning/events/{id}")).StatusCode);
        Assert.Single((await client.GetFromJsonAsync<JsonElement>("/api/planning/events")).EnumerateArray());
    }

    [Fact]
    public async Task AClassNamedContrôle_IsATest_ForTheHomePageAndPaul()
    {
        var client = await Student(SchoolLevel.Sixieme, "Mathématiques");
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3);
        await client.PostAsJsonAsync("/api/planning/events", new
        {
            kind = "cours", title = "Contrôle de maths", subject = "Mathématiques", weekly = false, date = date.ToString("yyyy-MM-dd"),
            start = "10:00", end = "11:00",
        });
        // A class that is not a test does not count.
        await client.PostAsJsonAsync("/api/planning/events", new
        {
            kind = "cours", title = "Contrôler une expérience", subject = "SVT", weekly = false, date = date.AddDays(-1).ToString("yyyy-MM-dd"),
            start = "10:00", end = "11:00",
        });

        var home = await client.GetFromJsonAsync<JsonElement>("/api/home?tzOffset=0");
        Assert.Equal("Contrôle de maths", home.GetProperty("nextTest").GetProperty("topic").GetString());
        Assert.Equal("Mathématiques", home.GetProperty("nextTest").GetProperty("subject").GetString());

        await client.PostAsJsonAsync("/api/tutor/ask", new { message = "Salut", mode = "course" });
        Assert.Contains("**Contrôles dans son emploi du temps :**", _ai.LastRequest!.SystemPrompt);
        Assert.Contains("(dans 3 jours) à 10 h : Contrôle de maths", _ai.LastRequest.SystemPrompt);
    }

    [Fact]
    public async Task ATimetable_IsImported_WithoutDuplicates_AndCanReplaceTheClasses()
    {
        var client = await Student(SchoolLevel.Sixieme);
        await client.PostAsJsonAsync("/api/planning/events", new
        {
            kind = "cours", title = "Ancien cours", weekly = true, dayOfWeek = 5, start = "14:00", end = "15:00",
        });
        await client.PostAsJsonAsync("/api/planning/events", new
        {
            kind = "autre", title = "Judo", weekly = true, dayOfWeek = 3, start = "14:00", end = "15:00",
        });

        object Class(string title, int day, string start, string end) =>
            new { kind = "cours", title, subject = (string?)null, weekly = true, dayOfWeek = day, start, end, reminder = false };
        var events = new[]
        {
            Class("Mathématiques", 1, "08:00", "09:00"),
            Class("Français", 1, "09:00", "10:00"),
            Class("Mathématiques", 1, "08:00", "09:00"),   // twice in the file
            Class("Sport", 2, "10:00", "09:00"),           // ends before it starts
        };

        var first = await (await client.PostAsJsonAsync("/api/planning/events/import", new { events, replaceSchool = false }))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, first.GetProperty("imported").GetInt32());
        Assert.Equal(1, first.GetProperty("duplicates").GetInt32());
        Assert.Equal(1, first.GetProperty("refused").GetInt32());
        Assert.Equal(4, (await client.GetFromJsonAsync<JsonElement>("/api/planning/events")).GetArrayLength());

        // Imported again over his classes: the old ones go, his other activities stay.
        var again = await (await client.PostAsJsonAsync("/api/planning/events/import", new { events, replaceSchool = true }))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, again.GetProperty("imported").GetInt32());
        var titles = (await client.GetFromJsonAsync<JsonElement>("/api/planning/events")).EnumerateArray()
            .Select(e => e.GetProperty("title").GetString()).OrderBy(t => t).ToList();
        Assert.Equal(new[] { "Français", "Judo", "Mathématiques" }, titles);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/planning/events/import", new { events = Array.Empty<object>(), replaceSchool = false })).StatusCode);
    }
}
