namespace Core.Models.Planning;

/// <summary>
/// Request to decompose a research task into subtasks.
/// </summary>
public class TaskDecompositionRequest
{
    public required string Query { get; set; }
    public Dictionary<string, object> Metadata { get; set; } = new();
}
