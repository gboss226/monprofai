using System.Text;
using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Course;
using MonProfAI.Application.UseCases.CourseDocuments;
using MonProfAI.Application.UseCases.Flashcards;
using MonProfAI.Application.UseCases.Home;
using MonProfAI.Application.UseCases.Tutor;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Programme;

/// <param name="Mastery">0 to 1; null when never worked on.</param>
/// <param name="Exercises">Exercises done (finished) on the notion.</param>
public sealed record ProgrammeNotionDto(
    Guid Id, string Title, string? Description, double? Mastery, int Exercises, int Flashcards, int FlashcardsDue);

/// <param name="Number">Its number in the programme of its subject and class.</param>
/// <param name="Mastery">Mean mastery of its notions (never-worked ones count 0); null when none is worked on.</param>
/// <param name="Documents">The teacher's course he filed under it (Paul builds every course on the chapter on it); null when not read.</param>
public sealed record ProgrammeChapterDto(
    Guid Id, int Number, string Title, double? Mastery, int Exercises, int Flashcards, int FlashcardsDue, bool HasSheet,
    IReadOnlyList<ProgrammeNotionDto> Notions, IReadOnlyList<CourseDocumentDto>? Documents = null);

public sealed record ProgrammeSubjectDto(string Code, string Name, IReadOnlyList<ProgrammeChapterDto> Chapters);

/// <param name="MissingSubjects">His subjects with no programme for his class yet.</param>
public sealed record ProgrammeDto(string? Level, IReadOnlyList<ProgrammeSubjectDto> Subjects, IReadOnlyList<string> MissingSubjects);

/// <summary>
/// « Où j'en suis ? » : the chapters of his class in his subjects (onboarding questionnaire), each notion with its
/// mastery, exercises done and flashcards.
/// </summary>
public sealed record GetProgrammeQuery(Guid UserId) : IRequest<ProgrammeDto>;

public class GetProgrammeQueryHandler : IRequestHandler<GetProgrammeQuery, ProgrammeDto>
{
    private readonly INotionRepository _notions;
    private readonly ILearnerProfileRepository _profiles;
    private readonly IExerciseRepository _exercises;
    private readonly IFlashcardRepository _flashcards;
    private readonly IChapterSheetRepository _sheets;
    private readonly ICourseDocumentRepository _documents;

    public GetProgrammeQueryHandler(
        INotionRepository notions, ILearnerProfileRepository profiles, IExerciseRepository exercises,
        IFlashcardRepository flashcards, IChapterSheetRepository sheets, ICourseDocumentRepository documents)
    {
        _notions = notions;
        _profiles = profiles;
        _exercises = exercises;
        _flashcards = flashcards;
        _sheets = sheets;
        _documents = documents;
    }

    public async Task<ProgrammeDto> Handle(GetProgrammeQuery request, CancellationToken ct)
    {
        var profile = await _profiles.GetByUserIdAsync(request.UserId);
        var scope = StudentScope.From(profile);
        var referential = await _notions.GetReferentialAsync(ct);
        var stats = await ProgrammeStats.LoadAsync(request.UserId, _notions, _exercises, _flashcards, ct);

        var chapters = ProgrammeStats.ChaptersOf(scope, referential);
        var written = await _sheets.ListWrittenAsync(chapters.Select(c => c.Id).ToList(), ct);
        // The teacher's course he filed under each chapter, so he can add it before starting a course.
        var filed = (await _documents.ListFiledAsync(request.UserId, ct))
            .Where(d => d.ChapterId is not null)
            .ToLookup(d => d.ChapterId!.Value);
        var subjects = chapters
            .GroupBy(c => c.Subject.Code)
            .Select(g => new ProgrammeSubjectDto(g.Key, g.First().Subject.Name,
                g.Select((c, i) => stats.Chapter(c, i + 1, written.Contains(c.Id)) with
                {
                    Documents = filed[c.Id].Select(CourseDocumentDto.From).ToList(),
                }).ToList()))
            .ToList();

        return new ProgrammeDto(
            scope.Level is { } l ? TutorPromptBuilder.LevelLabel(l) : null,
            subjects,
            scope.SubjectsWithoutProgramme(referential));
    }
}

/// <summary>The student's mastery, exercises and flashcards per notion, to describe chapters.</summary>
internal sealed class ProgrammeStats
{
    private readonly IReadOnlyDictionary<Guid, double> _mastery;
    private readonly ILookup<Guid, Exercise> _exercises;
    private readonly ILookup<Guid, Flashcard> _cards;
    private readonly DateTime _now = DateTime.UtcNow;

    private ProgrammeStats(IReadOnlyDictionary<Guid, double> mastery, ILookup<Guid, Exercise> exercises, ILookup<Guid, Flashcard> cards)
    {
        _mastery = mastery;
        _exercises = exercises;
        _cards = cards;
    }

