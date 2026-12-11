namespace MonProfAI.Domain.Entities;

/// <summary>A parent follows a student. Only made with a code the student gave (<see cref="ParentInvite"/>).</summary>
public class ParentLink
{
    public Guid Id { get; set; }

    public Guid ParentId { get; set; }
    public User Parent { get; set; } = null!;

    public Guid ChildId { get; set; }
    public User Child { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
}

/// <summary>The code a student gives to a parent (« K7Q-29F »): used once, for a limited time, one at a time.</summary>
public class ParentInvite
{
    public Guid Id { get; set; }

    public Guid ChildId { get; set; }
    public User Child { get; set; } = null!;

    /// <summary>Without its dash: « K7Q29F ».</summary>
    public string Code { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
}
