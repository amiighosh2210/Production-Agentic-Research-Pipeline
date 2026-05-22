using Core.Entities;
using Core.Interfaces;
using Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

public class SubtaskRepository : ISubtaskRepository
{
    private readonly AppDbContext _context;

    public SubtaskRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<Subtask?> GetByIdAsync(Guid subtaskId)
    {
        return await _context.Subtasks
            .Include(s => s.Dependencies)
            .Include(s => s.DependentOn)
            .FirstOrDefaultAsync(s => s.SubtaskId == subtaskId);
    }

    public async Task<List<Subtask>> GetByTaskIdAsync(Guid taskId)
    {
        return await _context.Subtasks
            .Where(s => s.TaskId == taskId)
            .Include(s => s.Dependencies)
            .Include(s => s.DependentOn)
            .OrderBy(s => s.CreatedAt)
            .ToListAsync();
    }

    public async Task<Subtask> CreateAsync(Subtask subtask)
    {
        subtask.SubtaskId = Guid.NewGuid();
        subtask.CreatedAt = DateTime.UtcNow;
        subtask.Status = SubtaskStatus.Pending;
        subtask.RetryCount = 0;

        await _context.Subtasks.AddAsync(subtask);
        await _context.SaveChangesAsync();

        return subtask;
    }

    public async Task UpdateStatusAsync(Guid subtaskId, SubtaskStatus status)
    {
        var subtask = await _context.Subtasks.FindAsync(subtaskId);
        if (subtask != null)
        {
            subtask.Status = status;
            
            if (status == SubtaskStatus.Running)
            {
                subtask.StartedAt = DateTime.UtcNow;
            }
            else if (status == SubtaskStatus.Completed || status == SubtaskStatus.Failed)
            {
                subtask.CompletedAt = DateTime.UtcNow;
            }
            
            await _context.SaveChangesAsync();
        }
    }

    public async Task UpdateResultAsync(Guid subtaskId, string result)
    {
        var subtask = await _context.Subtasks.FindAsync(subtaskId);
        if (subtask != null)
        {
            subtask.Result = result;
            subtask.Status = SubtaskStatus.Completed;
            subtask.CompletedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }
    }

    public async Task<List<Subtask>> GetPendingSubtasksAsync()
    {
        return await _context.Subtasks
            .Where(s => s.Status == SubtaskStatus.Pending)
            .OrderBy(s => s.CreatedAt)
            .ToListAsync();
    }

    public async Task<List<Subtask>> GetDependenciesAsync(Guid subtaskId)
    {
        var dependencies = await _context.SubtaskDependencies
            .Where(sd => sd.SubtaskId == subtaskId)
            .Select(sd => sd.DependsOnSubtask)
            .ToListAsync();

        return dependencies;
    }

    public async Task IncrementRetryCountAsync(Guid subtaskId)
    {
        var subtask = await _context.Subtasks.FindAsync(subtaskId);
        if (subtask != null)
        {
            subtask.RetryCount++;
            await _context.SaveChangesAsync();
        }
    }

    public async Task AddDependencyAsync(Guid subtaskId, Guid dependsOnSubtaskId)
    {
        var dependency = new SubtaskDependency
        {
            SubtaskId = subtaskId,
            DependsOnSubtaskId = dependsOnSubtaskId
        };

        await _context.SubtaskDependencies.AddAsync(dependency);
        await _context.SaveChangesAsync();
    }

    public async Task<bool> AreDependenciesCompletedAsync(Guid subtaskId)
    {
        var dependencies = await _context.SubtaskDependencies
            .Where(sd => sd.SubtaskId == subtaskId)
            .Include(sd => sd.DependsOnSubtask)
            .ToListAsync();

        // If no dependencies, return true
        if (!dependencies.Any())
        {
            return true;
        }

        // Check if all dependencies are completed
        return dependencies.All(d => d.DependsOnSubtask.Status == SubtaskStatus.Completed);
    }
}
