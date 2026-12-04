using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Exercises;

namespace MonProfAI.Application.UseCases.Course;

/// <summary>The exercises of one of the student's courses, for the course page and its summary. Null if not his.</summary>
public sealed record GetCourseQuery(Guid UserId, Guid ConversationId) : IRequest<CourseDto?>;

public sealed record CourseDto(Guid ConversationId, Guid? NotionId, string? NotionTitle, IReadOnlyList<CourseExerciseDto> Exercises);

public sealed record CourseExerciseDto(
    Guid Id,
    string Statement,
    string Status,
    IReadOnlyList<HintDto> Hints,
    IReadOnlyList<AttemptDto> Attempts,
    ExerciseResultDto? Result);

public class GetCourseQueryHandler : IRequestHandler<GetCourseQuery, CourseDto?>
{
    private readonly IConversationRepository _conversations;
    private readonly IExerciseRepository _exercises;
    private readonly INotionRepository _notions;

    public GetCourseQueryHandler(IConversationRepository conversations, IExerciseRepository exercises, INotionRepository notions)
    {
        _conversations = conversations;
        _exercises = exercises;
        _notions = notions;
    }

    public async Task<CourseDto?> Handle(GetCourseQuery request, CancellationToken cancellationToken)
    {
        var conversation = await _conversations.GetOwnedAsync(request.ConversationId, request.UserId, cancellationToken);
        if (conversation is null)
            return null;

        var notion = conversation.NotionId is { } id ? await _notions.GetByIdAsync(id, cancellationToken) : null;
        var exercises = await _exercises.ListForConversationAsync(conversation.Id, request.UserId, cancellationToken);

        return new CourseDto(
            conversation.Id,
            conversation.NotionId,
            notion?.Title,
            exercises.Select(e => new CourseExerciseDto(
                    e.Id,
                    e.Statement,
                    e.Status.ToString(),
                    e.Hints.OrderBy(h => h.Level).Select(UnlockHintCommandHandler.ToDto).ToList(),
                    e.Attempts.OrderBy(a => a.CreatedAt)
                        .Select(a => new AttemptDto(a.Id, a.Answer, a.IsCorrect, a.Feedback, a.CreatedAt)).ToList(),
                    ExerciseResultDto.From(e.Result)))
                .ToList());
    }
}
