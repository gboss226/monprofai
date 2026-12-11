using FluentValidation;

namespace MonProfAI.Application.UseCases.Auth;

public class RegisterUserCommandValidator : AbstractValidator<RegisterUserCommand>
{
    public RegisterUserCommandValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("L'email est requis")
            .EmailAddress().WithMessage("L'email n'est pas valide");

        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Le nom complet est requis")
            .MinimumLength(2).WithMessage("Le nom doit contenir au moins 2 caractères");

        // The other roles are never given at registration.
        RuleFor(x => x.Role)
            .Must(r => r is RegisterUserCommand.Student or RegisterUserCommand.Parent)
            .WithMessage("Choisis « Je suis un élève » ou « Je suis un parent »");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Le mot de passe est requis")
            .MinimumLength(8).WithMessage("Le mot de passe doit contenir au moins 8 caractères")
            .Matches("[A-Z]").WithMessage("Le mot de passe doit contenir au moins une majuscule")
            .Matches("[a-z]").WithMessage("Le mot de passe doit contenir au moins une minuscule")
            .Matches("[0-9]").WithMessage("Le mot de passe doit contenir au moins un chiffre");
    }
}
