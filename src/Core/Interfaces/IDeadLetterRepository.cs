using Core.Entities;

namespace Core.Interfaces;

public interface IDeadLetterRepository
{
    Task AddAsync(DeadLetterEvent deadLetterEvent, CancellationToken cancellationToken = default);
    Task<List<DeadLetterEvent>> GetAllAsync(int limit = 100, CancellationToken cancellationToken = default);
    Task<List<DeadLetterEvent>> GetByTaskIdAsync(Guid taskId, CancellationToken cancellationToken = default);
    Task<DeadLetterEvent?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
