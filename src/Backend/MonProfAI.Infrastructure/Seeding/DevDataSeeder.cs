using Microsoft.EntityFrameworkCore;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;

namespace MonProfAI.Infrastructure.Seeding;

/// <summary>Number of rows created by one run. A second run on the same database creates nothing.</summary>
public sealed record SeedResult(
    int SubjectsCreated,
    int ChaptersCreated,
    int NotionsCreated,
    int PrerequisitesCreated,
    int UsersCreated,
    int ProfilesCreated,
    int MasteriesCreated,
    int ParentsCreated = 0)
{
    public int Total => SubjectsCreated + ChaptersCreated + NotionsCreated + PrerequisitesCreated
                        + UsersCreated + ProfilesCreated + MasteriesCreated + ParentsCreated;
}

/// <summary>
/// Fills a database with <see cref="DevSeedData"/>. Idempotent: every row is looked up by its natural key
/// (subject code, chapter level and order, notion order, user email...) and updated instead of duplicated.
/// Rows that are not part of the seed are never touched.
/// </summary>
public sealed class DevDataSeeder
{
    private readonly MonProfAIDbContext _db;
    private readonly IAuthService _authService;

    public DevDataSeeder(MonProfAIDbContext db, IAuthService authService)
    {
        _db = db;
        _authService = authService;
    }

    public async Task<SeedResult> SeedAsync(CancellationToken cancellationToken = default)
    {
        // The in-memory provider used by tests has no transactions.
        await using var transaction = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var (subjects, chapters, notionsByKey, notionsCreated) = await SeedReferentialAsync(cancellationToken);
        var prerequisites = await SeedPrerequisitesAsync(notionsByKey, cancellationToken);
        var (users, profiles, masteries) = await SeedStudentsAsync(notionsByKey, cancellationToken);
        var parents = await SeedParentsAsync(cancellationToken) + await SeedAdminAsync(cancellationToken);

        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);

