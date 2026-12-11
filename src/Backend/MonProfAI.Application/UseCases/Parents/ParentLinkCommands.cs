using System.Security.Cryptography;
using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Parents;

/// <summary>The code a student gives to a parent. Pure and tested.</summary>
public static class InviteCodes
{
    public static readonly TimeSpan Validity = TimeSpan.FromHours(48);
    public const int Length = 6;

    /// <summary>No 0/O, 1/I/L: they are read for one another when the code is copied by hand.</summary>
    public const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public static string Generate() => RandomNumberGenerator.GetString(Alphabet, Length);

    /// <summary>« K7Q29F » → « K7Q-29F ».</summary>
    public static string Format(string code) => $"{code[..3]}-{code[3..]}";

    /// <summary>What a parent typed (« k7q 29f ») as it is stored; null when it cannot be a code.</summary>
    public static string? Normalize(string? typed)
    {
        var code = new string((typed ?? "").Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
        return code.Length == Length && code.All(Alphabet.Contains) ? code : null;
    }
}

/// <summary>Something a parent or a student may not do, with the message to show.</summary>
public sealed class ParentLinkException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

// ---------- The student's side ----------

public sealed record InviteDto(string Code, DateTime ExpiresAt);

public sealed record FollowerDto(Guid ParentId, string Name, DateTime Since);

/// <param name="Invite">The code still valid, if any.</param>
public sealed record MyParentsDto(IReadOnlyList<FollowerDto> Parents, InviteDto? Invite);

/// <summary>Who follows me, and my code.</summary>
public sealed record GetMyParentsQuery(Guid UserId) : IRequest<MyParentsDto>;

public class GetMyParentsQueryHandler(IParentLinkRepository links) : IRequestHandler<GetMyParentsQuery, MyParentsDto>
{
    public async Task<MyParentsDto> Handle(GetMyParentsQuery request, CancellationToken ct)
    {
        var parents = await links.ListParentsAsync(request.UserId, ct);
        var invite = await links.GetInviteAsync(request.UserId, ct);
        return new MyParentsDto(
            parents.Select(l => new FollowerDto(l.ParentId, l.Parent.FullName, l.CreatedAt)).ToList(),
            invite is not null && invite.ExpiresAt > DateTime.UtcNow ? new InviteDto(InviteCodes.Format(invite.Code), invite.ExpiresAt) : null);
    }
}

/// <summary>« Inviter un parent » : a new code, which replaces the previous one.</summary>
public sealed record CreateInviteCommand(Guid UserId) : IRequest<InviteDto>;

public class CreateInviteCommandHandler(IParentLinkRepository links, IUserRepository users) : IRequestHandler<CreateInviteCommand, InviteDto>
{
    private const int Tries = 5;

    public async Task<InviteDto> Handle(CreateInviteCommand request, CancellationToken ct)
    {
        if (await users.GetByIdAsync(request.UserId) is not { Role: UserRole.Student })
            throw new ParentLinkException("NotAStudent", "Seul un élève peut inviter un parent.");

        for (var i = 0; i < Tries; i++)
        {
            var now = DateTime.UtcNow;
            var invite = new ParentInvite
            {
                ChildId = request.UserId, Code = InviteCodes.Generate(), CreatedAt = now, ExpiresAt = now + InviteCodes.Validity,
            };
            if (await links.TryReplaceInviteAsync(invite, ct))
                return new InviteDto(InviteCodes.Format(invite.Code), invite.ExpiresAt);
        }
        throw new ParentLinkException("TryAgain", "Le code n'a pas pu être créé. Réessaie.");
    }
}

public sealed record CancelInviteCommand(Guid UserId) : IRequest;

public class CancelInviteCommandHandler(IParentLinkRepository links) : IRequestHandler<CancelInviteCommand>
{
    public Task Handle(CancelInviteCommand request, CancellationToken ct) => links.DeleteInviteAsync(request.UserId, ct);
}

// ---------- The parent's side ----------

/// <summary>The parent typed the code: he follows the student from now on. Returns the child's id.</summary>
public sealed record AddChildCommand(Guid ParentId, string? Code) : IRequest<Guid>;

public class AddChildCommandHandler(IParentLinkRepository links, IUserRepository users) : IRequestHandler<AddChildCommand, Guid>
{
    public async Task<Guid> Handle(AddChildCommand request, CancellationToken ct)
    {
        if (await users.GetByIdAsync(request.ParentId) is not { Role: UserRole.Parent })
            throw new ParentLinkException("NotAParent", "Il faut un compte parent pour suivre un enfant.");

        // Unknown, used and expired codes get the same answer: nothing is said about which codes exist.
        var now = DateTime.UtcNow;
        if (InviteCodes.Normalize(request.Code) is not { } code
            || await links.FindInviteAsync(code, ct) is not { } invite
            || invite.ExpiresAt <= now
            || !await links.RedeemAsync(invite, request.ParentId, now, ct))
            throw new ParentLinkException("InvalidCode", "Ce code n'est pas valable ou a expiré. Demande un nouveau code à ton enfant.");
        return invite.ChildId;
    }
}

/// <summary>Ends the link, asked by the parent or by the student. False when there was none.</summary>
public sealed record UnlinkCommand(Guid ParentId, Guid ChildId) : IRequest<bool>;

public class UnlinkCommandHandler(IParentLinkRepository links) : IRequestHandler<UnlinkCommand, bool>
{
    public Task<bool> Handle(UnlinkCommand request, CancellationToken ct) => links.UnlinkAsync(request.ParentId, request.ChildId, ct);
}
