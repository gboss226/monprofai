using Microsoft.EntityFrameworkCore;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;

namespace MonProfAI.Infrastructure.Repositories;

public class CourseDocumentRepository : ICourseDocumentRepository
{
    private readonly MonProfAIDbContext _context;

    public CourseDocumentRepository(MonProfAIDbContext context) => _context = context;

    public async Task AddAsync(CourseDocument document, CancellationToken cancellationToken = default)
    {
        _context.CourseDocuments.Add(document);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CourseDocument>> GetOwnedAsync(
        Guid userId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default) =>
        await _context.CourseDocuments.Where(d => d.UserId == userId && ids.Contains(d.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CourseDocument>> ListForConversationAsync(Guid conversationId, CancellationToken cancellationToken = default) =>
        await _context.CourseDocuments.AsNoTracking()
            .Where(d => d.ConversationId == conversationId)
            .OrderBy(d => d.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task SaveAsync(CancellationToken cancellationToken = default) => _context.SaveChangesAsync(cancellationToken);

    public async Task<bool> DeleteAsync(Guid id, Guid userId, CancellationToken cancellationToken = default)
    {
        var document = await _context.CourseDocuments.SingleOrDefaultAsync(d => d.Id == id && d.UserId == userId, cancellationToken);
        if (document is null)
            return false;
        _context.CourseDocuments.Remove(document);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<CourseDocument>> ListForNotionsAsync(
        Guid userId, IReadOnlyCollection<Guid> notionIds, CancellationToken cancellationToken = default) =>
        await _context.CourseDocuments.AsNoTracking()
            .Where(d => d.UserId == userId && d.Conversation != null && d.Conversation.NotionId != null
                        && notionIds.Contains(d.Conversation.NotionId.Value))
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CourseDocument>> ListFiledAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await _context.CourseDocuments.AsNoTracking()
            .Where(d => d.UserId == userId && (d.ChapterId != null || d.StudentChapterId != null))
            .OrderBy(d => d.CreatedAt)
            .ToListAsync(cancellationToken);
}
