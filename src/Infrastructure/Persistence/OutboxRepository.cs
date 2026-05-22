using Core.Entities;
using Core.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

public class OutboxRepository : IOutboxRepository
{
    private readonly AppDbContext _context;

    public OutboxRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<OutboxEvent> CreateAsync(OutboxEvent outboxEvent)
    {
        outboxEvent.EventId = Guid.NewGuid();
        outboxEvent.CreatedAt = DateTime.UtcNow;
        outboxEvent.Processed = false;

        await _context.OutboxEvents.AddAsync(outboxEvent);
        await _context.SaveChangesAsync();

        return outboxEvent;
    }

    public async Task<List<OutboxEvent>> GetUnprocessedAsync(int limit = 100)
    {
        return await _context.OutboxEvents
            .Where(e => !e.Processed)
            .OrderBy(e => e.CreatedAt)
            .Take(limit)
            .ToListAsync();
    }

    public async Task MarkAsProcessedAsync(Guid eventId)
    {
        var outboxEvent = await _context.OutboxEvents.FindAsync(eventId);
        if (outboxEvent != null)
        {
            outboxEvent.Processed = true;
            outboxEvent.ProcessedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }
    }
}
