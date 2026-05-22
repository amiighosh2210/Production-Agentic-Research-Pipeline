using Core.Entities;
using Core.Interfaces;
using Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

public class TaskRepository : ITaskRepository
{
    private readonly AppDbContext _context;

    public TaskRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<ResearchTask?> GetByIdAsync(Guid taskId)
    {
        return await _context.Tasks
            .Include(t => t.Subtasks)
            .FirstOrDefaultAsync(t => t.TaskId == taskId);
    }

    public async Task<ResearchTask> CreateAsync(ResearchTask task)
    {
        task.TaskId = Guid.NewGuid();
        task.CreatedAt = DateTime.UtcNow;
        task.Status = ResearchTaskStatus.Pending;

        await _context.Tasks.AddAsync(task);
        await _context.SaveChangesAsync();

        return task;
    }

    public async Task UpdateStatusAsync(Guid taskId, ResearchTaskStatus status)
    {
        var task = await _context.Tasks.FindAsync(taskId);
        if (task != null)
        {
            task.Status = status;
            if (status == ResearchTaskStatus.Completed || status == ResearchTaskStatus.Failed)
            {
                task.CompletedAt = DateTime.UtcNow;
            }
            await _context.SaveChangesAsync();
        }
    }

    public async Task<List<ResearchTask>> GetAllAsync()
    {
        return await _context.Tasks
            .Include(t => t.Subtasks)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();
    }
}
