using Microsoft.EntityFrameworkCore;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;

namespace MonProfAI.Infrastructure.Repositories;

public class StudentChapterRepository : IStudentChapterRepository
{
    private readonly MonProfAIDbContext _context;

    public StudentChapterRepository(MonProfAIDbContext context) => _context = context;

    public async Task<IReadOnlyList<StudentChapter>> ListAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await _context.StudentChapters.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderBy(c => c.Subject).ThenBy(c => c.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<StudentChapter?> GetOwnedAsync(Guid id, Guid userId, CancellationToken cancellationToken = default) =>
        _context.StudentChapters.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, cancellationToken);

    public Task<int> CountAsync(Guid userId, CancellationToken cancellationToken = default) =>
        _context.StudentChapters.CountAsync(c => c.UserId == userId, cancellationToken);

    public async Task AddAsync(StudentChapter chapter, CancellationToken cancellationToken = default)
    {
        _context.StudentChapters.Add(chapter);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, Guid userId, CancellationToken cancellationToken = default)
    {
        var chapter = await _context.StudentChapters.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, cancellationToken);
        if (chapter is null)
            return false;
        // The provider cascades in the database; the in-memory one used by the tests needs it done by hand.
        _context.CourseDocuments.RemoveRange(_context.CourseDocuments.Where(d => d.StudentChapterId == id));
        _context.StudentChapters.Remove(chapter);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
