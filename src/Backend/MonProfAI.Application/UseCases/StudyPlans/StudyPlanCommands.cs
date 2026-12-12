using MonProfAI.Application.UseCases.Programme;
using System.Text;
using System.Text.Json;
using FluentValidation;
using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Common;
using MonProfAI.Application.UseCases.Course;
using MonProfAI.Application.UseCases.Tutor;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.StudyPlans;

/// <summary>The diagnostic needs the student's class: his profile is not filled in.</summary>
public sealed class ProfileRequiredException : Exception
{
    public ProfileRequiredException() : base("Profile required") { }
}

public sealed class DiagnosticNotFoundException : Exception
{
    public DiagnosticNotFoundException() : base("Diagnostic not found") { }
}

public sealed class DiagnosticAlreadyDoneException : Exception
{
    public DiagnosticAlreadyDoneException() : base("Diagnostic already done") { }
}

public sealed record DiagnosticQuestionDto(Guid Id, Guid NotionId, string NotionTitle, string ChapterTitle, string Question, IReadOnlyList<string> Choices);

public sealed record DiagnosticDto(Guid Id, IReadOnlyList<DiagnosticQuestionDto> Questions);

/// <param name="AnswerIndex">-1 for "je ne sais pas".</param>
public sealed record DiagnosticCorrectionDto(
    Guid Id, string NotionTitle, string Question, IReadOnlyList<string> Choices, int CorrectIndex, int AnswerIndex,
    bool Correct, string Explanation, double? MasteryBefore, double MasteryAfter);

public sealed record DiagnosticResultDto(int Correct, int Total, IReadOnlyList<DiagnosticCorrectionDto> Questions, StudyPlanDto Plan);

/// <param name="Mastery">Current mastery of the notion, 0 to 1 (null: never worked on).</param>
/// <param name="Done">The session is done: he followed it (a course on the notion this week), or it succeeded.</param>
/// <param name="Succeeded">His mastery of the notion grew enough (<see cref="StudyPlanBuilder.IsDone"/>).</param>
public sealed record StudyPlanItemDto(
    Guid Id, int Week, int Order, Guid NotionId, string NotionTitle, string ChapterTitle, int Minutes, string Reason,
    double? Mastery, bool Done, bool Succeeded = false, Guid ChapterId = default);

/// <summary>The review of the week before: sessions planned, followed and succeeded.</summary>
public sealed record WeekReviewDto(int Planned, int Done, int Succeeded);

/// <param name="SubjectCodes">The subjects of the plan; empty: all his subjects.</param>
/// <param name="NotionOrder">The notions he moved, in his order; empty: the plan decides.</param>
public sealed record StudyPlanDto(
    Guid Id, DateTime CreatedAt, int SessionsPerWeek, int SessionMinutes, string? Goal, IReadOnlyList<StudyPlanItemDto> Items,
    WeekReviewDto? LastWeek = null, IReadOnlyList<string>? SubjectCodes = null, IReadOnlyList<Guid>? NotionOrder = null)
{
    /// <summary>The first session not done yet, or null when the plan is finished.</summary>
    public StudyPlanItemDto? Next => Items.FirstOrDefault(i => !i.Done);
}

// ---------- Start the diagnostic ----------

/// <summary>
/// Picks a few notions of the student's class (one per chapter in turn, those he has not mastered first) and asks the
/// model for one multiple-choice question on each. The right answers stay on the server.
/// </summary>
/// <exception cref="ProfileRequiredException">His class is unknown.</exception>
/// <exception cref="AiServiceException">The model failed or gave too few usable questions.</exception>
/// <param name="SubjectCodes">The subjects of the plan to come (codes); empty: all his subjects.</param>
public sealed record StartDiagnosticCommand(Guid UserId, IReadOnlyList<string>? SubjectCodes = null) : IRequest<DiagnosticDto>;

public class StartDiagnosticCommandHandler : IRequestHandler<StartDiagnosticCommand, DiagnosticDto>
{
    public const int QuestionCount = 6;
    public const int MinQuestions = 3;

    private const string SystemPrompt =
        "Tu es un professeur français qui prépare un court diagnostic de niveau, dans les matières de l'élève. " +
        "Tu réponds uniquement par un tableau JSON, sans aucun autre texte.";

    private readonly IStudyPlanRepository _plans;
    private readonly INotionRepository _notions;
    private readonly ILearnerProfileRepository _profiles;
    private readonly IAiChatService _ai;