    public static async Task<ProgrammeStats> LoadAsync(
        Guid userId, INotionRepository notions, IExerciseRepository exercises, IFlashcardRepository flashcards, CancellationToken ct) =>
        new((await notions.GetAllMasteriesAsync(userId, ct)).ToDictionary(m => m.NotionId, m => m.MasteryScore),
            (await exercises.ListForUserAsync(userId, null, ct)).ToLookup(e => e.NotionId),
            (await flashcards.ListAsync(userId, null, ct)).ToLookup(c => c.NotionId));

    /// <summary>The chapters of his class in his subjects, maths first, in programme order.</summary>
    public static List<Chapter> ChaptersOf(StudentScope scope, IEnumerable<Subject> referential) =>
        referential
            .SelectMany(s => s.Chapters.Select(c => { c.Subject = s; return c; }))
            .Where(scope.Includes)
            .OrderBy(c => SubjectRank(scope, c.Subject)).ThenBy(c => c.Subject.Code == SchoolSubjects.Maths ? 0 : 1)
            .ThenBy(c => c.Subject.Name).ThenBy(c => c.SchoolLevel).ThenBy(c => c.Order)
            .ToList();

    private static int SubjectRank(StudentScope scope, Subject subject)
    {
        var i = scope.SubjectNames.ToList().FindIndex(n => scope.Level is { } l && SchoolSubjects.CodeFor(n, l) == subject.Code);
        return i < 0 ? int.MaxValue : i;
    }

    public double? Mastery(Guid notionId) => _mastery.TryGetValue(notionId, out var s) ? s : null;

    public IEnumerable<Exercise> Exercises(Guid notionId) => _exercises[notionId];

    public IEnumerable<Flashcard> Cards(Guid notionId) => _cards[notionId];

    public ProgrammeNotionDto Notion(Notion n) => new(
        n.Id, n.Title, n.ShortDescription, Mastery(n.Id),
        _exercises[n.Id].Count(e => e.Result is not null),
        _cards[n.Id].Count(), _cards[n.Id].Count(c => c.DueAt <= _now));

    public ProgrammeChapterDto Chapter(Chapter c, int number, bool hasSheet)
    {
        var notions = c.Notions.OrderBy(n => n.Order).Select(Notion).ToList();
        return new ProgrammeChapterDto(
            c.Id, number, c.Title, HomeRules.ChapterMastery(c.Notions.Select(n => n.Id), _mastery),
            notions.Sum(n => n.Exercises), notions.Sum(n => n.Flashcards), notions.Sum(n => n.FlashcardsDue), hasSheet, notions);
    }
}

/// <param name="Status">done, succeeded (with Result) or in progress.</param>
public sealed record ChapterExerciseDto(
    Guid Id, Guid NotionId, string NotionTitle, string Statement, bool Done, bool? Succeeded, int? HintsUsed,
    Guid? ConversationId, DateTime CreatedAt);

/// <param name="Sheet">The course sheet (Markdown), null until written.</param>
/// <param name="Documents">The teacher's course joined to his courses on this chapter.</param>
public sealed record ChapterDetailDto(
    ProgrammeChapterDto Chapter, string Subject, string Level, string? Sheet, IReadOnlyList<ChapterExerciseDto> Exercises,
    IReadOnlyList<FlashcardDto> Flashcards, IReadOnlyList<CourseDocumentDto> Documents);

/// <summary>One chapter: its sheet, the exercises he did and the flashcards of its notions. Null when it does not exist.</summary>
public sealed record GetChapterQuery(Guid UserId, Guid ChapterId) : IRequest<ChapterDetailDto?>;

public class GetChapterQueryHandler : IRequestHandler<GetChapterQuery, ChapterDetailDto?>
{
    private readonly INotionRepository _notions;
    private readonly ILearnerProfileRepository _profiles;
    private readonly IExerciseRepository _exercises;
    private readonly IFlashcardRepository _flashcards;
    private readonly IChapterSheetRepository _sheets;
    private readonly ICourseDocumentRepository _documents;

    public GetChapterQueryHandler(
        INotionRepository notions, ILearnerProfileRepository profiles, IExerciseRepository exercises,
        IFlashcardRepository flashcards, IChapterSheetRepository sheets, ICourseDocumentRepository documents)
    {
        _notions = notions;
        _profiles = profiles;
        _exercises = exercises;
        _flashcards = flashcards;
        _sheets = sheets;
        _documents = documents;
    }

