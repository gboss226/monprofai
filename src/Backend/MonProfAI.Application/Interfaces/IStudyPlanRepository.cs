using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.Interfaces;

/// <summary>Diagnostics and study plans. Every read takes the owner's id.</summary>
public interface IStudyPlanRepository
{
    Task AddDiagnosticAsync(Diagnostic diagnostic, CancellationToken cancellationToken = default);

    /// <summary>The diagnostic with its questions (tracked, to record the answers), if it is the student's.</summary>
    Task<Diagnostic?> GetDiagnosticAsync(Guid diagnosticId, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Saves the plan and every pending change (the diagnostic's answers), together.</summary>
    Task AddPlanAsync(StudyPlan plan, CancellationToken cancellationToken = default);

    /// <summary>The student's latest plan with its items and their notions (chapter included), or null.</summary>
    Task<StudyPlan?> GetLatestPlanAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The student's latest plan for a subject (code) with its items and their notions, or null. A plan made for every
    /// subject (older plans) counts for each. <paramref name="subjectCode"/> null: his latest plan, whatever its subject.
    /// </summary>
    Task<StudyPlan?> GetLatestPlanForAsync(Guid userId, string? subjectCode, CancellationToken cancellationToken = default);

    /// <summary>His plan for the same subject made just before <paramref name="before"/> (the week before), or null.</summary>
    Task<StudyPlan?> GetPlanBeforeAsync(Guid userId, string? subjectCode, DateTime before, CancellationToken cancellationToken = default);
}
