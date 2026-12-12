using System.Net.Mail;
using System.Security.Cryptography;
using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Admin.Users;

/// <summary>An action the admin may not do, with a French message for the page.</summary>
public sealed class AdminUserException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <param name="AdminId">The administrator who acts: kept in the journal, and never the target of a deletion.</param>
public sealed record UpdateAdminUserCommand(Guid AdminId, Guid UserId, string? FullName, string? Email) : IRequest<bool>;

/// <param name="Password">The new password; null to let the server choose a temporary one.</param>
public sealed record ResetUserPasswordCommand(Guid AdminId, Guid UserId, string? Password) : IRequest<string?>;

public sealed record SetUserActiveCommand(Guid AdminId, Guid UserId, bool Active) : IRequest<bool>;

public sealed record RevokeUserSessionsCommand(Guid AdminId, Guid UserId) : IRequest<bool>;

public sealed record DeleteAdminUserCommand(Guid AdminId, Guid UserId) : IRequest<bool>;

/// <param name="Role">Student or Parent: an admin is never created from the page.</param>
public sealed record CreateAdminUserCommand(Guid AdminId, string Email, string FullName, string Role, string? Password)
    : IRequest<CreatedUserDto>;

/// <param name="Password">Shown once to the admin, to give to the person.</param>
public sealed record CreatedUserDto(Guid Id, string Password);

