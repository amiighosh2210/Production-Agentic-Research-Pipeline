namespace Core.Entities;

public class OutboxEvent
{
    public Guid EventId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public Guid AggregateId { get; set; } // TaskId or SubtaskId
    public string Payload { get; set; } = string.Empty; // JSON
    public DateTime CreatedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public bool Processed { get; set; }
}
