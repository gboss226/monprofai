using MediatR;

namespace MonProfAI.Application.UseCases.Auth;

public class RegisterUserCommand : IRequest<RegisterUserResponse>
{
    public string Email { get; set; } = null!;
    public string FullName { get; set; } = null!;
    public string Password { get; set; } = null!;

    /// <summary>« Je suis un élève / un parent » : <see cref="Student"/> or <see cref="Parent"/>, no other role.</summary>
    public string Role { get; set; } = Student;

    public const string Student = "Student";
    public const string Parent = "Parent";
}

public class RegisterUserResponse
{
    public Guid UserId { get; set; }
    public string Email { get; set; } = null!;
}
