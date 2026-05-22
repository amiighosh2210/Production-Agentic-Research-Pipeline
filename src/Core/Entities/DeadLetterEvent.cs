using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Core.Entities;

[Table("dead_letter_queue")]
public class DeadLetterEvent
{
    [Key]
    public Guid Id { get; set; }
    
    [Required]
    public Guid SubtaskId { get; set; }
    
    [Required]
    public Guid TaskId { get; set; }
    
    [Required]
    [Column(TypeName = "varchar(50)")]
    public string AgentType { get; set; } = string.Empty;
    
    [Required]
    [Column(TypeName = "text")]
    public string Description { get; set; } = string.Empty;
    
    [Column(TypeName = "text")]
    public string? ErrorMessage { get; set; }
    
    [Column(TypeName = "text")]
    public string? StackTrace { get; set; }
    
    public int RetryCount { get; set; }
    
    public DateTime FailedAt { get; set; } = DateTime.UtcNow;
    
    [Column(TypeName = "text")]
    public string? OriginalPayload { get; set; }
    
    /// <summary>
    /// Navigation property to Subtask
    /// </summary>
    public Subtask? Subtask { get; set; }
}