        return new SeedResult(subjects, chapters, notionsCreated, prerequisites, users, profiles, masteries, parents);
    }

    private async Task<(int Subjects, int Chapters, Dictionary<string, Notion> NotionsByKey, int Notions)>
        SeedReferentialAsync(CancellationToken cancellationToken)
    {
        int subjectsCreated = 0, chaptersCreated = 0, notionsCreated = 0;

        var codes = DevSeedData.Subjects.Select(s => s.Code).ToList();
        var subjects = await _db.Subjects.Where(s => codes.Contains(s.Code)).ToDictionaryAsync(s => s.Code, cancellationToken);
        foreach (var data in DevSeedData.Subjects)
        {
            if (!subjects.TryGetValue(data.Code, out var subject))
            {
                subject = new Subject { Code = data.Code };
                _db.Subjects.Add(subject);
                subjects[data.Code] = subject;
                subjectsCreated++;
            }
            subject.Name = data.Name;
        }

        var subjectIds = subjects.Values.Select(s => s.Id).ToList();
        var existingChapters = await _db.Chapters
            .Where(c => subjectIds.Contains(c.SubjectId))
            .Include(c => c.Notions)
            .ToListAsync(cancellationToken);

        // A notion is found by its key, wherever it was: the programme can move it to another chapter or place, and
        // the masteries, diagnostics and prerequisites attached to it follow. The notions stored before keys existed
        // got theirs from their place, in the AddNotionKey migration.
        var existingNotions = existingChapters.SelectMany(c => c.Notions).ToList();
        var byKey = existingNotions.Where(n => n.Key is not null).ToDictionary(n => n.Key!);
        var placed = new List<(Notion Notion, Chapter Chapter, int Order, DevSeedData.NotionData Data)>();
        var taken = new HashSet<Notion>();

        foreach (var chapterData in DevSeedData.Chapters)
        {
            var subject = subjects[chapterData.Subject];
            var chapter = existingChapters.SingleOrDefault(c =>
                c.SubjectId == subject.Id && c.SchoolLevel == chapterData.Level && c.Order == chapterData.Order);
            if (chapter is null)
            {
                chapter = new Chapter { Subject = subject, SchoolLevel = chapterData.Level, Order = chapterData.Order };
                _db.Chapters.Add(chapter);
                chaptersCreated++;
            }
            chapter.Title = chapterData.Title;

            for (var i = 0; i < chapterData.Notions.Count; i++)
            {
                var data = chapterData.Notions[i];
                var order = i + 1;
                if (!byKey.TryGetValue(data.Key, out var notion))
                {
                    notion = new Notion();
                    notionsCreated++;
                }
                taken.Add(notion);
                placed.Add((notion, chapter, order, data));
            }
        }

        // The unique (chapter, order) index forbids two notions on one place, even for a moment: everything already
        // stored is moved out of the way first, then put at its new place. A notion no longer in the programme (none
        // today) stays out of the way, after the others of its chapter.
        if (existingNotions.Count > 0)
        {
            foreach (var notion in existingNotions)
                notion.Order += 100_000;
            await _db.SaveChangesAsync(cancellationToken);
        }

        var stored = existingNotions.ToHashSet();
        var notionsByKey = new Dictionary<string, Notion>();
        foreach (var (notion, chapter, order, data) in placed)
        {
            notion.Chapter = chapter;
            notion.Order = order;
            notion.Key = data.Key;
            notion.Title = data.Title;
            notion.ShortDescription = data.Description;
            if (!stored.Contains(notion))
                _db.Notions.Add(notion);
            notionsByKey.Add(data.Key, notion);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return (subjectsCreated, chaptersCreated, notionsByKey, notionsCreated);
    }

    private async Task<int> SeedPrerequisitesAsync(
        IReadOnlyDictionary<string, Notion> notionsByKey, CancellationToken cancellationToken)
    {
        var notionIds = notionsByKey.Values.Select(n => n.Id).ToList();
        var existing = (await _db.NotionPrerequisites
                .Where(p => notionIds.Contains(p.NotionId))
                .Select(p => new { p.NotionId, p.PrerequisiteNotionId })
                .ToListAsync(cancellationToken))
            .Select(p => (p.NotionId, p.PrerequisiteNotionId))
            .ToHashSet();

        var created = 0;
        foreach (var edge in DevSeedData.Prerequisites)
        {
            var notionId = notionsByKey[edge.NotionKey].Id;
            var prerequisiteId = notionsByKey[edge.PrerequisiteKey].Id;
            if (!existing.Add((notionId, prerequisiteId)))
                continue;

            _db.NotionPrerequisites.Add(new NotionPrerequisite
            {
                NotionId = notionId,
                PrerequisiteNotionId = prerequisiteId,
            });
            created++;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return created;
    }

    /// <returns>1 when the admin account was created.</returns>
    private async Task<int> SeedAdminAsync(CancellationToken cancellationToken)
    {
        var admin = await _db.Users.SingleOrDefaultAsync(u => u.Email == DevSeedData.AdminEmail, cancellationToken);
        var created = admin is null;
        admin ??= _db.Users.Add(new User
        {
            Email = DevSeedData.AdminEmail, CreatedAt = DateTime.UtcNow, PasswordHash = _authService.HashPassword(DevSeedData.StudentPassword),
        }).Entity;
        admin.FullName = "Admin MonProfIA";
        admin.Role = UserRole.Admin;
        admin.IsActive = true;
        await _db.SaveChangesAsync(cancellationToken);
        return created ? 1 : 0;
    }

    /// <returns>Accounts and links created.</returns>
    private async Task<int> SeedParentsAsync(CancellationToken cancellationToken)
    {
        var created = 0;
        foreach (var (email, fullName, children) in DevSeedData.Parents)
        {
            var parent = await _db.Users.SingleOrDefaultAsync(u => u.Email == email, cancellationToken);
            if (parent is null)
            {
                parent = new User
                {
                    Email = email, CreatedAt = DateTime.UtcNow, PasswordHash = _authService.HashPassword(DevSeedData.StudentPassword),
                };
                _db.Users.Add(parent);
                created++;
            }
            parent.FullName = fullName;
            parent.Role = UserRole.Parent;
            parent.IsActive = true;
            await _db.SaveChangesAsync(cancellationToken);

            foreach (var childEmail in children)
            {
                var child = await _db.Users.SingleAsync(u => u.Email == childEmail, cancellationToken);
                if (await _db.ParentLinks.AnyAsync(l => l.ParentId == parent.Id && l.ChildId == child.Id, cancellationToken))
                    continue;
                _db.ParentLinks.Add(new ParentLink { ParentId = parent.Id, ChildId = child.Id, CreatedAt = DateTime.UtcNow });
                await _db.SaveChangesAsync(cancellationToken);
                created++;
            }
        }
        return created;
    }

    private async Task<(int Users, int Profiles, int Masteries)> SeedStudentsAsync(
        IReadOnlyDictionary<string, Notion> notionsByKey, CancellationToken cancellationToken)
    {
        int usersCreated = 0, profilesCreated = 0, masteriesCreated = 0;
        var now = DateTime.UtcNow;

        foreach (var student in DevSeedData.Students)
        {
            var user = await _db.Users.SingleOrDefaultAsync(u => u.Email == student.Email, cancellationToken);
            if (user is null)
            {
                user = new User { Email = student.Email, CreatedAt = now };
                _db.Users.Add(user);
                usersCreated++;
            }
            user.FullName = student.FullName;
            user.Role = UserRole.Student;
            user.IsActive = true;
            // Re-hashing on every run would rewrite the row for nothing: BCrypt salts differ each time.
            if (user.PasswordHash is null || !_authService.VerifyPassword(DevSeedData.StudentPassword, user.PasswordHash))
            {
                user.PasswordHash = _authService.HashPassword(DevSeedData.StudentPassword);
                if (_db.Entry(user).State != EntityState.Added)
                    user.UpdatedAt = now;
            }

            var profile = await _db.LearnerProfiles.SingleOrDefaultAsync(p => p.UserId == user.Id, cancellationToken);
            if (profile is null)
            {
                profile = new LearnerProfile { User = user, CreatedAt = now };
                _db.LearnerProfiles.Add(profile);
                profilesCreated++;
            }
            profile.SchoolLevel = student.Level;
            profile.StrugglingSubjects = student.StrugglingSubjects.ToList();
            profile.Goal = student.Goal;
            profile.PreferredLearningStyle = student.Style;
            profile.LearningObjectives = student.Objectives;
            profile.OnboardingCompleted = student.OnboardingCompleted;
            profile.UpdatedAt = now;

            var masteries = await _db.NotionMasteries
                .Where(m => m.UserId == user.Id)
                .ToListAsync(cancellationToken);

            foreach (var masteryData in student.Masteries)
            {
                var notionId = notionsByKey[masteryData.NotionKey].Id;
                var mastery = masteries.SingleOrDefault(m => m.NotionId == notionId);
                if (mastery is null)
                {
                    mastery = new NotionMastery
                    {
                        User = user,
                        NotionId = notionId,
                        CreatedAt = now,
                        LastActivity = now.AddDays(-masteryData.DaysAgo),
                    };
                    _db.NotionMasteries.Add(mastery);
                    masteriesCreated++;
                }
                mastery.MasteryScore = masteryData.Score;
                mastery.AttemptCount = masteryData.Attempts;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        return (usersCreated, profilesCreated, masteriesCreated);
    }
}
