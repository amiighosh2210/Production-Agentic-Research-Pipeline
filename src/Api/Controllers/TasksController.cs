using Microsoft.AspNetCore.Mvc;
using Api.DTOs;
using Core.Interfaces;
using Core.Entities;
using Core.Enums;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TasksController : ControllerBase
{
    private readonly ITaskRepository _taskRepository;
    private readonly ISubtaskRepository _subtaskRepository;
    private readonly IOutboxRepository _outboxRepository;
    private readonly ITenantContext _tenantContext;
    private readonly ILogger<TasksController> _logger;

    public TasksController(
        ITaskRepository taskRepository,
        ISubtaskRepository subtaskRepository,
        IOutboxRepository outboxRepository,
        ITenantContext tenantContext,
        ILogger<TasksController> logger)
    {
        _taskRepository = taskRepository;
        _subtaskRepository = subtaskRepository;
        _outboxRepository = outboxRepository;
        _tenantContext = tenantContext;
        _logger = logger;
    }

    /// <summary>
    /// Create a new research task
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(TaskResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TaskResponse>> CreateTask([FromBody] CreateTaskRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            // Get tenant from context (set by TenantMiddleware)
            // DO NOT accept tenantId from request body for security!
            var tenantId = _tenantContext.GetTenantId();

            // Create task
            var task = new ResearchTask
            {
                Query = request.Query,
                TenantId = tenantId,
                Status = ResearchTaskStatus.Pending
            };

            task = await _taskRepository.CreateAsync(task);

            // Create outbox event for task planning (will be processed by relay service)
            var outboxEvent = new OutboxEvent
            {
                EventType = "TaskCreated",
                AggregateId = task.TaskId,
                Payload = System.Text.Json.JsonSerializer.Serialize(new
                {
                    taskId = task.TaskId,
                    tenantId = task.TenantId,
                    query = task.Query
                })
            };

            await _outboxRepository.CreateAsync(outboxEvent);

            _logger.LogInformation(
                "Task created successfully: TaskId={TaskId}, TenantId={TenantId}",
                task.TaskId,
                task.TenantId
            );

            var response = new TaskResponse
            {
                TaskId = task.TaskId,
                Status = task.Status.ToString(),
                Query = task.Query,
                CreatedAt = task.CreatedAt,
                Message = "Task created successfully and queued for processing"
            };

            return AcceptedAtAction(nameof(GetTask), new { taskId = task.TaskId }, response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create task");
            return StatusCode(500, new { error = "Failed to create task", details = ex.Message });
        }
    }

    /// <summary>
    /// Get task status and progress
    /// </summary>
    [HttpGet("{taskId}")]
    [ProducesResponseType(typeof(TaskStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaskStatusResponse>> GetTask(Guid taskId)
    {
        try
        {
            var task = await _taskRepository.GetByIdAsync(taskId);
            if (task == null)
            {
                return NotFound(new { error = "Task not found", taskId });
            }

            var subtasks = await _subtaskRepository.GetByTaskIdAsync(taskId);

            var response = new TaskStatusResponse
            {
                TaskId = task.TaskId,
                Status = task.Status.ToString(),
                Query = task.Query,
                CreatedAt = task.CreatedAt,
                CompletedAt = task.CompletedAt,
                Progress = new ProgressInfo
                {
                    Total = subtasks.Count,
                    Completed = subtasks.Count(s => s.Status == SubtaskStatus.Completed),
                    Failed = subtasks.Count(s => s.Status == SubtaskStatus.Failed),
                    Running = subtasks.Count(s => s.Status == SubtaskStatus.Running),
                    Pending = subtasks.Count(s => s.Status == SubtaskStatus.Pending)
                },
                Subtasks = subtasks.Select(s => new SubtaskInfo
                {
                    SubtaskId = s.SubtaskId,
                    AgentType = s.AgentType.ToString(),
                    Status = s.Status.ToString(),
                    Description = s.Description,
                    CreatedAt = s.CreatedAt,
                    CompletedAt = s.CompletedAt,
                    Result = s.Result
                }).ToList()
            };

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get task {TaskId}", taskId);
            return StatusCode(500, new { error = "Failed to retrieve task", details = ex.Message });
        }
    }

    /// <summary>
    /// Get all tasks
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(List<TaskResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<TaskResponse>>> GetAllTasks()
    {
        try
        {
            var tasks = await _taskRepository.GetAllAsync();

            var response = tasks.Select(t => new TaskResponse
            {
                TaskId = t.TaskId,
                Status = t.Status.ToString(),
                Query = t.Query,
                CreatedAt = t.CreatedAt,
                Message = $"Task has {t.Subtasks.Count} subtasks"
            }).ToList();

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get all tasks");
            return StatusCode(500, new { error = "Failed to retrieve tasks", details = ex.Message });
        }
    }
}
