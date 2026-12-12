using Microsoft.EntityFrameworkCore;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Infrastructure.Data;

public class MonProfAIDbContext : DbContext
{
    public MonProfAIDbContext(DbContextOptions<MonProfAIDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Lesson> Lessons => Set<Lesson>();
    public DbSet<UserCourse> UserCourses => Set<UserCourse>();
    public DbSet<LearnerProfile> LearnerProfiles => Set<LearnerProfile>();
    public DbSet<NotionMastery> NotionMasteries => Set<NotionMastery>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<Chapter> Chapters => Set<Chapter>();
    public DbSet<Notion> Notions => Set<Notion>();
    public DbSet<NotionPrerequisite> NotionPrerequisites => Set<NotionPrerequisite>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<ConversationMessage> Messages => Set<ConversationMessage>();
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<ExerciseHint> ExerciseHints => Set<ExerciseHint>();
    public DbSet<ExerciseAttempt> ExerciseAttempts => Set<ExerciseAttempt>();
    public DbSet<ExerciseResult> ExerciseResults => Set<ExerciseResult>();
    public DbSet<Flashcard> Flashcards => Set<Flashcard>();
    public DbSet<Diagnostic> Diagnostics => Set<Diagnostic>();
    public DbSet<DiagnosticQuestion> DiagnosticQuestions => Set<DiagnosticQuestion>();
    public DbSet<LevelCheck> LevelChecks => Set<LevelCheck>();
    public DbSet<LevelCheckQuestion> LevelCheckQuestions => Set<LevelCheckQuestion>();
    public DbSet<StudyPlan> StudyPlans => Set<StudyPlan>();
    public DbSet<StudyPlanItem> StudyPlanItems => Set<StudyPlanItem>();
    public DbSet<CoursePlan> CoursePlans => Set<CoursePlan>();
    public DbSet<CoursePlanStep> CoursePlanSteps => Set<CoursePlanStep>();
    public DbSet<CourseDocument> CourseDocuments => Set<CourseDocument>();
    public DbSet<ChapterSheet> ChapterSheets => Set<ChapterSheet>();
    public DbSet<SchoolTest> SchoolTests => Set<SchoolTest>();
    public DbSet<ScheduleEvent> ScheduleEvents => Set<ScheduleEvent>();
    public DbSet<StudentChapter> StudentChapters => Set<StudentChapter>();
    public DbSet<ParentLink> ParentLinks => Set<ParentLink>();
    public DbSet<ParentInvite> ParentInvites => Set<ParentInvite>();
    public DbSet<AiUsage> AiUsages => Set<AiUsage>();
    public DbSet<AdminAuditEntry> AdminAuditEntries => Set<AdminAuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // User configuration
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Email).IsRequired().HasMaxLength(256);
            entity.Property(e => e.FullName).IsRequired().HasMaxLength(256);
            entity.Property(e => e.PasswordHash).IsRequired();
            entity.HasIndex(e => e.Email).IsUnique();
        });

        modelBuilder.Entity<ParentLink>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Parent).WithMany().HasForeignKey(e => e.ParentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Child).WithMany().HasForeignKey(e => e.ChildId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.ParentId, e.ChildId }).IsUnique();
            entity.HasIndex(e => e.ChildId);
        });

        modelBuilder.Entity<ParentInvite>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Child).WithMany().HasForeignKey(e => e.ChildId).OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.Code).IsRequired().HasMaxLength(12);
            entity.HasIndex(e => e.Code).IsUnique();
            // One code at a time per student.
            entity.HasIndex(e => e.ChildId).IsUnique();
        });

        modelBuilder.Entity<AiUsage>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Provider).IsRequired().HasMaxLength(32);
            entity.Property(e => e.Model).IsRequired().HasMaxLength(128);
            entity.Property(e => e.CostUsd).HasPrecision(18, 8);
            // No foreign key: the cost of a deleted account still counts.
            entity.HasIndex(e => e.CreatedAt);
        });

        modelBuilder.Entity<AdminAuditEntry>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.AdminEmail).IsRequired().HasMaxLength(256);
            entity.Property(e => e.Action).IsRequired().HasMaxLength(32);
            entity.Property(e => e.TargetEmail).HasMaxLength(256);
            entity.Property(e => e.Details).HasMaxLength(1000);
            // No foreign keys: the journal outlives the accounts it is about.
            entity.HasIndex(e => e.CreatedAt);
            entity.HasIndex(e => e.TargetUserId);
        });

        // Course configuration
        modelBuilder.Entity<Course>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(512);
            entity.Property(e => e.Description).IsRequired();
            entity.HasOne(e => e.Teacher)
                .WithMany()
                .HasForeignKey(e => e.TeacherId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Lesson configuration
        modelBuilder.Entity<Lesson>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(512);
            entity.Property(e => e.Content).IsRequired();
            entity.HasOne(e => e.Course)
                .WithMany(c => c.Lessons)
                .HasForeignKey(e => e.CourseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // UserCourse configuration
        modelBuilder.Entity<UserCourse>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.UserId, e.CourseId }).IsUnique();
            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Course)
                .WithMany(c => c.Enrollments)
                .HasForeignKey(e => e.CourseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // LearnerProfile configuration
        modelBuilder.Entity<LearnerProfile>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.User)
                .WithOne()
                .HasForeignKey<LearnerProfile>(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.SchoolLevel).IsRequired();
            entity.Property(e => e.StrugglingSubjects).IsRequired();
            entity.Property(e => e.SeenChapterIds).IsRequired();
            entity.Property(e => e.LearningObjectives).HasMaxLength(1000);
            entity.Property(e => e.OnboardingCompleted).IsRequired();
        });

        // NotionMastery configuration
        modelBuilder.Entity<NotionMastery>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Notion)
                .WithMany()
                .HasForeignKey(e => e.NotionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(e => e.MasteryScore).IsRequired();
            entity.Property(e => e.AttemptCount).IsRequired();
            entity.HasIndex(e => new { e.UserId, e.NotionId }).IsUnique();
        });

        // Notion referential: Subject -> Chapter -> Notion, plus prerequisite graph.
        // Deletes are restricted so that removing referential data never silently wipes
        // chapters, notions or learners' mastery history.
        modelBuilder.Entity<Subject>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Code).IsRequired().HasMaxLength(64);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(128);
            entity.HasIndex(e => e.Code).IsUnique();
        });

        modelBuilder.Entity<Chapter>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Subject)
                .WithMany(s => s.Chapters)
                .HasForeignKey(e => e.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(e => e.SchoolLevel).IsRequired();
            entity.Property(e => e.Title).IsRequired().HasMaxLength(256);
            entity.Property(e => e.Order).IsRequired();
            entity.HasIndex(e => new { e.SubjectId, e.SchoolLevel, e.Order }).IsUnique();
            entity.ToTable(t => t.HasCheckConstraint("CK_Chapters_Order_Positive", "\"Order\" > 0"));
        });

        modelBuilder.Entity<Notion>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Chapter)
                .WithMany(c => c.Notions)
                .HasForeignKey(e => e.ChapterId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(256);
            entity.Property(e => e.ShortDescription).HasMaxLength(500);
            entity.Property(e => e.Order).IsRequired();
            entity.Property(e => e.Key).HasMaxLength(128);
            entity.HasIndex(e => e.Key).IsUnique();
            entity.HasIndex(e => new { e.ChapterId, e.Order }).IsUnique();
            entity.ToTable(t => t.HasCheckConstraint("CK_Notions_Order_Positive", "\"Order\" > 0"));
        });

        modelBuilder.Entity<NotionPrerequisite>(entity =>
        {
            entity.HasKey(e => new { e.NotionId, e.PrerequisiteNotionId });
            // Deleting a notion removes its own prerequisite edges...
            entity.HasOne(e => e.Notion)
                .WithMany(n => n.Prerequisites)
                .HasForeignKey(e => e.NotionId)
                .OnDelete(DeleteBehavior.Cascade);
            // ...but a notion still required by others cannot be deleted.
            entity.HasOne(e => e.PrerequisiteNotion)
                .WithMany(n => n.RequiredBy)
                .HasForeignKey(e => e.PrerequisiteNotionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(e => e.PrerequisiteNotionId);
            entity.ToTable(t => t.HasCheckConstraint(
                "CK_NotionPrerequisites_NotSelf", "\"NotionId\" <> \"PrerequisiteNotionId\""));
        });

        // Tutor conversations. Deleting a user deletes their conversations and messages;
        // a notion used by a conversation cannot be deleted (same rule as for mastery history).
        modelBuilder.Entity<Conversation>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Subject).HasMaxLength(100);
            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Notion)
                .WithMany()
                .HasForeignKey(e => e.NotionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(e => e.Title).HasMaxLength(120);
            // The history page lists a student's conversations, most recent first.
            entity.HasIndex(e => new { e.UserId, e.UpdatedAt });
            entity.Property(e => e.Summary).HasMaxLength(2000);
        });

        // Revision cards. Deleting a user deletes his cards; a notion with cards cannot be deleted.
        modelBuilder.Entity<Flashcard>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Notion).WithMany().HasForeignKey(e => e.NotionId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(e => e.Front).IsRequired().HasMaxLength(1000);
            entity.Property(e => e.Back).IsRequired().HasMaxLength(2000);
            entity.HasIndex(e => new { e.UserId, e.NotionId, e.Order });
        });

        // Diagnostic and study plan: same deletion rules.
        modelBuilder.Entity<Diagnostic>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.UserId, e.CreatedAt });
        });

        modelBuilder.Entity<DiagnosticQuestion>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Diagnostic).WithMany(d => d.Questions).HasForeignKey(e => e.DiagnosticId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Notion).WithMany().HasForeignKey(e => e.NotionId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(e => e.Question).IsRequired().HasMaxLength(1000);
            entity.Property(e => e.ChoicesJson).IsRequired().HasMaxLength(2000);
            entity.Property(e => e.Explanation).IsRequired().HasMaxLength(1000);
        });

        // Diagnostic of a subject or a chapter.
        modelBuilder.Entity<LevelCheck>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.SubjectCode).IsRequired().HasMaxLength(50);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(200);
            entity.HasIndex(e => new { e.UserId, e.CreatedAt });
        });

        modelBuilder.Entity<LevelCheckQuestion>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.LevelCheck).WithMany(d => d.Questions).HasForeignKey(e => e.LevelCheckId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Notion).WithMany().HasForeignKey(e => e.NotionId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(e => e.Kind).IsRequired().HasMaxLength(10);
            entity.Property(e => e.Question).IsRequired().HasMaxLength(1000);
            entity.Property(e => e.ChoicesJson).HasMaxLength(2000);
            entity.Property(e => e.ChoiceErrorsJson).HasMaxLength(200);
            entity.Property(e => e.ExpectedAnswer).HasMaxLength(500);
            entity.Property(e => e.Explanation).IsRequired().HasMaxLength(1000);
            entity.Property(e => e.Answer).HasMaxLength(1000);
            entity.Property(e => e.ErrorType).HasMaxLength(20);
            entity.Property(e => e.Feedback).HasMaxLength(1000);
        });

        modelBuilder.Entity<StudyPlan>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Diagnostic).WithMany().HasForeignKey(e => e.DiagnosticId).OnDelete(DeleteBehavior.SetNull);
            entity.Property(e => e.Goal).HasMaxLength(200);
            entity.Property(e => e.SubjectCodes).IsRequired();
            entity.Property(e => e.NotionOrder).IsRequired();
            entity.HasIndex(e => new { e.UserId, e.CreatedAt });
        });

        modelBuilder.Entity<StudyPlanItem>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.StudyPlan).WithMany(p => p.Items).HasForeignKey(e => e.StudyPlanId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Notion).WithMany().HasForeignKey(e => e.NotionId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(e => e.Reason).IsRequired().HasMaxLength(300);
        });

        // The plan of a course: deleted with its conversation; a notion cannot be deleted while a plan uses it.
        modelBuilder.Entity<CoursePlan>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Conversation).WithMany().HasForeignKey(e => e.ConversationId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Notion).WithMany().HasForeignKey(e => e.NotionId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(e => e.Type).HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(200);
            entity.Property(e => e.ExerciseStatement).HasMaxLength(4000);
            entity.HasIndex(e => new { e.UserId, e.DueDate });
            entity.HasIndex(e => new { e.ConversationId, e.Status });
            entity.HasIndex(e => new { e.UserId, e.Status, e.UpdatedAt });
        });

        modelBuilder.Entity<ChapterSheet>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Chapter).WithMany().HasForeignKey(e => e.ChapterId).OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.Content).IsRequired();
            entity.HasIndex(e => e.ChapterId).IsUnique();
        });

        modelBuilder.Entity<SchoolTest>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.Subject).IsRequired().HasMaxLength(40);
            entity.Property(e => e.Topic).IsRequired().HasMaxLength(120);
            entity.HasIndex(e => new { e.UserId, e.Date });
        });

        modelBuilder.Entity<ScheduleEvent>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.Kind).IsRequired().HasMaxLength(10);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(80);
            entity.Property(e => e.Subject).HasMaxLength(40);
            entity.Property(e => e.Location).HasMaxLength(60);
            entity.HasIndex(e => e.UserId);
        });

        modelBuilder.Entity<StudentChapter>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.Subject).IsRequired().HasMaxLength(40);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(120);
            entity.HasIndex(e => e.UserId);
        });

        modelBuilder.Entity<CourseDocument>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Conversation).WithMany().HasForeignKey(e => e.ConversationId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Chapter).WithMany().HasForeignKey(e => e.ChapterId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.StudentChapter).WithMany().HasForeignKey(e => e.StudentChapterId).OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.FileName).IsRequired().HasMaxLength(200);
            entity.Property(e => e.Kind).IsRequired().HasMaxLength(10);
            entity.Property(e => e.Text).IsRequired();
            entity.HasIndex(e => e.ConversationId);
            entity.HasIndex(e => new { e.UserId, e.ChapterId });
            entity.HasIndex(e => e.StudentChapterId);
            entity.HasIndex(e => new { e.UserId, e.CreatedAt });
        });

        modelBuilder.Entity<CoursePlanStep>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Plan).WithMany(p => p.Steps).HasForeignKey(e => e.PlanId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Notion).WithMany().HasForeignKey(e => e.NotionId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(e => e.Key).IsRequired().HasMaxLength(10);
            entity.Property(e => e.Kind).IsRequired().HasMaxLength(30);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(200);
            entity.Property(e => e.Reason).IsRequired().HasMaxLength(300);
            entity.Property(e => e.Result).HasMaxLength(300);
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);
            entity.HasIndex(e => new { e.PlanId, e.Key }).IsUnique();
        });

        modelBuilder.Entity<ConversationMessage>(entity =>
        {
            entity.ToTable("Messages");
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Conversation)
                .WithMany(c => c.Messages)
                .HasForeignKey(e => e.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.Role).IsRequired();
            entity.Property(e => e.Content).IsRequired();
            entity.HasIndex(e => new { e.ConversationId, e.CreatedAt });
        });

        // Exercises entered by students. Same deletion rules as conversations.
        modelBuilder.Entity<Exercise>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Notion)
                .WithMany()
                .HasForeignKey(e => e.NotionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(e => e.Statement).IsRequired().HasMaxLength(ExerciseLimits.MaxStatementLength);
            // A course's exercises outlive the conversation: deleting it only unlinks them.
            entity.HasOne(e => e.Conversation)
                .WithMany()
                .HasForeignKey(e => e.ConversationId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.Property(e => e.Status).IsRequired();
            entity.HasIndex(e => new { e.UserId, e.CreatedAt });
        });

        modelBuilder.Entity<ExerciseHint>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Exercise)
                .WithMany(x => x.Hints)
                .HasForeignKey(e => e.ExerciseId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.Content).IsRequired();
            // One hint per level: unlocking twice (double click, two tabs) cannot create duplicates.
            entity.HasIndex(e => new { e.ExerciseId, e.Level }).IsUnique();
            entity.ToTable(t => t.HasCheckConstraint(
                "CK_ExerciseHints_Level", $"\"Level\" BETWEEN 1 AND {HintLevels.Solution}"));
        });

        modelBuilder.Entity<ExerciseAttempt>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasOne(e => e.Exercise)
                .WithMany(x => x.Attempts)
                .HasForeignKey(e => e.ExerciseId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.Answer).IsRequired().HasMaxLength(HintLevels.MaxAnswerLength);
            entity.Property(e => e.Feedback).IsRequired();
            entity.HasOne(e => e.DifficultyNotion)
                .WithMany()
                .HasForeignKey(e => e.DifficultyNotionId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(e => e.DifficultyNotionId);
            entity.HasIndex(e => new { e.ExerciseId, e.CreatedAt });
        });

        modelBuilder.Entity<ExerciseResult>(entity =>
        {
            entity.HasKey(e => e.Id);
            // One result per exercise: an exercise ends once, so mastery moves once.
            entity.HasOne(e => e.Exercise)
                .WithOne(x => x.Result)
                .HasForeignKey<ExerciseResult>(e => e.ExerciseId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_ExerciseResults_Counts", "\"HintsUsed\" >= 0 AND \"Attempts\" >= 0");
                t.HasCheckConstraint("CK_ExerciseResults_Mastery",
                    "\"MasteryBefore\" BETWEEN 0 AND 1 AND \"MasteryAfter\" BETWEEN 0 AND 1");
            });
        });
    }
}
