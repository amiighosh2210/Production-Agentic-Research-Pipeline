using Core.Entities;

namespace Core.Interfaces;

public interface IOutboxRepository
{
    Task<OutboxEvent> CreateAsync(OutboxEvent outboxEvent);
    Task<List<OutboxEvent>> GetUnprocessedAsync(int limit = 100);
    Task MarkAsProcessedAsync(Guid eventId);
}
