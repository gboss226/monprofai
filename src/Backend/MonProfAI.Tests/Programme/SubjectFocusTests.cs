using MonProfAI.Application.UseCases.Programme;
using MonProfAI.Domain.Entities;
using Xunit;

namespace MonProfAI.Tests.Programme;

/// <summary>The space of one subject: chosen after logging in, it narrows everything to that subject.</summary>
public class SubjectFocusTests
{
    private static readonly LearnerProfile Profile = new()
    {
        OnboardingCompleted = true, SchoolLevel = SchoolLevel.Terminale, StrugglingSubjects = ["Mathématiques", "Anglais"],
    };

    [Fact]
    public void WithoutFocus_TheScopeHasAllHisSubjects()
    {
        var scope = StudentScope.From(Profile);
        Assert.Equal(new[] { SchoolSubjects.Maths, SchoolSubjects.Anglais }.ToHashSet(), scope.SubjectCodes);
    }

    [Fact]
    public void InASubjectsSpace_TheScopeHasOnlyThatSubject()
    {
        using (SubjectFocus.Use("Anglais"))
        {
            var scope = StudentScope.From(Profile);
            Assert.Equal(new[] { SchoolSubjects.Anglais }, scope.SubjectCodes);
            Assert.Equal(new[] { "Anglais" }, scope.SubjectNames);
        }
        Assert.Null(SubjectFocus.Current);
    }

    [Fact]
    public void ASubjectNotInHisProfile_IsIgnored()
    {
        using var _ = SubjectFocus.Use("SVT");
        Assert.Null(SubjectFocus.For(Profile));
        Assert.Equal(2, StudentScope.From(Profile).SubjectCodes!.Count);
    }

    [Fact]
    public void ThingsBelongToASubject_ByTheirSubject_ElseTheirNotion()
    {
        using var _ = SubjectFocus.Use("Mathématiques");
        Assert.True(SubjectFocus.Includes(Profile, "Mathématiques", null));
        Assert.False(SubjectFocus.Includes(Profile, "Anglais", SchoolSubjects.Maths));   // started in English
        Assert.True(SubjectFocus.Includes(Profile, null, SchoolSubjects.Maths));
        Assert.False(SubjectFocus.Includes(Profile, null, SchoolSubjects.Anglais));
        Assert.True(SubjectFocus.Includes(Profile, null, null));                          // an old free course
    }
}
