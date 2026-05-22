using Core.Entities;
using Core.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

public class DeadLetterRepository : IDeadLetterRepository
{
    private readonly AppDbContext _context;

    public DeadLetterRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(DeadLetterEvent deadLetterEvent, CancellationToken cancellationToken = default)
    {
        await _context.DeadLetterQueue.AddAsync(deadLetterEvent, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<DeadLetterEvent>> GetAllAsync(int limit = 100, CancellationToken cancellationToken = default)
    {
        return await _context.DeadLetterQueue
            .OrderByDescending(d => d.FailedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<DeadLetterEvent>> GetByTaskIdAsync(Guid taskId, CancellationToken cancellationToken = default)
    {
        return await _context.DeadLetterQueue
            .Where(d => d.TaskId == taskId)
            .OrderByDescending(d => d.FailedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<DeadLetterEvent?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.DeadLetterQueue
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken);
    }
}