    public StartDiagnosticCommandHandler(
        IStudyPlanRepository plans, INotionRepository notions, ILearnerProfileRepository profiles, IAiChatService ai)
    {
        _plans = plans;
        _notions = notions;
        _profiles = profiles;
        _ai = ai;
    }

    public async Task<DiagnosticDto> Handle(StartDiagnosticCommand request, CancellationToken cancellationToken)
    {
        var profile = await _profiles.GetByUserIdAsync(request.UserId);
        if (profile is not { OnboardingCompleted: true })
            throw new ProfileRequiredException();

        var masteries = (await _notions.GetAllMasteriesAsync(request.UserId, cancellationToken))
            .ToDictionary(m => m.NotionId, m => m.MasteryScore);
        // Only what his class has seen (and the chapter it is on): he cannot be tested on the rest.
        var ofLevel = InSubjects(await LevelNotionsAsync(_notions, profile, cancellationToken), request.SubjectCodes);
        var progress = ClassProgress.Of(ofLevel.Select(n => n.Chapter), profile.SeenChapterIds);
        var notions = PickNotions(
            ofLevel.Where(n => ClassProgress.StatusOf(progress, n.Chapter.Id) != ChapterStatus.NotYet).ToList(), masteries, QuestionCount);
        if (notions.Count == 0)
            throw new ProfileRequiredException();

        var answer = await AiJson.AskAsync(_ai, SystemPrompt, BuildPrompt(notions, profile.SchoolLevel), JsonValueKind.Array, cancellationToken);
        var questions = Parse(answer, notions);
        if (questions.Count < Math.Min(MinQuestions, notions.Count))
            throw new AiServiceException(AiErrorKind.InvalidResponse);

        var diagnostic = new Diagnostic { UserId = request.UserId, CreatedAt = DateTime.UtcNow };
        var order = 0;
        foreach (var q in questions)
        {
            diagnostic.Questions.Add(new DiagnosticQuestion
            {
                NotionId = q.Notion.Id, Order = ++order, Question = q.Question,
                ChoicesJson = JsonSerializer.Serialize(q.Choices), CorrectIndex = q.Correct, Explanation = q.Explanation,
            });
        }
        await _plans.AddDiagnosticAsync(diagnostic, cancellationToken);

        var byId = notions.ToDictionary(n => n.Id);
        return new DiagnosticDto(diagnostic.Id, diagnostic.Questions.OrderBy(q => q.Order)
            .Select(q => new DiagnosticQuestionDto(q.Id, q.NotionId, byId[q.NotionId].Title, byId[q.NotionId].Chapter.Title, q.Question, q.Choices()))
            .ToList());
    }

    /// <summary>The notions of his class in his subjects (onboarding questionnaire).</summary>
    internal static async Task<IReadOnlyList<Notion>> LevelNotionsAsync(INotionRepository repository, Domain.Entities.LearnerProfile profile, CancellationToken ct)
    {
        var scope = StudentScope.From(profile);
        return (await AllNotionsAsync(repository, ct)).Where(n => n.Chapter.SchoolLevel == profile.SchoolLevel && scope.HasSubject(n.Chapter.Subject)).ToList();
    }

    /// <summary>The notions of the given subjects (codes); all of them when none is given.</summary>
    internal static IReadOnlyList<Notion> InSubjects(IReadOnlyList<Notion> notions, IReadOnlyCollection<string>? codes) =>
        codes is null || codes.Count == 0 ? notions : notions.Where(n => codes.Contains(n.Chapter.Subject.Code)).ToList();

    internal static async Task<IReadOnlyList<Notion>> AllNotionsAsync(INotionRepository repository, CancellationToken ct) =>
        (await repository.GetReferentialAsync(ct))
            .SelectMany(s => s.Chapters.SelectMany(c => c.Notions.Select(n => { n.Chapter = c; c.Subject = s; return n; })))
            .ToList();

