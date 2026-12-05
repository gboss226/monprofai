using Microsoft.EntityFrameworkCore;
using MonProfAI.Application.Interfaces;
using MonProfAI.Domain.Entities;
using MonProfAI.Infrastructure.Data;

namespace MonProfAI.Infrastructure.Repositories;

public class FlashcardRepository : IFlashcardRepository
{
    private readonly MonProfAIDbContext _context;

    public FlashcardRepository(MonProfAIDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<Flashcard>> ListAsync(Guid userId, Guid? notionId, CancellationToken cancellationToken = default)
    {
        return await _context.Flashcards
            .AsNoTracking()
            .Include(f => f.Notion)
            .Where(f => f.UserId == userId && (notionId == null || f.NotionId == notionId))
            .OrderBy(f => f.Notion.Title).ThenBy(f => f.Order)
            .ToListAsync(cancellationToken);
    }

    public async Task ReplaceDeckAsync(Guid userId, Guid notionId, IReadOnlyList<Flashcard> cards, CancellationToken cancellationToken = default)
    {
        var old = await _context.Flashcards.Where(f => f.UserId == userId && f.NotionId == notionId).ToListAsync(cancellationToken);
        _context.Flashcards.RemoveRange(old);
        _context.Flashcards.AddRange(cards);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public Task<Flashcard?> GetOwnedAsync(Guid cardId, Guid userId, CancellationToken cancellationToken = default) =>
        _context.Flashcards.FirstOrDefaultAsync(f => f.Id == cardId && f.UserId == userId, cancellationToken);

    public Task SaveAsync(CancellationToken cancellationToken = default) => _context.SaveChangesAsync(cancellationToken);
}
