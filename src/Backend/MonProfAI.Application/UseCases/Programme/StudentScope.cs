using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Programme;

/// <summary>
/// What the onboarding questionnaire says the student studies: his class and his subjects. Everything that shows or
/// proposes a part of the programme (home page, course suggestions, the tutor's search, the study plan) goes through it.
/// </summary>
/// <param name="Level">His class; null when the questionnaire is not filled in (every class).</param>
/// <param name="SubjectCodes">Codes of his subjects in the referential; null when he picked none (every subject).</param>
/// <param name="SubjectNames">His subjects as he picked them, « Autre » included.</param>
public sealed record StudentScope(SchoolLevel? Level, IReadOnlySet<string>? SubjectCodes, IReadOnlyList<string> SubjectNames)
{
    public static readonly StudentScope Everything = new(null, null, []);

    public static StudentScope From(Domain.Entities.LearnerProfile? profile)
    {
        if (profile is not { OnboardingCompleted: true })
            return Everything;
        // The subject he chose after logging in: only that one (a subject without programme matches no chapter).
        if (SubjectFocus.For(profile) is { } focus)
        {
            var code = SchoolSubjects.CodeFor(focus, profile.SchoolLevel);
            return new StudentScope(profile.SchoolLevel, code is null ? new HashSet<string>() : new HashSet<string> { code }, [focus]);
        }
        var codes = profile.StrugglingSubjects
            .Select(s => SchoolSubjects.CodeFor(s, profile.SchoolLevel))
            .OfType<string>()
            .ToHashSet();
        // Only « Autre », or nothing: no subject of the referential to restrict to.
        return new StudentScope(profile.SchoolLevel, codes.Count == 0 ? null : codes, profile.StrugglingSubjects.ToList());
    }

    /// <summary>One of his subjects (any class: prerequisites of earlier years stay reachable).</summary>
    public bool HasSubject(Subject subject) => SubjectCodes is null || SubjectCodes.Contains(subject.Code);

    /// <summary>A chapter of his programme: his class and one of his subjects.</summary>
    public bool Includes(Chapter chapter) => (Level is null || chapter.SchoolLevel == Level) && HasSubject(chapter.Subject);

    /// <summary>The notions of his subjects, every class, each with its chapter and subject loaded.</summary>
    public IReadOnlyList<Notion> Notions(IEnumerable<Subject> referential) =>
        referential.Where(HasSubject)
            .SelectMany(s => s.Chapters.SelectMany(c => c.Notions.Select(n => { n.Chapter = c; c.Subject = s; return n; })))
            .ToList();

    /// <summary>
    /// His subjects that have no chapter in his class yet (« Autre », or a subject not written for his class):
    /// the page says so, and the tutor helps from the student's own course.
    /// </summary>
    public IReadOnlyList<string> SubjectsWithoutProgramme(IEnumerable<Subject> referential)
    {
        if (Level is not { } level)
            return [];
        var available = referential.Where(s => s.Chapters.Any(c => c.SchoolLevel == level)).Select(s => s.Code).ToHashSet();
        return SubjectNames.Where(name => SchoolSubjects.CodeFor(name, level) is not { } code || !available.Contains(code))
            .Distinct().ToList();
    }

    /// <summary>For the tutor: « Mathématiques, Français ».</summary>
    public string Describe() => SubjectNames.Count == 0 ? "toutes les matières" : string.Join(", ", SubjectNames);
}
