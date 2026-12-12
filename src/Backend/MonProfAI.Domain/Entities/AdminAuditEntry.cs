namespace MonProfAI.Domain.Entities;

/// <summary>
/// One action of an administrator on an account (password reset, deactivation, deletion…), kept so that it can be
/// checked later. The emails are copied: the entry stays readable once the account is deleted. Never a password.
/// </summary>
public class AdminAuditEntry
{
    public Guid Id { get; set; }
    public DateTime CreatedAt { get; set; }

    public Guid AdminId { get; set; }
    public string AdminEmail { get; set; } = null!;

    /// <summary>See <see cref="AdminActions"/>.</summary>
    public string Action { get; set; } = null!;

    public Guid? TargetUserId { get; set; }
    public string? TargetEmail { get; set; }

    /// <summary>What changed, in French, for the journal (« email : a@x.fr → b@x.fr »).</summary>
    public string? Details { get; set; }
}

public static class AdminActions
{
    public const string Create = "create";
    public const string Update = "update";
    public const string ResetPassword = "reset-password";
    public const string Deactivate = "deactivate";
    public const string Activate = "activate";
    public const string RevokeSessions = "revoke-sessions";
    public const string Delete = "delete";
}
