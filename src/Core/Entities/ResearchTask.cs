using Core.Enums;

namespace Core.Entities;

public class ResearchTask
{
    public Guid TaskId { get; set; }
    public Guid TenantId { get; set; }
    public string Query { get; set; } = string.Empty;
    public ResearchTaskStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? Metadata { get; set; } // JSON
    
    // Navigation properties
    public List<Subtask> Subtasks { get; set; } = new();
}
