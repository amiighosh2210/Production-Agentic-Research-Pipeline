using Core.Entities;
using Core.Enums;

namespace Core.Interfaces;

public interface ISubtaskRepository
{
    Task<Subtask?> GetByIdAsync(Guid subtaskId);
    Task<List<Subtask>> GetByTaskIdAsync(Guid taskId);
    Task<Subtask> CreateAsync(Subtask subtask);
    Task UpdateStatusAsync(Guid subtaskId, SubtaskStatus status);
    Task UpdateResultAsync(Guid subtaskId, string result);
    Task<List<Subtask>> GetPendingSubtasksAsync();
    Task<List<Subtask>> GetDependenciesAsync(Guid subtaskId);
    Task IncrementRetryCountAsync(Guid subtaskId);
    Task AddDependencyAsync(Guid subtaskId, Guid dependsOnSubtaskId);
    Task<bool> AreDependenciesCompletedAsync(Guid subtaskId);
}
