using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MonProfAI.Application.UseCases.Parents;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;
using MonProfAI.Infrastructure.Services;
using Xunit;

namespace MonProfAI.Tests.Parents;

/// <summary>Parent accounts: the code a student gives, and what a parent sees (and does not see) of a child.</summary>
public class ParentEndpointTests : IDisposable
{
    private const string JwtSecret = "your-super-secret-key-change-this-in-production-at-least-32-characters-long!";
    private const string Secret = "je me sens nul en ce moment";
    private const string LastQuestion = "Tu veux me raconter pourquoi ?";

    private readonly WebApplicationFactory<Program> _factory;
    private readonly Guid _notion;

    public ParentEndpointTests()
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
        _notion = Save(db =>
        {
            var chapter = new Chapter
            {
                Subject = new Subject { Code = "maths", Name = "Mathématiques" }, SchoolLevel = SchoolLevel.Sixieme, Order = 1, Title = "Fractions",
            };
            var notion = new Notion { Title = "Comparer des fractions", Order = 1 };
            chapter.Notions.Add(notion);
            db.Add(chapter);
            return notion;
        }).Id;
    }

    public void Dispose() => _factory.Dispose();

    private T Save<T>(Func<MonProfAIDbContext, T> add)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MonProfAIDbContext>();
        var result = add(db);
        db.SaveChanges();
        return result;
    }

    private async Task<(HttpClient Client, Guid Id)> Account(UserRole role, string name = "Camille Martin")
    {
        var id = Save(db =>
        {
            var user = new User { Email = $"{Guid.NewGuid()}@example.test", FullName = name, PasswordHash = "x", Role = role, CreatedAt = DateTime.UtcNow };
            db.Add(user);
            if (role == UserRole.Student)
                db.Add(new LearnerProfile
                {
                    User = user, SchoolLevel = SchoolLevel.Sixieme, StrugglingSubjects = ["Mathématiques"], OnboardingCompleted = true,
                    CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
                });
            return user;
        }).Id;
        var client = _factory.CreateClient();
        var (token, _) = await new AuthService(JwtSecret).GenerateTokensAsync(id);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (client, id);
    }

    private static async Task<string> Invite(HttpClient student) =>
        (await (await student.PostAsync("/api/my-parents/invite", null)).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>())
        .GetProperty("code").GetString()!;

    private static Task<HttpResponseMessage> Add(HttpClient parent, string code) => parent.PostAsJsonAsync("/api/parent/children", new { code });

    private static Task<JsonElement> Get(HttpClient client, string url) => client.GetFromJsonAsync<JsonElement>(url);

    // ---------- Registration ----------

    [Fact]
    public async Task AParentRegisters_WithoutALearnerProfile_AndHisRoleComesBackAtLogin()
    {
        var client = _factory.CreateClient();
        var body = new { email = "parent@example.test", fullName = "Claire Martin", password = "Passw0rdOk", role = "Parent" };
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/auth/register", body)).StatusCode);

        Assert.Equal(0, Save(db => db.LearnerProfiles.Count()));
        var login = await (await client.PostAsJsonAsync("/api/auth/login", new { body.email, body.password })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Parent", login.GetProperty("user").GetProperty("role").GetString());
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Teacher")]
    [InlineData("3")]
    public async Task NobodyRegisters_WithAnotherRole(string role)
    {
        var response = await _factory.CreateClient().PostAsJsonAsync("/api/auth/register",
            new { email = "x@example.test", fullName = "Xavier", password = "Passw0rdOk", role });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, Save(db => db.Users.Count()));
    }

    // ---------- The code ----------

    [Fact]
    public async Task TheStudentsCode_LinksTheParent_OnceOnly()
    {
        var (student, studentId) = await Account(UserRole.Student, "Léa Martin");
        var (parent, _) = await Account(UserRole.Parent, "Claire Martin");
        var (other, _) = await Account(UserRole.Parent);

        var code = await Invite(student);
        Assert.Matches("^[A-Z2-9]{3}-[A-Z2-9]{3}$", code);
        // Typed by hand: lower case, a space instead of the dash.
        Assert.Equal(HttpStatusCode.OK, (await Add(parent, code.ToLowerInvariant().Replace('-', ' '))).StatusCode);

        var child = Assert.Single((await Get(parent, "/api/parent/children")).EnumerateArray());
        Assert.Equal(studentId, child.GetProperty("id").GetGuid());
        Assert.Equal("6ème", child.GetProperty("level").GetString());

        // The student knows he is followed, and his code is used up.
        var mine = await Get(student, "/api/my-parents");
        Assert.Equal("Claire Martin", mine.GetProperty("parents")[0].GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, mine.GetProperty("invite").ValueKind);
        Assert.Equal(HttpStatusCode.BadRequest, (await Add(other, code)).StatusCode);
    }

    [Fact]
    public async Task AnExpiredOrReplacedCode_DoesNotWork()
    {
        var (student, _) = await Account(UserRole.Student);
        var (parent, _) = await Account(UserRole.Parent);

        var first = await Invite(student);
        var second = await Invite(student);
        Assert.Equal(HttpStatusCode.BadRequest, (await Add(parent, first)).StatusCode);

        Save(db => db.ParentInvites.Single().ExpiresAt = DateTime.UtcNow.AddMinutes(-1));
        Assert.Equal(HttpStatusCode.BadRequest, (await Add(parent, second)).StatusCode);
        Assert.Equal(JsonValueKind.Null, (await Get(student, "/api/my-parents")).GetProperty("invite").ValueKind);
        Assert.Empty((await Get(parent, "/api/parent/children")).EnumerateArray());
    }

    [Fact]
    public async Task OnlyAStudentInvites_AndOnlyAParentUsesACode()
    {
        var (student, _) = await Account(UserRole.Student);
        var (friend, _) = await Account(UserRole.Student);
        var (parent, _) = await Account(UserRole.Parent);

        Assert.Equal(HttpStatusCode.Conflict, (await parent.PostAsync("/api/my-parents/invite", null)).StatusCode);
        var code = await Invite(student);
        Assert.Equal(HttpStatusCode.BadRequest, (await Add(friend, code)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Add(parent, code)).StatusCode);   // the friend did not use it up
    }

    [Fact]
    public async Task TooManyCodes_AreRefused()
    {
        var (parent, _) = await Account(UserRole.Parent);
        for (var i = 0; i < 10; i++)
            Assert.Equal(HttpStatusCode.BadRequest, (await Add(parent, "AAA-AAA")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Add(parent, "AAA-AAA")).StatusCode);
    }

    [Theory]
    [InlineData("k7q-29f", "K7Q29F")]
    [InlineData(" K7Q 29F ", "K7Q29F")]
    [InlineData("K7Q-29", null)]
    [InlineData("O7Q-29F", null)]
    [InlineData(null, null)]
    public void ATypedCode_IsTidied(string? typed, string? expected) => Assert.Equal(expected, InviteCodes.Normalize(typed));

    // ---------- What a parent sees ----------

    [Theory]
    [InlineData("")]
    [InlineData("/programme")]
    [InlineData("/sessions")]
    public async Task WithoutALink_OrOnceItIsRemoved_NothingIsShown(string page)
    {
        var (student, studentId) = await Account(UserRole.Student);
        var (parent, parentId) = await Account(UserRole.Parent);
        var url = $"/api/parent/children/{studentId}{page}";

        Assert.Equal(HttpStatusCode.NotFound, (await parent.GetAsync(url)).StatusCode);
        await Add(parent, await Invite(student));
        Assert.Equal(HttpStatusCode.OK, (await parent.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await student.DeleteAsync($"/api/my-parents/{parentId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await parent.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task TheParentSeesTheWork_ButNeverTheConversation()
    {
        var (student, studentId) = await Account(UserRole.Student, "Léa Martin");
        var (parent, _) = await Account(UserRole.Parent);
        await Add(parent, await Invite(student));
        var now = DateTime.UtcNow;
        Save(db =>
        {
            foreach (var (summary, ago) in new[] { ((string?)null, 10), ("Les fractions sont comprises.", 20) })
            {
                var course = new Conversation
                {
                    UserId = studentId, NotionId = _notion, Mode = ConversationMode.Course, Summary = summary,
                    CreatedAt = now.AddMinutes(-ago), UpdatedAt = now.AddMinutes(-ago + 5),
                };
                course.Messages.Add(new ConversationMessage { Role = MessageRole.User, Content = Secret, CreatedAt = now.AddMinutes(-ago) });
                course.Messages.Add(new ConversationMessage
                {
                    Role = MessageRole.Assistant, Content = $"Je comprends. {LastQuestion}", CreatedAt = now.AddMinutes(-ago + 5),
                    Board = """[{"type":"formule","latex":"x^2"}]""",
                });
                db.Add(course);
            }
            db.Add(new NotionMastery { UserId = studentId, NotionId = _notion, MasteryScore = 0.5, AttemptCount = 1, CreatedAt = now, LastActivity = now });
            return db.Add(new SchoolTest
            {
                UserId = studentId, Date = DateOnly.FromDateTime(now).AddDays(3), Subject = "Mathématiques", Topic = "Les fractions", CreatedAt = now,
            });
        });

        var url = $"/api/parent/children/{studentId}";
        // The header of a subject's space changes nothing for a parent.
        parent.DefaultRequestHeaders.Add("X-Subject", "Anglais");
        var overview = await Get(parent, url);
        Assert.Equal("Léa Martin", overview.GetProperty("name").GetString());
        Assert.Equal(4, overview.GetProperty("weeks").GetArrayLength());
        Assert.True(overview.GetProperty("weeks").EnumerateArray().Sum(w => w.GetProperty("totalMinutes").GetInt32()) > 0);
        Assert.Equal("Les fractions", overview.GetProperty("tests")[0].GetProperty("topic").GetString());

        var programme = await Get(parent, url + "/programme");
        Assert.Equal(0.5, programme.GetProperty("subjects")[0].GetProperty("chapters")[0].GetProperty("mastery").GetDouble());

        var sessions = await Get(parent, url + "/sessions");
        Assert.Equal(2, sessions.GetArrayLength());
        Assert.Contains(sessions.EnumerateArray(), s => s.GetProperty("summary").GetString() == "Les fractions sont comprises.");

        foreach (var page in new[] { overview, programme, sessions }.Select(p => p.GetRawText()))
        {
            Assert.DoesNotContain(Secret, page);
            Assert.DoesNotContain("raconter", page);
            Assert.DoesNotContain("x^2", page);
        }
        // Nor through the student's own pages: they answer for the account that asks.
        Assert.Empty((await Get(parent, "/api/conversations")).EnumerateArray());
    }

    [Theory]
    [InlineData(0.3, 1)]
    [InlineData(0.6, 0)]
    public async Task AFragileNotionOfHisClass_IsWhatBlocks(double mastery, int blocks)
    {
        var (student, studentId) = await Account(UserRole.Student);
        var (parent, _) = await Account(UserRole.Parent);
        await Add(parent, await Invite(student));
        Save(db => db.Add(new NotionMastery
        {
            UserId = studentId, NotionId = _notion, MasteryScore = mastery, AttemptCount = 1, CreatedAt = DateTime.UtcNow, LastActivity = DateTime.UtcNow,
        }));
        Assert.Equal(blocks, (await Get(parent, $"/api/parent/children/{studentId}")).GetProperty("blocks").GetArrayLength());
    }

    [Fact]
    public async Task ThePlan_ShowsTheSessionsOfTheWeek()
    {
        var (student, studentId) = await Account(UserRole.Student);
        var (parent, _) = await Account(UserRole.Parent);
        await Add(parent, await Invite(student));
        Save(db =>
        {
            var plan = new StudyPlan { UserId = studentId, SessionsPerWeek = 2, SessionMinutes = 30, SubjectCodes = ["maths"], CreatedAt = DateTime.UtcNow };
            plan.Items.Add(new StudyPlanItem { Week = 1, Order = 1, NotionId = _notion, Minutes = 30, Reason = "à revoir" });
            plan.Items.Add(new StudyPlanItem { Week = 2, Order = 2, NotionId = _notion, Minutes = 30, Reason = "à revoir" });
            return db.Add(plan);
        });

        var plans = (await Get(parent, $"/api/parent/children/{studentId}")).GetProperty("plans");
        var shown = Assert.Single(plans.EnumerateArray());
        Assert.Equal("Mathématiques", shown.GetProperty("subjects")[0].GetString());
        Assert.Equal("Comparer des fractions", Assert.Single(shown.GetProperty("thisWeek").EnumerateArray()).GetProperty("title").GetString());
        Assert.Equal(0, shown.GetProperty("done").GetInt32());
    }
}