    public async Task<ChapterDetailDto?> Handle(GetChapterQuery request, CancellationToken ct)
    {
        var referential = await _notions.GetReferentialAsync(ct);
        var subject = referential.FirstOrDefault(s => s.Chapters.Any(c => c.Id == request.ChapterId));
        if (subject is null)
            return null;
        var chapter = subject.Chapters.Single(c => c.Id == request.ChapterId);
        chapter.Subject = subject;
        foreach (var n in chapter.Notions)
            n.Chapter = chapter;

        var number = subject.Chapters.Where(c => c.SchoolLevel == chapter.SchoolLevel).OrderBy(c => c.Order).ToList().IndexOf(chapter) + 1;
        var stats = await ProgrammeStats.LoadAsync(request.UserId, _notions, _exercises, _flashcards, ct);
        var sheet = await _sheets.GetAsync(chapter.Id, ct);
        var notionIds = chapter.Notions.Select(n => n.Id).ToList();
        var titles = chapter.Notions.ToDictionary(n => n.Id, n => n.Title);

        var exercises = notionIds.SelectMany(stats.Exercises)
            .OrderByDescending(e => e.CreatedAt)
            .Select(e => new ChapterExerciseDto(
                e.Id, e.NotionId, titles[e.NotionId], e.Statement, e.Result is not null, e.Result?.Succeeded, e.Result?.HintsUsed,
                e.ConversationId, e.CreatedAt))
            .ToList();
        var cards = notionIds.SelectMany(stats.Cards)
            .OrderBy(c => c.DueAt)
            .Select(c => { c.Notion = chapter.Notions.First(n => n.Id == c.NotionId); return FlashcardDto.From(c); })
            .ToList();
        // The teacher's course filed under this chapter, then the one joined to his courses on it.
        var filed = (await _documents.ListFiledAsync(request.UserId, ct)).Where(d => d.ChapterId == request.ChapterId);
        var documents = filed.Concat(await _documents.ListForNotionsAsync(request.UserId, notionIds, ct)).Select(CourseDocumentDto.From).ToList();

        return new ChapterDetailDto(
            stats.Chapter(chapter, number, sheet is not null), subject.Name, TutorPromptBuilder.LevelLabel(chapter.SchoolLevel),
            sheet?.Content, exercises, cards, documents);
    }
}

/// <summary>
/// Writes the course sheet of a chapter with the model, once for every student of that class (or again with
/// <see cref="Rewrite"/>). Returns it, or null when the chapter does not exist.
/// </summary>
public sealed record WriteChapterSheetCommand(Guid ChapterId, bool Rewrite = false) : IRequest<string?>;

public class WriteChapterSheetCommandHandler : IRequestHandler<WriteChapterSheetCommand, string?>
{
    public const int MaxLength = 12_000;

    public const string SystemPrompt =
        "Tu es un professeur qui écrit la fiche de cours d'un chapitre pour ses élèves : claire, juste, conforme au programme " +
        "officiel français de la classe, sans rien au-delà. Réponds uniquement par la fiche, en Markdown : un titre ## par notion, " +
        "puis l'essentiel (définitions, propriétés ou règles, méthode en étapes numérotées), un exemple corrigé court, et une ligne " +
        "« **Piège :** » avec l'erreur la plus fréquente. Formules en LaTeX entre $...$. 700 mots au plus. Pas de tableau large.";

    private readonly INotionRepository _notions;
    private readonly IChapterSheetRepository _sheets;
    private readonly IAiChatService _ai;

    public WriteChapterSheetCommandHandler(INotionRepository notions, IChapterSheetRepository sheets, IAiChatService ai)
    {
        _notions = notions;
        _sheets = sheets;
        _ai = ai;
    }

    public async Task<string?> Handle(WriteChapterSheetCommand request, CancellationToken ct)
    {
        if (!request.Rewrite && await _sheets.GetAsync(request.ChapterId, ct) is { } existing)
            return existing.Content;

        var subject = (await _notions.GetReferentialAsync(ct)).FirstOrDefault(s => s.Chapters.Any(c => c.Id == request.ChapterId));
        if (subject is null)
            return null;
        var chapter = subject.Chapters.Single(c => c.Id == request.ChapterId);

        var prompt = new StringBuilder(
            $"Fiche de cours du chapitre « {chapter.Title} » ({subject.Name}, programme de {TutorPromptBuilder.LevelLabel(chapter.SchoolLevel)}).\nNotions, dans l'ordre :\n");
        foreach (var n in chapter.Notions.OrderBy(n => n.Order))
            prompt.Append($"- {n.Title}{(string.IsNullOrWhiteSpace(n.ShortDescription) ? "" : $" : {n.ShortDescription}")}\n");

        var sb = new StringBuilder();
        await foreach (var chunk in _ai.StreamReplyAsync(
                           new AiChatRequest(SystemPrompt, new[] { new AiChatMessage(AiChatRole.User, prompt.ToString()) }), ct))
            sb.Append(chunk);
        var content = CourseDocumentRules.Keep(sb.ToString().Trim(), MaxLength).Text;
        if (content.Length < 100)
            throw new AiServiceException(AiErrorKind.InvalidResponse);
        return (await _sheets.SaveAsync(chapter.Id, content, ct)).Content;
    }
}
