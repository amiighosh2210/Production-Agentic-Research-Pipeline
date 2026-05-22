using System.ComponentModel.DataAnnotations;

namespace Api.DTOs;

public class CreateTaskRequest
{
    [Required(ErrorMessage = "Query is required")]
    [MinLength(10, ErrorMessage = "Query must be at least 10 characters")]
    [MaxLength(5000, ErrorMessage = "Query cannot exceed 5000 characters")]
    public string Query { get; set; } = string.Empty;

    public Guid? TenantId { get; set; }
}
