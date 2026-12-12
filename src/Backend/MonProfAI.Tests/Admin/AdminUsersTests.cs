using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MonProfAI.Application.UseCases.Admin.Users;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;
using MonProfAI.Infrastructure.Services;
using Xunit;

namespace MonProfAI.Tests.Admin;

/// <summary>The admin's accounts page: list, details, and the actions, which close the sessions they must.</summary>
public class AdminUsersTests : IDisposable
{
    private const string JwtSecret = "your-super-secret-key-change-this-in-production-at-least-32-characters-long!";
    private const string Password = "Ancien-mdp-2026";

    private readonly WebApplicationFactory<Program> _factory;

    public AdminUsersTests()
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

    private T Db<T>(Func<MonProfAIDbContext, T> use)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MonProfAIDbContext>();
        var result = use(db);
        db.SaveChanges();
        return result;
    }

    private Guid Account(UserRole role, string name, string? email = null, SchoolLevel? level = null) => Db(db =>
    {
        var user = new User
        {
            Email = email ?? $"{Guid.NewGuid():N}@example.test", FullName = name, Role = role, CreatedAt = DateTime.UtcNow,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password), IsActive = true,
        };
        db.Add(user);
        if (level is { } l)
            db.Add(new LearnerProfile
            {
                User = user, SchoolLevel = l, OnboardingCompleted = true, StrugglingSubjects = ["Mathématiques"],
                CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
            });
        return user;
    }).Id;

    private async Task<HttpClient> SignedIn(Guid id)
    {
        var client = _factory.CreateClient();
        var (token, _) = await new AuthService(JwtSecret).GenerateTokensAsync(id);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private Task<HttpResponseMessage> Login(string email, string password) =>
        _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password });

    private string EmailOf(Guid id) => Db(db => db.Users.Single(u => u.Id == id).Email);

    [Fact]
    public async Task OnlyAnAdmin_ManagesAccounts()
    {
        var student = await SignedIn(Account(UserRole.Student, "Léa Petit"));

        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync("/api/admin/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.DeleteAsync($"/api/admin/users/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task TheList_FindsByNameOrEmail_AndFiltersByRole()
    {
        var admin = await SignedIn(Account(UserRole.Admin, "Admin"));
        Account(UserRole.Student, "Léa Petit", "lea@example.test", SchoolLevel.Seconde);
        Account(UserRole.Student, "Tom Durand");
        Account(UserRole.Parent, "Claire Petit");

        var petit = await admin.GetFromJsonAsync<AdminUserPageDto>("/api/admin/users?search=PETIT");
        var students = await admin.GetFromJsonAsync<AdminUserPageDto>("/api/admin/users?role=Student");
        var byEmail = await admin.GetFromJsonAsync<AdminUserPageDto>("/api/admin/users?search=lea@");

        Assert.Equal(2, petit!.Total);
        Assert.Equal(["Léa Petit", "Tom Durand"], students!.Users.Select(u => u.FullName).Order());
        var lea = Assert.Single(byEmail!.Users);
        Assert.Equal(("Student", "2nde", true), (lea.Role, lea.Level, lea.IsActive));
    }

    [Fact]
    public async Task TheDetail_ShowsTheParents_ButNotWhatWasSaid()
    {
        var admin = await SignedIn(Account(UserRole.Admin, "Admin"));
        var student = Account(UserRole.Student, "Léa Petit", level: SchoolLevel.Seconde);
        var parent = Account(UserRole.Parent, "Claire Petit");
        Db(db =>
        {
            db.Add(new ParentLink { ParentId = parent, ChildId = student, CreatedAt = DateTime.UtcNow });
            var conversation = new Conversation { UserId = student, Title = "Les fonctions", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
            conversation.Messages.Add(new ConversationMessage { Role = MessageRole.User, Content = "un secret", CreatedAt = DateTime.UtcNow });
            db.Add(conversation);
            return 0;
        });

        var response = await admin.GetAsync($"/api/admin/users/{student}");
        var detail = await response.Content.ReadFromJsonAsync<AdminUserDetailDto>();

        Assert.Equal("Claire Petit", Assert.Single(detail!.Parents).FullName);
        Assert.Equal(("Les fonctions", 1), (Assert.Single(detail.Conversations).Title, detail.MessageCount));
        Assert.Equal(["Mathématiques"], detail.Subjects);
        Assert.DoesNotContain("un secret", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/admin/users/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task ChangingTheEmail_RefusesOneAlreadyUsed_AndIsJournaled()
    {
        var admin = await SignedIn(Account(UserRole.Admin, "Admin"));
        var lea = Account(UserRole.Student, "Léa Petit", "lea@example.test");
        Account(UserRole.Student, "Tom Durand", "tom@example.test");

        var taken = await admin.PatchAsJsonAsync($"/api/admin/users/{lea}", new { email = "TOM@example.test" });
        var invalid = await admin.PatchAsJsonAsync($"/api/admin/users/{lea}", new { email = "pas un email" });
        var done = await admin.PatchAsJsonAsync($"/api/admin/users/{lea}", new { fullName = "Léa Martin", email = "lea.martin@example.test" });

        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, done.StatusCode);
        Assert.Equal("lea.martin@example.test", EmailOf(lea));
        var entry = Assert.Single(await admin.GetFromJsonAsync<List<AdminAuditDto>>("/api/admin/journal") ?? []);
        Assert.Equal(AdminActions.Update, entry.Action);
        Assert.Contains("lea@example.test → lea.martin@example.test", entry.Details);
    }

    [Fact]
    public async Task ANewPassword_ClosesTheOpenSessions_AndTheNewOneWorks()
    {
        var admin = await SignedIn(Account(UserRole.Admin, "Admin"));
        var lea = Account(UserRole.Student, "Léa Petit", level: SchoolLevel.Seconde);
        var leasOldSession = await SignedIn(lea);
        Assert.Equal(HttpStatusCode.OK, (await leasOldSession.GetAsync("/api/auth/me")).StatusCode);
        // Tokens carry their issue time to the second.
        await Task.Delay(1100);

        var response = await admin.PostAsJsonAsync($"/api/admin/users/{lea}/password", new { password = (string?)null });
        var temporary = (await response.Content.ReadFromJsonAsync<Dictionary<string, string>>())!["password"];

        Assert.Equal(12, temporary.Length);
        Assert.Equal(HttpStatusCode.Unauthorized, (await leasOldSession.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(EmailOf(lea), Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(EmailOf(lea), temporary)).StatusCode);
        var tooShort = await admin.PostAsJsonAsync($"/api/admin/users/{lea}/password", new { password = "court" });
        Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);
    }

    [Fact]
    public async Task ADeactivatedAccount_IsSignedOutAtOnce_UntilItIsActivatedAgain()
    {
        var admin = await SignedIn(Account(UserRole.Admin, "Admin"));
        var lea = Account(UserRole.Student, "Léa Petit", level: SchoolLevel.Seconde);
        var session = await SignedIn(lea);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/admin/users/{lea}/deactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(EmailOf(lea), Password)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/admin/users/{lea}/activate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(EmailOf(lea), Password)).StatusCode);
    }

    [Fact]
    public async Task TheAdmin_CanNeitherDeactivateNorDeleteHimself()
    {
        var me = Account(UserRole.Admin, "Admin");
        var admin = await SignedIn(me);

        var deactivate = await admin.PostAsync($"/api/admin/users/{me}/deactivate", null);
        var delete = await admin.DeleteAsync($"/api/admin/users/{me}");

        Assert.Equal(HttpStatusCode.BadRequest, deactivate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, delete.StatusCode);
        Assert.True(Db(db => db.Users.Single(u => u.Id == me).IsActive));
    }

    [Fact]
    public async Task ADeletedAccount_IsGone_ItsSessionStops_AndTheJournalKeepsItsEmail()
    {
        var admin = await SignedIn(Account(UserRole.Admin, "Admin"));
        var lea = Account(UserRole.Student, "Léa Petit", "lea@example.test", SchoolLevel.Seconde);
        var session = await SignedIn(lea);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/admin/users/{lea}")).StatusCode);

        Assert.False(Db(db => db.Users.Any(u => u.Id == lea)));
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.GetAsync("/api/learnerprofile/me")).StatusCode);
        // Control: the same page for an account that never existed is not refused at sign-in, only not found.
        var stranger = await SignedIn(Guid.NewGuid());
        Assert.NotEqual(HttpStatusCode.Unauthorized, (await stranger.GetAsync("/api/learnerprofile/me")).StatusCode);
        var entry = Assert.Single(await admin.GetFromJsonAsync<List<AdminAuditDto>>("/api/admin/journal") ?? []);
        Assert.Equal((AdminActions.Delete, "lea@example.test"), (entry.Action, entry.TargetEmail));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"/api/admin/users/{lea}")).StatusCode);
    }

    [Fact]
    public async Task ACreatedStudent_SignsInWithTheGivenPassword_AndGetsTheQuestionnaire()
    {
        var admin = await SignedIn(Account(UserRole.Admin, "Admin"));

        var response = await admin.PostAsJsonAsync("/api/admin/users",
            new { email = " Nina@Example.test ", fullName = "Nina Roux", role = "Student", password = (string?)null });
        var created = await response.Content.ReadFromJsonAsync<CreatedUserDto>();
        var again = await admin.PostAsJsonAsync("/api/admin/users",
            new { email = "nina@example.test", fullName = "Nina Bis", role = "Student" });
        var asAdmin = await admin.PostAsJsonAsync("/api/admin/users",
            new { email = "boss@example.test", fullName = "Boss", role = "Admin" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login("nina@example.test", created!.Password)).StatusCode);
        Assert.False(Db(db => db.LearnerProfiles.Single(p => p.UserId == created.Id).OnboardingCompleted));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, asAdmin.StatusCode);
    }

    [Fact]
    public void TemporaryPasswords_AreLongAndEasyToReadOut()
    {
        var passwords = Enumerable.Range(0, 50).Select(_ => AdminUserCommandHandler.TemporaryPassword()).ToList();

        Assert.All(passwords, p =>
        {
            Assert.Equal(12, p.Length);
            Assert.Contains(p, char.IsDigit);
            Assert.DoesNotContain(p, c => "0O1lI".Contains(c));
        });
        Assert.Equal(passwords.Count, passwords.Distinct().Count());
    }
}