    /// <summary>One notion per chapter in turn, in programme order: the never-worked ones first, then the unmastered ones.</summary>
    public static IReadOnlyList<Notion> PickNotions(IReadOnlyList<Notion> ofLevel, IReadOnlyDictionary<Guid, double> mastery, int count)
    {
        int Rank(Notion n) => !mastery.TryGetValue(n.Id, out var s) ? 0 : s < CourseRecommender.Mastered ? 1 : 2;
        var queues = ofLevel
            .GroupBy(n => n.Chapter.Id)
            .OrderBy(g => g.First().Chapter.Order)
            .Select(g => new Queue<Notion>(g.OrderBy(Rank).ThenBy(n => n.Order)))
            .ToList();
        var picked = new List<Notion>();
        while (picked.Count < count && queues.Any(q => q.Count > 0))
        {
            foreach (var q in queues.Where(q => q.Count > 0))
            {
                if (picked.Count == count)
                    break;
                picked.Add(q.Dequeue());
            }
        }
        return picked;
    }

    public static string BuildPrompt(IReadOnlyList<Notion> notions, SchoolLevel level)
    {
        var sb = new StringBuilder($"L'élève est en {TutorPromptBuilder.LevelLabel(level)}. Voici les notions à tester :\n");
        for (var i = 0; i < notions.Count; i++)
            sb.Append($"Q{i + 1} | {notions[i].Chapter.Title} | {notions[i].Title}{(string.IsNullOrWhiteSpace(notions[i].ShortDescription) ? "" : $" ({notions[i].ShortDescription})")}\n");
        sb.Append("""

            Pour chaque notion, écris UNE question à choix multiples qui vérifie si l'élève la maîtrise : courte, faisable de tête ou avec un calcul simple en moins d'une minute, au niveau du programme.
            - 4 choix plausibles, un seul juste. Les mauvais choix correspondent à des erreurs classiques.
            - Formules en LaTeX entre $...$.
            - « explication » : une ou deux phrases qui justifient la bonne réponse.

            Réponds uniquement par un tableau JSON :
            [{"code":"Q1","question":"...","choix":["...","...","...","..."],"bonne":0,"explication":"..."}]
            """);
        return sb.ToString();
    }

    public sealed record ParsedQuestion(Notion Notion, string Question, IReadOnlyList<string> Choices, int Correct, string Explanation);

    /// <summary>
    /// The usable questions, one per notion: known code, 4 distinct choices, a valid answer. The choices are shuffled so
    /// that the right one is not always in the same place.
    /// </summary>
    public static IReadOnlyList<ParsedQuestion> Parse(JsonElement array, IReadOnlyList<Notion> notions, Random? random = null)
    {
        random ??= Random.Shared;
        var result = new List<ParsedQuestion>();
        var used = new HashSet<int>();
        foreach (var item in array.EnumerateArray())
        {
            var code = AiJson.String(item, "code", 8);
            if (code is null || !code.StartsWith('Q') || !int.TryParse(code[1..], out var n) || n < 1 || n > notions.Count || !used.Add(n))
                continue;
            var question = AiJson.String(item, "question", 600);
            var explanation = AiJson.String(item, "explication", 600) ?? "";
            if (question is null || !item.TryGetProperty("choix", out var c) || c.ValueKind != JsonValueKind.Array)
                continue;
            var choices = c.EnumerateArray()
                .Select(x => x.ValueKind == JsonValueKind.String ? x.GetString()!.Trim() : "")
                .ToList();
            if (choices.Count != 4 || choices.Any(x => x.Length is 0 or > 200) || choices.Distinct().Count() != 4)
                continue;
            if (!item.TryGetProperty("bonne", out var b) || !b.TryGetInt32(out var correct) || correct is < 0 or > 3)
                continue;

            var right = choices[correct];
            var shuffled = choices.OrderBy(_ => random.Next()).ToList();
            result.Add(new ParsedQuestion(notions[n - 1], question, shuffled, shuffled.IndexOf(right), explanation));
        }
        return result.OrderBy(q => notions.ToList().IndexOf(q.Notion)).ToList();
    }
}

internal static class DiagnosticQuestionExtensions
{
    public static IReadOnlyList<string> Choices(this DiagnosticQuestion question) =>
        JsonSerializer.Deserialize<List<string>>(question.ChoicesJson) ?? new List<string>();
}

// ---------- Submit the diagnostic: mastery and plan ----------

/// <param name="Choice">Index of the chosen answer, or -1 for "je ne sais pas".</param>
public sealed record DiagnosticAnswer(Guid QuestionId, int Choice);

