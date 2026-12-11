using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.StudyPlans;
using MonProfAI.Domain.Entities;
using Xunit;

namespace MonProfAI.Tests.StudyPlans;

/// <summary>The plan follows the class: only the chapters ticked as seen, in any order.</summary>
public class ClassProgressPlanTests
{
    private static readonly Guid Maths = Guid.NewGuid();

    private static Chapter Ch(int order) =>
        new() { Id = Guid.NewGuid(), Title = $"Ch{order}", Order = order, SubjectId = Maths, SchoolLevel = SchoolLevel.Terminale };

    private static List<Notion> Notions(Chapter chapter, int count) =>
        Enumerable.Range(1, count).Select(i => new Notion
        {
            Id = Guid.NewGuid(), Title = $"{chapter.Title}.N{i}", Order = i, Chapter = chapter, ChapterId = chapter.Id,
        }).ToList();

    [Fact]
    public void ClassProgress_TakesTheTickedChapters_InAnyOrder()
    {
        var (c1, c2, c3) = (Ch(1), Ch(2), Ch(3));
        var other = new Chapter { Id = Guid.NewGuid(), Order = 1, SubjectId = Guid.NewGuid(), SchoolLevel = SchoolLevel.Terminale };

        // His teacher did chapters 1 and 3, not 2.
        var progress = ClassProgress.Of(new[] { c1, c2, c3, other }, new[] { c1.Id, c3.Id });

        Assert.Equal(ChapterStatus.Seen, progress[c1.Id]);
        Assert.Equal(ChapterStatus.NotYet, progress[c2.Id]);
        Assert.Equal(ChapterStatus.Seen, progress[c3.Id]);
        Assert.Equal(ChapterStatus.Unknown, progress[other.Id]);   // nothing ticked in that subject
    }

    [Fact]
    public void ThePlan_OnlyWorksOnTheChaptersSeenInClass()
    {
        var (c1, c2, c3) = (Ch(1), Ch(2), Ch(3));
        var first = Notions(c1, 2);
        var notSeen = Notions(c2, 2);
        var third = Notions(c3, 2);
        var all = first.Concat(notSeen).Concat(third).ToList();
        // A « je ne sais pas » on a chapter not seen must not make it fragile work.
        var mastery = new Dictionary<Guid, double> { [notSeen[0].Id] = 0.1, [third[0].Id] = 0.1, [first[0].Id] = 0.5 };
        var progress = ClassProgress.Of(all.Select(n => n.Chapter), new[] { c1.Id, c3.Id });

        var plan = StudyPlanBuilder.Build(all, all, mastery, sessionsPerWeek: 2, maxWeeks: 6, progress: progress);

        Assert.Equal(new[] { "Ch3.N1", "Ch3.N1", "Ch1.N1", "Ch1.N2", "Ch3.N2" }, plan.Select(p => p.Notion.Title));
        Assert.DoesNotContain(plan, p => p.Notion.Chapter == c2);
        Assert.Contains("Vue en classe", plan.Single(p => p.Notion.Title == "Ch1.N2").Reason);
    }

    [Fact]
    public void WithoutChaptersTicked_ThePlanIsAsBefore()
    {
        var c1 = Ch(1);
        var notions = Notions(c1, 3);
        var mastery = new Dictionary<Guid, double> { [notions[1].Id] = 0.2 };

        var plan = StudyPlanBuilder.Build(notions, notions, mastery, sessionsPerWeek: 1, maxWeeks: 4);

        Assert.Equal(new[] { "Ch1.N2", "Ch1.N2", "Ch1.N1", "Ch1.N3" }, plan.Select(p => p.Notion.Title));
    }

    [Fact]
    public void ASessionMovedUp_ComesFirst_TheOthersKeepTheirOrder()
    {
        var c1 = Ch(1);
        var notions = Notions(c1, 4);
        // N1 fragile (two sessions) would come first; he moved N4 up to the top.
        var mastery = new Dictionary<Guid, double> { [notions[0].Id] = 0.1 };

        var plan = StudyPlanBuilder.Build(notions, notions, mastery, sessionsPerWeek: 2, maxWeeks: 6, notionOrder: new[] { notions[3].Id });

        Assert.Equal(new[] { "Ch1.N4", "Ch1.N1", "Ch1.N1", "Ch1.N2", "Ch1.N3" }, plan.Select(p => p.Notion.Title));
        Assert.Equal(1, plan[0].Week);
    }

    [Fact]
    public void APlan_IsMadeAgain_InANewWeek()
    {
        var friday = new DateTime(2026, 12, 11, 20, 0, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2026, 12, 7), PlanWeek.MondayOf(friday));
        Assert.False(PlanWeek.IsStale(friday, friday.AddDays(2)));     // Sunday
        Assert.True(PlanWeek.IsStale(friday, friday.AddDays(3)));      // Monday
        Assert.Equal(new DateTime(2026, 12, 14), PlanWeek.MondayOf(new DateTime(2026, 12, 14, 0, 30, 0)));
    }

    [Fact]
    public void ASession_IsFollowed_ByACourseWithEnoughMessages_ThisWeek()
    {
        var notion = Guid.NewGuid();
        var monday = new DateTime(2026, 12, 7);
        ConversationSummary Course(int messages, DateTime at, ConversationMode mode = ConversationMode.Course) =>
            new(Guid.NewGuid(), notion, "N", "C", "", messages, at, at, mode);

        var followed = PlanWeek.FollowedCourses(new[]
        {
            Course(8, monday.AddDays(1)),
            Course(12, monday.AddDays(2)),
            Course(2, monday.AddDays(2)),                         // opened, not followed
            Course(10, monday.AddDays(-1)),                       // last week
            Course(10, monday.AddDays(3), ConversationMode.Chat), // a free question
        }, monday);

        Assert.Equal(2, followed[notion]);
    }
}
