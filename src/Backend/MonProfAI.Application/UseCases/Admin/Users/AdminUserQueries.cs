using MediatR;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;

namespace MonProfAI.Application.UseCases.Admin.Users;

/// <param name="Level">« 2nde », once the student filled in his questionnaire.</param>
/// <param name="LastActivity">His last message to Paul.</param>
/// <param name="Messages30">Messages he sent over the last 30 days.</param>
/// <param name="Cost30">What the AI cost for him over the last 30 days, in dollars.</param>
public sealed record AdminUserRowDto(
    Guid Id,
    string FullName,
    string Email,
    string Role,
    bool IsActive,
    DateTime CreatedAt,
    string? Level,
    DateTime? LastActivity,
    int Messages30,
    decimal Cost30);

public sealed record AdminUserPageDto(IReadOnlyList<AdminUserRowDto> Users, int Total, int Page, int PageSize);

public sealed record AdminLinkedUserDto(Guid Id, string FullName, string Email);

public sealed record AdminConversationDto(Guid Id, string Title, string Mode, DateTime UpdatedAt, int Messages);

public sealed record AdminAuditDto(
    Guid Id, DateTime CreatedAt, string AdminEmail, string Action, Guid? TargetUserId, string? TargetEmail, string? Details);

/// <param name="Subjects">The subjects he chose in his questionnaire.</param>
/// <param name="Parents">Who follows him (a student); <paramref name="Children"/>: whom he follows (a parent).</param>
/// <param name="Conversations">His latest courses and chats: titles only, never what was said.</param>
public sealed record AdminUserDetailDto(
    Guid Id,
    string FullName,
    string Email,
    string Role,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    DateTime? SessionsRevokedAt,
    string? Level,
    bool OnboardingCompleted,
    IReadOnlyList<string> Subjects,
    IReadOnlyList<AdminLinkedUserDto> Parents,
    IReadOnlyList<AdminLinkedUserDto> Children,
    DateTime? LastActivity,
    int ConversationCount,
    int MessageCount,
    int Messages30,
    int ExerciseCount,
    int FlashcardCount,
    decimal Cost30,
    decimal CostTotal,
    IReadOnlyList<AdminConversationDto> Conversations,
    IReadOnlyList<AdminAuditDto> Journal);

public sealed record ListAdminUsersQuery(string? Search, string? Role, string? Status, int Page = 1, int PageSize = 25)
    : IRequest<AdminUserPageDto>;

public sealed record GetAdminUserQuery(Guid UserId) : IRequest<AdminUserDetailDto?>;

public sealed record ListAdminJournalQuery(int Take = 100) : IRequest<IReadOnlyList<AdminAuditDto>>;

public class AdminUserQueryHandler(IAdminUserRepository users) :
    IRequestHandler<ListAdminUsersQuery, AdminUserPageDto>,
    IRequestHandler<GetAdminUserQuery, AdminUserDetailDto?>,
    IRequestHandler<ListAdminJournalQuery, IReadOnlyList<AdminAuditDto>>
{
    public const int MaxPageSize = 100;

    public Task<AdminUserPageDto> Handle(ListAdminUsersQuery request, CancellationToken ct)
    {
        UserRole? role = Enum.TryParse<UserRole>(request.Role, ignoreCase: true, out var r) ? r : null;
        bool? active = request.Status?.ToLowerInvariant() switch
        {
            "active" => true,
            "inactive" => false,
            _ => null,
        };
        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        return users.ListAsync(
            search, role, active, Math.Max(1, request.Page), Math.Clamp(request.PageSize, 1, MaxPageSize),
            DateTime.UtcNow.AddDays(-30), ct);
    }

    public Task<AdminUserDetailDto?> Handle(GetAdminUserQuery request, CancellationToken ct) =>
        users.GetDetailAsync(request.UserId, DateTime.UtcNow.AddDays(-30), ct);

    public async Task<IReadOnlyList<AdminAuditDto>> Handle(ListAdminJournalQuery request, CancellationToken ct) =>
        (await users.ListAuditAsync(null, Math.Clamp(request.Take, 1, 500), ct)).Select(ToDto).ToList();

    public static AdminAuditDto ToDto(AdminAuditEntry e) =>
        new(e.Id, e.CreatedAt, e.AdminEmail, e.Action, e.TargetUserId, e.TargetEmail, e.Details);
}
