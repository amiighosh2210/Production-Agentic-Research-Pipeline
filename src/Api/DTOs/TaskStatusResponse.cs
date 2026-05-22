namespace Api.DTOs;

public class TaskStatusResponse
{
    public Guid TaskId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Query { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public ProgressInfo Progress { get; set; } = new();
    public List<SubtaskInfo> Subtasks { get; set; } = new();
}

public class ProgressInfo
{
    public int Total { get; set; }
    public int Completed { get; set; }
    public int Failed { get; set; }
    public int Running { get; set; }
    public int Pending { get; set; }
}

public class SubtaskInfo
{
    public Guid SubtaskId { get; set; }
    public string AgentType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? Result { get; set; }
}
