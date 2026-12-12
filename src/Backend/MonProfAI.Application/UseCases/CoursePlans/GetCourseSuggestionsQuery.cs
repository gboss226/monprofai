using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Application.UseCases.Course;
using MonProfAI.Application.UseCases.Programme;
using MonProfAI.Application.UseCases.StudyPlans;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.CoursePlans;

/// <summary>An idea shown when the course has no plan yet: a click sends <see cref="Message"/> to Paul.</summary>
/// <param name="Kind">revoir (fragile notion), plan (next session of the study plan), flashcards (cards due) or nouvelle.</param>
public sealed record CourseSuggestionDto(string Kind, string Label, string Detail, string Message);

/// <summary>Three ideas from the student's progression, to start a course when he does not know what to do.</summary>
public sealed record GetCourseSuggestionsQuery(Guid UserId) : IRequest<IReadOnlyList<CourseSuggestionDto>>;

public class GetCourseSuggestionsQueryHandler : IRequestHandler<GetCourseSuggestionsQuery, IReadOnlyList<CourseSuggestionDto>>
{
    public const int Count = 3;

    private readonly INotionRepository _notions;
    private readonly ILearnerProfileRepository _profiles;
    private readonly IFlashcardRepository _flashcards;
    private readonly IStudyPlanRepository _studyPlans;

    public GetCourseSuggestionsQueryHandler(
        INotionRepository notions, ILearnerProfileRepository profiles, IFlashcardRepository flashcards, IStudyPlanRepository studyPlans)
    {
        _notions = notions;
        _profiles = profiles;
        _flashcards = flashcards;
        _studyPlans = studyPlans;
    }

    public async Task<IReadOnlyList<CourseSuggestionDto>> Handle(GetCourseSuggestionsQuery request, CancellationToken cancellationToken)
    {
        var profile = await _profiles.GetByUserIdAsync(request.UserId);
        var level = profile is { OnboardingCompleted: true } ? profile.SchoolLevel : (SchoolLevel?)null;
        var masteries = (await _notions.GetAllMasteriesAsync(request.UserId, cancellationToken)).ToDictionary(m => m.NotionId, m => m.MasteryScore);
        // His subjects only (onboarding questionnaire); his class is chosen by the recommender.
        var notions = StudentScope.From(profile).Notions(await _notions.GetReferentialAsync(cancellationToken));

        var suggestions = new List<CourseSuggestionDto>();
        var used = new HashSet<Guid>();

        // The next session of his study plan, if he has one.
        if (await _studyPlans.GetLatestPlanAsync(request.UserId, cancellationToken) is { } studyPlan
            && GetStudyPlanQueryHandler.ToDto(studyPlan, masteries).Next is { } next
            && studyPlan.Items.FirstOrDefault(i => i.Id == next.Id) is { } item
            && notions.FirstOrDefault(n => n.Id == item.NotionId) is { } planned)
        {
            used.Add(planned.Id);
            suggestions.Add(new("plan", $"Continuer mon plan : {planned.Title}", "Prochaine séance de ton plan de révision",
                $"Je veux travailler « {planned.Title} » (la prochaine séance de mon plan)."));
        }

        // Flashcards due today.
        var due = (await _flashcards.ListAsync(request.UserId, null, cancellationToken)).Where(c => c.DueAt <= DateTime.UtcNow).ToList();
        if (due.Count > 0)
        {
            var notion = due.GroupBy(c => c.NotionId).OrderByDescending(g => g.Count()).First();
            var title = notions.FirstOrDefault(n => n.Id == notion.Key)?.Title ?? "mes notions";
            suggestions.Add(new("flashcards", $"Réviser mes flashcards : {title}", $"{due.Count} carte(s) à revoir aujourd'hui",
                $"Je veux réviser « {title} » : j'ai des flashcards à revoir."));
            used.Add(notion.Key);
        }

        // Then the recommender: fragile prerequisites, notions being learned, new ones.
        foreach (var s in CourseRecommender.Suggest(level, notions, masteries, Count + used.Count))
        {
            if (suggestions.Count >= Count)
                break;
            if (!used.Add(s.Notion.Id))
                continue;
            var fragile = s.Mastery is { } m && m < CourseRecommender.Mastered;
            suggestions.Add(new(fragile ? "revoir" : "nouvelle",
                fragile ? $"Revoir : {s.Notion.Title}" : $"Découvrir : {s.Notion.Title}",
                s.Reason,
                $"Je veux travailler « {s.Notion.Title} »."));
        }

        return suggestions.Take(Count).ToList();
    }
}
