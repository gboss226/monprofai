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
}
