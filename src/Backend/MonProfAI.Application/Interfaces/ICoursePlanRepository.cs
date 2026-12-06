using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.Interfaces;

/// <summary>Plans of the courses. Plans are tracked: change them, then call <see cref="SaveAsync"/>.</summary>
public interface ICoursePlanRepository
{
    /// <summary>
    /// The plan of a course (active, or done and still shown), with its steps in order; null when there is none.
    /// A replaced plan is never the current one.
    /// </summary>
    Task<CoursePlan?> GetCurrentAsync(Guid conversationId, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>One of the student's plans, from any course; null if it does not exist or is someone else's.</summary>
    Task<CoursePlan?> GetOwnedAsync(Guid planId, Guid userId, CancellationToken cancellationToken = default);

    Task AddAsync(CoursePlan plan, CancellationToken cancellationToken = default);

    /// <summary>
    /// The student's latest plan left unfinished in another course (replaced or interrupted), to offer it again.
    /// </summary>
    Task<CoursePlan?> GetLatestUnfinishedAsync(Guid userId, Guid excludeConversationId, CancellationToken cancellationToken = default);

    /// <summary>The student's next test (a revision plan with a date, from today on), or null.</summary>
    Task<CoursePlan?> GetNextTestAsync(Guid userId, DateOnly today, CancellationToken cancellationToken = default);

    Task SaveAsync(CancellationToken cancellationToken = default);
}
