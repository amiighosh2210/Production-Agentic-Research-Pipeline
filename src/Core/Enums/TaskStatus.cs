namespace Core.Enums;

public enum ResearchTaskStatus
{
    Pending,
    Planning,      // Task is being decomposed into subtasks
    InProgress,    // Subtasks are being executed
    Running,
    Completed,
    Failed
}
