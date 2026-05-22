namespace Core.Entities;

public class SubtaskDependency
{
    public Guid SubtaskId { get; set; }
    public Guid DependsOnSubtaskId { get; set; }
    
    // Navigation properties
    public Subtask Subtask { get; set; } = null!;
    public Subtask DependsOnSubtask { get; set; } = null!;
}