/// <summary>
/// Corrects the diagnostic, moves the mastery of the notions tested (<see cref="DiagnosticRule"/>) and makes the study
/// plan (<see cref="StudyPlanBuilder"/>). A question left unanswered counts as "je ne sais pas".
/// </summary>
public sealed record SubmitDiagnosticCommand(
    Guid UserId, Guid DiagnosticId, IReadOnlyList<DiagnosticAnswer> Answers, int SessionsPerWeek, int SessionMinutes, string? Goal,
    IReadOnlyList<string>? SubjectCodes = null)
    : IRequest<DiagnosticResultDto>;

public class SubmitDiagnosticCommandValidator : AbstractValidator<SubmitDiagnosticCommand>
{
    public SubmitDiagnosticCommandValidator()
    {
        RuleFor(x => x.SessionsPerWeek).InclusiveBetween(1, 7).WithMessage("Choisis entre 1 et 7 séances par semaine");
        RuleFor(x => x.SessionMinutes).InclusiveBetween(10, 120).WithMessage("Une séance dure entre 10 et 120 minutes");
        RuleFor(x => x.Goal).MaximumLength(200).WithMessage("Ton objectif ne doit pas dépasser 200 caractères");
        RuleFor(x => x.Answers).NotNull();
    }
}

public class SubmitDiagnosticCommandHandler : IRequestHandler<SubmitDiagnosticCommand, DiagnosticResultDto>
{
    private readonly IStudyPlanRepository _plans;
    private readonly INotionRepository _notions;
    private readonly ILearnerProfileRepository _profiles;

    public SubmitDiagnosticCommandHandler(IStudyPlanRepository plans, INotionRepository notions, ILearnerProfileRepository profiles)
    {
        _plans = plans;
        _notions = notions;
        _profiles = profiles;
    }

    public async Task<DiagnosticResultDto> Handle(SubmitDiagnosticCommand request, CancellationToken cancellationToken)
    {
        var diagnostic = await _plans.GetDiagnosticAsync(request.DiagnosticId, request.UserId, cancellationToken)
            ?? throw new DiagnosticNotFoundException();
        if (diagnostic.CompletedAt is not null)
            throw new DiagnosticAlreadyDoneException();
        var profile = await _profiles.GetByUserIdAsync(request.UserId);
        if (profile is not { OnboardingCompleted: true })
            throw new ProfileRequiredException();

        var before = (await _notions.GetAllMasteriesAsync(request.UserId, cancellationToken))
            .ToDictionary(m => m.NotionId, m => m.MasteryScore);
        var answers = request.Answers.GroupBy(a => a.QuestionId).ToDictionary(g => g.Key, g => g.Last().Choice);

        var updates = new Dictionary<Guid, double>();
        var corrections = new List<DiagnosticCorrectionDto>();
        foreach (var q in diagnostic.Questions.OrderBy(q => q.Order))
        {
            var choices = q.Choices();
            var choice = answers.TryGetValue(q.Id, out var c) && c >= 0 && c < choices.Count ? c : -1;
            q.AnswerIndex = choice;
            var outcome = choice == -1 ? DiagnosticOutcome.DontKnow : choice == q.CorrectIndex ? DiagnosticOutcome.Right : DiagnosticOutcome.Wrong;
            double? previous = updates.TryGetValue(q.NotionId, out var u) ? u : before.TryGetValue(q.NotionId, out var b) ? b : null;
            var after = DiagnosticRule.Apply(previous, outcome);
            updates[q.NotionId] = after;
            corrections.Add(new DiagnosticCorrectionDto(q.Id, q.Notion.Title, q.Question, choices, q.CorrectIndex, choice,
                outcome == DiagnosticOutcome.Right, q.Explanation, before.TryGetValue(q.NotionId, out var b0) ? b0 : null, after));
        }
        diagnostic.CompletedAt = DateTime.UtcNow;
        await _notions.SetMasteriesAsync(request.UserId, updates, cancellationToken);

        var mastery = new Dictionary<Guid, double>(before);
        foreach (var (id, score) in updates)
            mastery[id] = score;
        var all = await StartDiagnosticCommandHandler.AllNotionsAsync(_notions, cancellationToken);
        var plan = StudyPlanWeekly.Make(
            request.UserId, diagnostic.Id, request.SessionsPerWeek, request.SessionMinutes,
            string.IsNullOrWhiteSpace(request.Goal) ? null : request.Goal.Trim(), request.SubjectCodes ?? [], profile, all, mastery,
            DateTime.UtcNow, out var progress);
        // The answers, the diagnostic's end and the plan are saved together.
        await _plans.AddPlanAsync(plan, cancellationToken);
        StudyPlanWeekly.AttachNotions(plan, all);
        return new DiagnosticResultDto(
            corrections.Count(c => c.Correct), corrections.Count, corrections, GetStudyPlanQueryHandler.ToDto(plan, mastery, null, progress));
    }
}

