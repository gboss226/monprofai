using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.CoursePlans;
using MonProfAI.Application.UseCases.Exercises;

namespace MonProfAI.Application.UseCases.Course;

/// <summary>The exercises of one of the student's courses, for the course page and its summary. Null if not his.</summary>
public sealed record GetCourseQuery(Guid UserId, Guid ConversationId) : IRequest<CourseDto?>;

public sealed record CourseDto(
    Guid ConversationId, Guid? NotionId, string? NotionTitle, IReadOnlyList<CourseExerciseDto> Exercises, CourseRecapDto Recap,
    CoursePlanDto? Plan = null,
    IReadOnlyList<CourseDocuments.CourseDocumentDto>? Documents = null,
    Guid? StudentChapterId = null);

public sealed record CourseExerciseDto(
    Guid Id,
    string Statement,
    string Status,
    IReadOnlyList<HintDto> Hints,
    IReadOnlyList<AttemptDto> Attempts,
    ExerciseResultDto? Result,
    DateTime CreatedAt);

public class GetCourseQueryHandler : IRequestHandler<GetCourseQuery, CourseDto?>
{
    private readonly IConversationRepository _conversations;
    private readonly IExerciseRepository _exercises;
    private readonly INotionRepository _notions;
    private readonly IFlashcardRepository _flashcards;
    private readonly ICoursePlanRepository? _plans;

    private readonly ICourseDocumentRepository? _documents;

    public GetCourseQueryHandler(
        IConversationRepository conversations, IExerciseRepository exercises, INotionRepository notions, IFlashcardRepository flashcards,
        ICoursePlanRepository? plans = null, ICourseDocumentRepository? documents = null)
    {
        _documents = documents;
        _plans = plans;
        _conversations = conversations;
        _exercises = exercises;
        _notions = notions;
        _flashcards = flashcards;
    }

    public async Task<CourseDto?> Handle(GetCourseQuery request, CancellationToken cancellationToken)
    {
        var conversation = await _conversations.GetOwnedAsync(request.ConversationId, request.UserId, cancellationToken);
        if (conversation is null)
            return null;

        var notion = conversation.NotionId is { } id ? await _notions.GetByIdAsync(id, cancellationToken) : null;
        var exercises = await _exercises.ListForConversationAsync(conversation.Id, request.UserId, cancellationToken);

        var notionIds = exercises.Select(e => e.NotionId).Append(conversation.NotionId ?? Guid.Empty).Where(id => id != Guid.Empty).Distinct().ToList();
        var masteries = await _notions.GetMasteriesAsync(request.UserId, notionIds, cancellationToken);
        var flashcards = (await _flashcards.ListAsync(request.UserId, null, cancellationToken)).Where(c => notionIds.Contains(c.NotionId)).ToList();
        // The plan of the session: an interrupted course picks up where it stopped.
        var plan = _plans is null ? null : await _plans.GetCurrentAsync(conversation.Id, request.UserId, cancellationToken);
        var recap = CourseRecap.Build(conversation.Summary, exercises, conversation.NotionId, notion?.Title, masteries, flashcards, DateTime.UtcNow);

        return new CourseDto(
            conversation.Id,
            conversation.NotionId,
            notion?.Title,
            exercises.Select(e => new CourseExerciseDto(
                    e.Id,
                    e.Statement,
                    e.Status.ToString(),
                    e.Hints.OrderBy(h => h.Level).Select(UnlockHintCommandHandler.ToDto).ToList(),
                    e.Attempts.OrderBy(a => a.CreatedAt).Select(AttemptDto.From).ToList(),
                    ExerciseResultDto.From(e.Result),
                    e.CreatedAt))
                .ToList(),
            recap,
            plan is null ? null : CoursePlanRules.ToDto(plan),
            // The teacher's course it follows: joined to it, or filed under its chapter.
            _documents is null ? [] : (await new CourseDocuments.CourseSupports(_documents, _notions, null).ForCourseAsync(conversation, cancellationToken))
                .Select(CourseDocuments.CourseDocumentDto.From).ToList(),
            conversation.StudentChapterId);
    }
}
