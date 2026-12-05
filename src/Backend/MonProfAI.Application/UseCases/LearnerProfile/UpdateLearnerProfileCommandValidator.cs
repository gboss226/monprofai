using FluentValidation;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.LearnerProfile;

public class UpdateLearnerProfileCommandValidator : AbstractValidator<UpdateLearnerProfileCommand>
{
    public UpdateLearnerProfileCommandValidator()
    {
        RuleFor(x => x.SchoolLevel)
            .Must(BeDefined<SchoolLevel>).WithMessage("La classe n'est pas valide");

        RuleFor(x => x.Goal)
            .Must(BeDefined<LearningGoal>).WithMessage("L'objectif n'est pas valide");

        RuleFor(x => x.PreferredLearningStyle)
            .Must(BeDefined<LearningStyle>).WithMessage("La façon d'apprendre n'est pas valide");

        RuleFor(x => x.StrugglingSubjects)
            .NotNull().WithMessage("La liste des matières est requise")
            .Must(subjects => subjects == null || subjects.All(SchoolSubjects.All.Contains))
                .WithMessage("Une des matières n'est pas valide")
            .Must(subjects => subjects == null || subjects.Distinct().Count() == subjects.Count)
                .WithMessage("Une matière est en double");

        // The answers must fit the class (checked once the class and the goal are known).
        RuleFor(x => x)
            .Must(x => LearningGoals.Fits(Enum.Parse<LearningGoal>(x.Goal), Enum.Parse<SchoolLevel>(x.SchoolLevel)))
                .WithName("Goal").WithMessage(x => x.Goal == nameof(LearningGoal.Brevet)
                    ? "Le brevet se prépare en 4ème et en 3ème"
                    : "Le bac se prépare au lycée")
                .When(x => BeDefined<SchoolLevel>(x.SchoolLevel) && BeDefined<LearningGoal>(x.Goal));

        RuleFor(x => x)
            .Must(x => x.StrugglingSubjects.Where(SchoolSubjects.All.Contains).All(SchoolSubjects.ForLevel(Enum.Parse<SchoolLevel>(x.SchoolLevel)).Contains))
                .WithName("StrugglingSubjects").WithMessage("La technologie n'est enseignée qu'au collège")
                .When(x => BeDefined<SchoolLevel>(x.SchoolLevel) && x.StrugglingSubjects != null);
    }

    // Accepts only the exact enum member name ("Bac"), not numeric strings ("1") or arbitrary casing.
    private static bool BeDefined<TEnum>(string? value) where TEnum : struct, Enum
        => !string.IsNullOrEmpty(value) && Enum.GetNames<TEnum>().Contains(value);
}