// ---------- Read the plan ----------

/// <summary>
/// The student's study plan for this week, with each session's progress and the review of last week, or null if he has
/// none. A plan of an earlier week is made again first (<see cref="StudyPlanWeekly"/>).
/// </summary>
public sealed record GetStudyPlanQuery(Guid UserId) : IRequest<StudyPlanDto?>;

public class GetStudyPlanQueryHandler : IRequestHandler<GetStudyPlanQuery, StudyPlanDto?>
{
    private readonly IStudyPlanRepository _plans;
    private readonly INotionRepository _notions;
    private readonly ILearnerProfileRepository _profiles;
    private readonly IConversationRepository _conversations;

    public GetStudyPlanQueryHandler(
        IStudyPlanRepository plans, INotionRepository notions, ILearnerProfileRepository profiles, IConversationRepository conversations)
    {
        _plans = plans;
        _notions = notions;
        _profiles = profiles;
        _conversations = conversations;
    }

    public async Task<StudyPlanDto?> Handle(GetStudyPlanQuery request, CancellationToken cancellationToken)
    {
        var current = await StudyPlanWeekly.CurrentAsync(_plans, _notions, _profiles, request.UserId, DateTime.UtcNow, cancellationToken);
        if (current is null)
            return null;
        var subject = current.Plan.SubjectCodes.Count == 1 ? current.Plan.SubjectCodes[0] : null;
        var courses = await _conversations.ListForUserAsync(request.UserId, cancellationToken);
        var followed = PlanWeek.FollowedCourses(courses, PlanWeek.MondayOf(current.Plan.CreatedAt));

        WeekReviewDto? lastWeek = null;
        // Last week's plan: the latest one made before this Monday (a plan changed this week is not last week).
        if (await _plans.GetPlanBeforeAsync(request.UserId, subject, PlanWeek.MondayOf(current.Plan.CreatedAt), cancellationToken) is { } previous)
        {
            var since = PlanWeek.MondayOf(previous.CreatedAt);
            var before = PlanWeek.FollowedCourses(courses.Where(c => c.UpdatedAt < PlanWeek.MondayOf(current.Plan.CreatedAt)), since);
            var week = ToDto(previous, current.Mastery, before, current.Progress).Items.Where(i => i.Week == 1).ToList();
            if (week.Count > 0)
                lastWeek = new WeekReviewDto(week.Count, week.Count(i => i.Done), week.Count(i => i.Succeeded));
        }
        return ToDto(current.Plan, current.Mastery, followed, current.Progress) with { LastWeek = lastWeek };
    }

    /// <param name="followed">Courses followed on each notion this week (<see cref="PlanWeek.FollowedCourses"/>); null: unknown.</param>
    /// <param name="progress">The chapters seen in class (kept for callers; the sessions already follow it).</param>
    public static StudyPlanDto ToDto(
        StudyPlan plan, IReadOnlyDictionary<Guid, double> mastery,
        IReadOnlyDictionary<Guid, int>? followed = null, IReadOnlyDictionary<Guid, ChapterStatus>? progress = null)
    {
        var items = plan.Items.OrderBy(i => i.Order).ToList();
        var dtos = items.Select(item =>
        {
            var sameNotion = items.Where(i => i.NotionId == item.NotionId).ToList();
            var index = sameNotion.IndexOf(item) + 1;
            double? now = mastery.TryGetValue(item.NotionId, out var m) ? m : null;
            var succeeded = StudyPlanBuilder.IsDone(item.MasteryAtStart, now, index, sameNotion.Count);
            var attended = followed is not null && followed.TryGetValue(item.NotionId, out var n) && n >= index;
            return new StudyPlanItemDto(item.Id, item.Week, item.Order, item.NotionId, item.Notion.Title, item.Notion.Chapter.Title,
                item.Minutes, item.Reason, now, attended || succeeded, succeeded, item.Notion.ChapterId);
        }).ToList();
        return new StudyPlanDto(plan.Id, plan.CreatedAt, plan.SessionsPerWeek, plan.SessionMinutes, plan.Goal, dtos, null, plan.SubjectCodes, plan.NotionOrder);
    }
}
