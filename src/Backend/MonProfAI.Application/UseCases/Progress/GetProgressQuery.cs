using MediatR;
using MonProfAI.Application.Interfaces;

namespace MonProfAI.Application.UseCases.Progress;

/// <summary>The student's mastery of each notion he has worked on, and his latest finished exercises.</summary>
public sealed record GetProgressQuery(Guid UserId) : IRequest<ProgressDto>;

/// <param name="LastCourse">The student's latest course, for "la dernière fois…" on the home page; null if none.</param>
public sealed record ProgressDto(
    IReadOnlyList<NotionMasteryDto> Masteries, IReadOnlyList<RecentResultDto> RecentResults, LastCourseDto? LastCourse = null);

/// <param name="Summary">The tutor's summary, or the facts of the course when he made none.</param>
public sealed record LastCourseDto(Guid ConversationId, Guid? NotionId, string? NotionTitle, string Summary, DateTime UpdatedAt);

/// <param name="Score">From 0 to 1.</param>
/// <param name="ExercisesCount">Exercises finished on this notion.</param>
public sealed record NotionMasteryDto(Guid NotionId, double Score, int ExercisesCount, DateTime LastActivity);

public sealed record RecentResultDto(
    Guid ExerciseId,
    Guid NotionId,
    string NotionTitle,
    bool Succeeded,
    int HintsUsed,
    int Attempts,
    double MasteryBefore,
    double MasteryAfter,
    DateTime CompletedAt);

public class GetProgressQueryHandler : IRequestHandler<GetProgressQuery, ProgressDto>
{
    public const int RecentResultsCount = 10;

    private readonly INotionRepository _notions;
    private readonly IExerciseRepository _exercises;
    private readonly IConversationRepository _conversations;

    public GetProgressQueryHandler(INotionRepository notions, IExerciseRepository exercises, IConversationRepository conversations)
    {
        _notions = notions;
        _exercises = exercises;
        _conversations = conversations;
    }

    public async Task<ProgressDto> Handle(GetProgressQuery request, CancellationToken cancellationToken)
    {
        var masteries = await _notions.GetAllMasteriesAsync(request.UserId, cancellationToken);
        var results = await _exercises.GetRecentResultsAsync(request.UserId, RecentResultsCount, cancellationToken);

        LastCourseDto? last = null;
        if ((await _conversations.ListRecentCoursesAsync(request.UserId, null, 1, cancellationToken)).FirstOrDefault() is { } course)
        {
            var summary = course.Summary;
            if (string.IsNullOrWhiteSpace(summary))
            {
                var exercises = await _exercises.ListForConversationAsync(course.Id, request.UserId, cancellationToken);
                var facts = Course.CourseMemory.Facts(exercises, withOpenExercise: false);
                summary = char.ToUpper(facts[0]) + facts[1..];
            }
            last = new LastCourseDto(course.Id, course.NotionId, course.Notion?.Title, summary, course.UpdatedAt);
        }

        return new ProgressDto(
            masteries
                .Select(m => new NotionMasteryDto(m.NotionId, m.MasteryScore, m.AttemptCount, m.LastActivity))
                .ToList(),
            results
                .Select(r => new RecentResultDto(
                    r.ExerciseId, r.Exercise.NotionId, r.Exercise.Notion.Title, r.Succeeded, r.HintsUsed, r.Attempts,
                    r.MasteryBefore, r.MasteryAfter, r.CompletedAt))
                .ToList(),
            last);
    }
}
