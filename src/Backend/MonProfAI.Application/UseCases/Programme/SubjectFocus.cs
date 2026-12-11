using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Programme;

/// <summary>
/// The subject the student chose after logging in (« Mathématiques »…): the app is his space for that subject. The API
/// sets it for each request from the <c>X-Subject</c> header; <see cref="StudentScope.From"/> then narrows his programme
/// to it, and the lists (sessions, flashcards, study plan) keep only what belongs to it. Null: every subject.
/// </summary>
public static class SubjectFocus
{
    public const string Header = "X-Subject";

    private static readonly AsyncLocal<string?> Value = new();

    /// <summary>The subject's name, as in the student's profile; null when none was chosen.</summary>
    public static string? Current => Value.Value;

    /// <summary>Focuses on <paramref name="subject"/> until the returned scope is disposed.</summary>
    public static IDisposable Use(string? subject)
    {
        var before = Value.Value;
        Value.Value = string.IsNullOrWhiteSpace(subject) ? null : subject.Trim();
        return new Restore(before);
    }

    /// <summary>The focused subject if it is one of the student's (a subject removed in the settings is ignored).</summary>
    public static string? For(Domain.Entities.LearnerProfile? profile) =>
        Current is { } name && profile is { OnboardingCompleted: true } && profile.StrugglingSubjects.Contains(name) ? name : null;

    /// <summary>The code in the referential of the focused subject; null when there is no focus or it has no programme.</summary>
    public static string? CodeFor(Domain.Entities.LearnerProfile? profile) =>
        For(profile) is { } name ? SchoolSubjects.CodeFor(name, profile!.SchoolLevel) : null;

    /// <summary>
    /// Whether something belongs to the focused subject: its own subject name if it has one, else the subject of its
    /// notion (code). Something with neither (an old free course) belongs to every subject.
    /// </summary>
    public static bool Includes(Domain.Entities.LearnerProfile? profile, string? subjectName, string? subjectCode)
    {
        if (For(profile) is not { } focus)
            return true;
        if (subjectName is not null)
            return subjectName == focus;
        if (subjectCode is not null)
            return subjectCode == SchoolSubjects.CodeFor(focus, profile!.SchoolLevel);
        return true;
    }

    private sealed class Restore(string? before) : IDisposable
    {
        public void Dispose() => Value.Value = before;
    }
}
