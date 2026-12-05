using System.Text.Json;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Board;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Tutor;

/// <summary>What the tutor gets for one answer: its instructions and the tools it may call.</summary>
public interface ITutorSession
{
    string SystemPrompt { get; }
    IReadOnlyList<AiTool> Tools { get; }
    Task<AiToolOutcome> ExecuteAsync(string name, JsonElement input, CancellationToken cancellationToken);
}

/// <summary>The message the tutor is about to answer (its intent shapes the plan of a course).</summary>
public sealed record StudentTurn(string? Message, bool HasImages = false);

/// <summary>Picks the session that fits a conversation (free chat or guided course).</summary>
public interface ITutorSessionFactory
{
    Task<ITutorSession> CreateAsync(Conversation conversation, TutorPromptContext context, StudentTurn turn, CancellationToken cancellationToken);
}

/// <summary>The chat: the tutor's prompt and the whiteboard tools.</summary>
public sealed class ChatTutorSession : ITutorSession
{
    public ChatTutorSession(TutorPromptContext context)
    {
        SystemPrompt = TutorPromptBuilder.Build(context);
    }

    public string SystemPrompt { get; }

    public IReadOnlyList<AiTool> Tools => BoardTools.Definitions;

    public Task<AiToolOutcome> ExecuteAsync(string name, JsonElement input, CancellationToken cancellationToken) =>
        Task.FromResult(BoardTools.IsBoardTool(name)
            ? BoardTools.Execute(name, input)
            : new AiToolOutcome($"L'outil {name} n'existe pas ici.", IsError: true));
}

public sealed class TutorSessionFactory : ITutorSessionFactory
{
    private readonly INotionRepository _notions;
    private readonly IExerciseRepository _exercises;
    private readonly IConversationRepository _conversations;
    private readonly IStudyPlanRepository? _plans;
    private readonly ICoursePlanRepository? _coursePlans;
    private readonly ICourseDocumentRepository? _documents;
    private readonly ISchoolTestRepository? _tests;
    private readonly IScheduleRepository? _schedule;
    private readonly IStudentChapterRepository? _studentChapters;

    public TutorSessionFactory(
        INotionRepository notions, IExerciseRepository exercises, IConversationRepository conversations,
        IStudyPlanRepository? plans = null, ICoursePlanRepository? coursePlans = null, ICourseDocumentRepository? documents = null,
        ISchoolTestRepository? tests = null, IScheduleRepository? schedule = null, IStudentChapterRepository? studentChapters = null)
    {
        _studentChapters = studentChapters;
        _schedule = schedule;
        _tests = tests;
        _documents = documents;
        _coursePlans = coursePlans;
        _notions = notions;
        _exercises = exercises;
        _conversations = conversations;
        _plans = plans;
    }

    public async Task<ITutorSession> CreateAsync(
        Conversation conversation, TutorPromptContext context, StudentTurn turn, CancellationToken cancellationToken)
    {
        if (conversation.Mode != ConversationMode.Course)
            return new ChatTutorSession(context);

        // The history replayed to the model is text only: the exercises (and their identifiers) go in the prompt,
        // so that it can still record an answer to an exercise it gave in an earlier message.
        var exercises = await _exercises.ListForConversationAsync(conversation.Id, conversation.UserId, cancellationToken);

        // The tutor's memory: the student's previous courses and the next session of his study plan.
        var past = new List<Course.PastCourse>();
        foreach (var previous in await _conversations.ListRecentCoursesAsync(
                     conversation.UserId, conversation.Id, Course.CourseMemory.CoursesRemembered, cancellationToken))
            past.Add(new Course.PastCourse(previous,
                await _exercises.ListForConversationAsync(previous.Id, conversation.UserId, cancellationToken)));
        StudyPlanItem? next = null;
        if (_plans is not null && await _plans.GetLatestPlanAsync(conversation.UserId, cancellationToken) is { } plan)
        {
            var mastery = (await _notions.GetAllMasteriesAsync(conversation.UserId, cancellationToken))
                .ToDictionary(m => m.NotionId, m => m.MasteryScore);
            var nextId = StudyPlans.GetStudyPlanQueryHandler.ToDto(plan, mastery).Next?.Id;
            next = plan.Items.FirstOrDefault(i => i.Id == nextId);
        }
        var memory = Course.CourseMemory.Describe(past, next, DateTime.UtcNow);

        // The tests he noted in his planning: the tutor plans for them.
        if (_tests is not null)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            memory += Planning.SchoolTestRules.Describe(await _tests.ListAsync(conversation.UserId, today, cancellationToken), today);
        }

        // His timetable: his classes at school and the sessions he planned with the tutor.
        if (_schedule is not null)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            memory += Planning.ScheduleRules.Describe(await _schedule.ListAsync(conversation.UserId, today, cancellationToken), today);
        }

        // The teacher's course material (joined to the course, or filed under its chapter): the tutor follows it.
        // Without any, he is shown what the student filed under his chapters, or asks him for it once.
        CourseDocuments.CourseSupportTools? supportTools = null;
        if (_documents is not null)
        {
            var supports = new CourseDocuments.CourseSupports(_documents, _notions, _studentChapters);
            var documents = await supports.ForCourseAsync(conversation, cancellationToken);
            if (documents.Count > 0)
                memory += CourseDocuments.CourseDocumentRules.Describe(documents);
            else
            {
                memory += CourseDocuments.CourseDocumentRules.DescribeLibrary(
                    await supports.LibraryAsync(conversation.UserId, cancellationToken), conversation.SupportAsked);
                supportTools = new CourseDocuments.CourseSupportTools(conversation, _documents, _conversations);
            }
            if (conversation.StudentChapterId is { } own && _studentChapters is not null
                && await _studentChapters.GetOwnedAsync(own, conversation.UserId, cancellationToken) is { } chapter)
                memory += $"\n\n**Le chapitre de la séance**, noté par l'élève : {chapter.Subject} · « {chapter.Title} ». " +
                          "Cherche d'abord la notion du programme qui lui correspond (chercher_notion). S'il n'y en a pas, crée le plan avec « sujet » sans notion_id, " +
                          "et donne les exercices dans ton message (proposer_exercice demande une notion du programme).";
        }

        if (_coursePlans is null)
            return new Course.CourseTutorSession(conversation, context, _notions, _exercises, _conversations, exercises, memory, supportTools: supportTools);

        // The plan of the session, or a plan to take up, and what the student seems to want.
        var current = await _coursePlans.GetCurrentAsync(conversation.Id, conversation.UserId, cancellationToken);
        var unfinished = current is null
            ? await _coursePlans.GetLatestUnfinishedAsync(conversation.UserId, conversation.Id, cancellationToken)
            : null;
        var intent = CoursePlans.CoursePlanPrompt.IsAutomatic(turn.Message)
            ? null
            : CoursePlans.IntentDetector.Detect(turn.Message, turn.HasImages);
        var planText = CoursePlans.CoursePlanPrompt.Describe(current, unfinished, intent, DateTime.UtcNow);
        var tools = new CoursePlans.CoursePlanTools(conversation, _coursePlans, _notions, _exercises, _conversations);
        return new Course.CourseTutorSession(conversation, context, _notions, _exercises, _conversations, exercises, memory, tools, planText, supportTools);
    }
}
