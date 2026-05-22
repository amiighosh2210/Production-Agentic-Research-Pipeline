using Core.Entities;
using Core.Enums;

namespace Core.Interfaces;

public interface ITaskRepository
{
    Task<ResearchTask?> GetByIdAsync(Guid taskId);
    Task<ResearchTask> CreateAsync(ResearchTask task);
    Task UpdateStatusAsync(Guid taskId, ResearchTaskStatus status);
    Task<List<ResearchTask>> GetAllAsync();
}
