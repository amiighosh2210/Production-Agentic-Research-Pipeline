namespace Api.DTOs;

public class TaskResponse
{
    public Guid TaskId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Query { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string Message { get; set; } = string.Empty;
}
