namespace MonProfAI.Domain.Entities;

public class User
{
    public Guid Id { get; set; }
    public string Email { get; set; } = null!;
    public string FullName { get; set; } = null!;
    public string PasswordHash { get; set; } = null!;
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    /// <summary>
    /// Sessions opened before this time no longer work (password changed by the admin, account deactivated, « déconnecter
    /// partout »). Null: none was ever revoked.
    /// </summary>
    public DateTime? SessionsRevokedAt { get; set; }
}

public enum UserRole
{
    Student = 0,
    Teacher = 1,
    Admin = 2,
    /// <summary>Follows students (see <see cref="ParentLink"/>); has no learner profile.</summary>
    Parent = 3
}