/// <summary>
/// The admin's actions on accounts. Each one is written in the journal; those that change how one signs in (password,
/// deactivation, deletion) also close the account's open sessions. The admin can neither deactivate nor delete
/// himself, so that there is always an admin to manage the app.
/// </summary>
public class AdminUserCommandHandler(IAdminUserRepository users, IAuthService auth, IRevokedAccounts revoked) :
    IRequestHandler<UpdateAdminUserCommand, bool>,
    IRequestHandler<ResetUserPasswordCommand, string?>,
    IRequestHandler<SetUserActiveCommand, bool>,
    IRequestHandler<RevokeUserSessionsCommand, bool>,
    IRequestHandler<DeleteAdminUserCommand, bool>,
    IRequestHandler<CreateAdminUserCommand, CreatedUserDto>
{
    public const int MinPasswordLength = 8;

    public async Task<bool> Handle(UpdateAdminUserCommand request, CancellationToken ct)
    {
        if (await users.GetAsync(request.UserId, ct) is not { } user)
            return false;

        var changes = new List<string>();
        if (request.FullName is not null)
        {
            var name = request.FullName.Trim();
            if (name.Length is 0 or > 256)
                throw new AdminUserException("InvalidName", "Le nom doit faire entre 1 et 256 caractères.");
            if (name != user.FullName)
            {
                changes.Add($"nom : {user.FullName} → {name}");
                user.FullName = name;
            }
        }
        if (request.Email is not null)
        {
            var email = NormalizeEmail(request.Email);
            if (!string.Equals(email, user.Email, StringComparison.OrdinalIgnoreCase))
            {
                if (await users.EmailTakenAsync(email, user.Id, ct))
                    throw new AdminUserException("EmailTaken", "Un autre compte utilise déjà cet email.");
                changes.Add($"email : {user.Email} → {email}");
                user.Email = email;
            }
        }
        if (changes.Count == 0)
            return true;

        user.UpdatedAt = DateTime.UtcNow;
        await Journal(request.AdminId, AdminActions.Update, user, string.Join(" ; ", changes), ct);
        await users.SaveAsync(ct);
        return true;
    }

    public async Task<string?> Handle(ResetUserPasswordCommand request, CancellationToken ct)
    {
        if (await users.GetAsync(request.UserId, ct) is not { } user)
            return null;

        var password = request.Password ?? TemporaryPassword();
        if (password.Length < MinPasswordLength)
            throw new AdminUserException("WeakPassword", $"Le mot de passe doit faire au moins {MinPasswordLength} caractères.");

        user.PasswordHash = auth.HashPassword(password);
        user.UpdatedAt = DateTime.UtcNow;
        user.SessionsRevokedAt = DateTime.UtcNow;
        await Journal(request.AdminId, AdminActions.ResetPassword, user,
            request.Password is null ? "mot de passe provisoire généré" : "mot de passe choisi par l’admin", ct);
        await users.SaveAsync(ct);
        return password;
    }

    public async Task<bool> Handle(SetUserActiveCommand request, CancellationToken ct)
    {
        if (await users.GetAsync(request.UserId, ct) is not { } user)
            return false;
        if (user.IsActive == request.Active)
            return true;
        if (!request.Active)
            RefuseIfSelf(request.AdminId, user, "désactiver");

        user.IsActive = request.Active;
        user.UpdatedAt = DateTime.UtcNow;
        if (!request.Active)
            user.SessionsRevokedAt = DateTime.UtcNow;
        await Journal(request.AdminId, request.Active ? AdminActions.Activate : AdminActions.Deactivate, user, null, ct);
        await users.SaveAsync(ct);
        return true;
    }

    public async Task<bool> Handle(RevokeUserSessionsCommand request, CancellationToken ct)
    {
        if (await users.GetAsync(request.UserId, ct) is not { } user)
            return false;
        user.SessionsRevokedAt = DateTime.UtcNow;
        await Journal(request.AdminId, AdminActions.RevokeSessions, user, null, ct);
        await users.SaveAsync(ct);
        return true;
    }

    public async Task<bool> Handle(DeleteAdminUserCommand request, CancellationToken ct)
    {
        if (await users.GetAsync(request.UserId, ct) is not { } user)
            return false;
        RefuseIfSelf(request.AdminId, user, "supprimer");

        await Journal(request.AdminId, AdminActions.Delete, user, $"{user.FullName} ({RoleLabel(user.Role)})", ct);
        await users.DeleteAsync(user, ct);
        revoked.Add(user.Id);
        return true;
    }

    public async Task<CreatedUserDto> Handle(CreateAdminUserCommand request, CancellationToken ct)
    {
        var role = request.Role?.Trim().ToLowerInvariant() switch
        {
            "student" => UserRole.Student,
            "parent" => UserRole.Parent,
            _ => throw new AdminUserException("InvalidRole", "On ne crée ici que des comptes élève ou parent."),
        };
        var name = request.FullName?.Trim() ?? "";
        if (name.Length is 0 or > 256)
            throw new AdminUserException("InvalidName", "Le nom doit faire entre 1 et 256 caractères.");
        var email = NormalizeEmail(request.Email ?? "");
        if (await users.EmailTakenAsync(email, null, ct))
            throw new AdminUserException("EmailTaken", "Un compte utilise déjà cet email.");
        var password = request.Password ?? TemporaryPassword();
        if (password.Length < MinPasswordLength)
            throw new AdminUserException("WeakPassword", $"Le mot de passe doit faire au moins {MinPasswordLength} caractères.");

        var now = DateTime.UtcNow;
        var user = new User
        {
            Id = Guid.NewGuid(), Email = email, FullName = name, Role = role, IsActive = true, CreatedAt = now,
            PasswordHash = auth.HashPassword(password),
        };
        // Like at sign-up: a student gets an empty profile, and fills in the questionnaire when he first signs in.
        var profile = role == UserRole.Student
            ? new Domain.Entities.LearnerProfile { Id = Guid.NewGuid(), UserId = user.Id, OnboardingCompleted = false, CreatedAt = now, UpdatedAt = now }
            : null;
        await users.AddAsync(user, profile, ct);
        await Journal(request.AdminId, AdminActions.Create, user, RoleLabel(role), ct);
        await users.SaveAsync(ct);
        return new CreatedUserDto(user.Id, password);
    }

    /// <summary>The one acting is an active admin: refusing him his own account always leaves one admin.</summary>
    private static void RefuseIfSelf(Guid adminId, User user, string verb)
    {
        if (user.Id == adminId)
            throw new AdminUserException("Self", $"Tu ne peux pas {verb} ton propre compte.");
    }

    private async Task Journal(Guid adminId, string action, User target, string? details, CancellationToken ct)
    {
        var admin = await users.GetAsync(adminId, ct);
        await users.AddAuditAsync(new AdminAuditEntry
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            AdminId = adminId,
            AdminEmail = admin?.Email ?? "?",
            Action = action,
            TargetUserId = target.Id,
            TargetEmail = target.Email,
            Details = details,
        }, ct);
    }

    private static string NormalizeEmail(string email)
    {
        var trimmed = email.Trim().ToLowerInvariant();
        if (trimmed.Length > 256 || !MailAddress.TryCreate(trimmed, out var parsed) || parsed.Address != trimmed)
            throw new AdminUserException("InvalidEmail", "Cet email n’est pas valide.");
        return trimmed;
    }

    public static string RoleLabel(UserRole role) => role switch
    {
        UserRole.Student => "élève",
        UserRole.Parent => "parent",
        UserRole.Admin => "admin",
        UserRole.Teacher => "professeur",
        _ => role.ToString(),
    };

    /// <summary>12 characters easy to read out (no 0/O, 1/l/I), with at least one digit.</summary>
    public static string TemporaryPassword()
    {
        const string letters = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKMNPQRSTUVWXYZ";
        const string digits = "23456789";
        var chars = new char[12];
        for (var i = 0; i < chars.Length; i++)
            chars[i] = i % 4 == 3 ? digits[RandomNumberGenerator.GetInt32(digits.Length)] : letters[RandomNumberGenerator.GetInt32(letters.Length)];
        return new string(chars);
    }
}
