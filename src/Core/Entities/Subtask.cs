using Core.Enums;

namespace Core.Entities;

public class Subtask
{
    public Guid SubtaskId { get; set; }
    public Guid TaskId { get; set; }
    public AgentType AgentType { get; set; }
    public SubtaskStatus Status { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? Tools { get; set; } // JSON array of tool names
    public string? Result { get; set; } // JSON result from agent
    public int RetryCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? ErrorMessage { get; set; }
    
    // Navigation properties
    public ResearchTask Task { get; set; } = null!;
    public List<SubtaskDependency> Dependencies { get; set; } = new();
    public List<SubtaskDependency> DependentOn { get; set; } = new();
}
