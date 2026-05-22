namespace Core.Models.Planning;

/// <summary>
/// Response from task decomposition containing planned subtasks.
/// </summary>
public class TaskDecompositionResponse
{
    public List<SubtaskPlan> Subtasks { get; set; } = new();
    public string? Explanation { get; set; }  // Overall explanation of the plan
    public bool IsValid { get; set; }  // Whether the plan is valid (no cycles, etc.)
    public List<string> ValidationErrors { get; set; } = new();
}
