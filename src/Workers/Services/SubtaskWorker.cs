using Core.Entities;
using Core.Enums;
using Core.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using System.Text.Json;

namespace Workers.Services;

/// <summary>
/// Background service that processes subtasks from Redis Streams.
/// Handles all agent types (DataAgent, ReasoningAgent, FormatterAgent).
/// </summary>
public class SubtaskWorker : BackgroundService
{
    private readonly ILogger<SubtaskWorker> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly IConnectionMultiplexer _redis;
    private readonly string _consumerName;
    private const string StreamName = "workers:subtask-created";
    private const string ConsumerGroup = "workers-group";
    private const int MaxRetries = 3;

    public SubtaskWorker(
        ILogger<SubtaskWorker> logger,
        IServiceProvider serviceProvider,
        IConnectionMultiplexer redis)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
        _redis = redis;
        _consumerName = $"worker-{Environment.MachineName}-{Guid.NewGuid():N}";
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Subtask Worker started with consumer: {Consumer}", _consumerName);

        var db = _redis.GetDatabase();

        // Create consumer group if it doesn't exist
        try
        {
            await db.StreamCreateConsumerGroupAsync(StreamName, ConsumerGroup, StreamPosition.NewMessages);
            _logger.LogInformation("Created consumer group: {Group}", ConsumerGroup);
        }
        catch
        {
            // Group already exists
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Read from stream with consumer group
                var entries = await db.StreamReadGroupAsync(
                    StreamName,
                    ConsumerGroup,
                    _consumerName,
                    ">",
                    count: 10);

                if (entries.Length > 0)
                {
                    _logger.LogInformation("Processing {Count} subtask events", entries.Length);

                    foreach (var entry in entries)
                    {
                        try
                        {
                            await ProcessSubtaskEventAsync(entry, stoppingToken);

                            // Acknowledge the message
                            await db.StreamAcknowledgeAsync(StreamName, ConsumerGroup, entry.Id);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Error processing subtask event {MessageId}", entry.Id);
                            // Don't acknowledge - message will be retried
                        }
                    }
                }

                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in worker loop");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }

        _logger.LogInformation("Subtask Worker stopped");
    }

    private async Task ProcessSubtaskEventAsync(StreamEntry entry, CancellationToken cancellationToken)
    {
        var eventData = entry.Values.ToDictionary(
            v => v.Name.ToString(),
            v => v.Value.ToString());

        if (!eventData.TryGetValue("aggregateId", out var subtaskIdStr) ||
            !Guid.TryParse(subtaskIdStr, out var subtaskId))
        {
            _logger.LogWarning("Invalid message format: missing or invalid aggregateId");
            return;
        }

        _logger.LogInformation("Processing subtask {SubtaskId}", subtaskId);

        using var scope = _serviceProvider.CreateScope();
        var subtaskRepo = scope.ServiceProvider.GetRequiredService<ISubtaskRepository>();
        var taskRepo = scope.ServiceProvider.GetRequiredService<ITaskRepository>();
        var toolFactory = scope.ServiceProvider.GetRequiredService<IToolFactory>();
        var deadLetterRepo = scope.ServiceProvider.GetRequiredService<IDeadLetterRepository>();

        // Get the subtask
        var subtask = await subtaskRepo.GetByIdAsync(subtaskId);
        if (subtask == null)
        {
            _logger.LogWarning("Subtask {SubtaskId} not found", subtaskId);
            return;
        }

        // Check if dependencies are completed
        var dependenciesCompleted = await subtaskRepo.AreDependenciesCompletedAsync(subtaskId);
        if (!dependenciesCompleted)
        {
            _logger.LogInformation("Subtask {SubtaskId} has incomplete dependencies, skipping for now", subtaskId);
            return;
        }

        // Check retry limit
        if (subtask.RetryCount >= MaxRetries)
        {
            _logger.LogError("Subtask {SubtaskId} exceeded max retries ({MaxRetries}), moving to dead letter queue", subtaskId, MaxRetries);
            
            // Send to dead letter queue
            var deadLetterEvent = new DeadLetterEvent
            {
                Id = Guid.NewGuid(),
                SubtaskId = subtaskId,
                TaskId = subtask.TaskId,
                AgentType = subtask.AgentType.ToString(),
                Description = subtask.Description ?? string.Empty,
                ErrorMessage = subtask.ErrorMessage ?? "Exceeded maximum retry attempts",
                StackTrace = null,
                RetryCount = subtask.RetryCount,
                FailedAt = DateTime.UtcNow,
                OriginalPayload = JsonSerializer.Serialize(new
                {
                    subtaskId,
                    taskId = subtask.TaskId,
                    agentType = subtask.AgentType,
                    description = subtask.Description,
                    tools = subtask.Tools
                })
            };
            
            await deadLetterRepo.AddAsync(deadLetterEvent, cancellationToken);
            _logger.LogInformation("Subtask {SubtaskId} added to dead letter queue with ID {DeadLetterEventId}", subtaskId, deadLetterEvent.Id);
            
            // Update subtask status
            subtask.ErrorMessage = $"Exceeded maximum retry attempts ({MaxRetries}) - moved to dead letter queue";
            await subtaskRepo.UpdateStatusAsync(subtaskId, SubtaskStatus.Failed);
            
            // Mark task as failed if all subtasks are done or failed
            await CheckAndUpdateTaskStatusAsync(subtask.TaskId, taskRepo, subtaskRepo);
            return;
        }

        try
        {
            // Update status to Running
            await subtaskRepo.UpdateStatusAsync(subtaskId, SubtaskStatus.Running);

            // Get dependency results for context
            var dependencies = await subtaskRepo.GetDependenciesAsync(subtaskId);
            var dependencyResults = dependencies
                .Where(d => !string.IsNullOrEmpty(d.Result))
                .Select(d => d.Result!)
                .ToList();

            var context = new Dictionary<string, object>
            {
                { "dependencyResults", dependencyResults },
                { "subtaskId", subtaskId },
                { "taskId", subtask.TaskId }
            };

            // Execute tools based on subtask tools
            var tools = string.IsNullOrEmpty(subtask.Tools)
                ? new List<string>()
                : JsonSerializer.Deserialize<List<string>>(subtask.Tools) ?? new List<string>();

            var results = new List<string>();
            foreach (var toolName in tools)
            {
                if (!toolFactory.HasTool(toolName))
                {
                    _logger.LogWarning("Tool {ToolName} not found, skipping", toolName);
                    continue;
                }

                var tool = toolFactory.GetTool(toolName);
                _logger.LogInformation("Executing tool {ToolName} for subtask {SubtaskId}", toolName, subtaskId);
                
                var input = subtask.Description; // Use subtask description as input
                var result = await tool.ExecuteAsync(input, context, cancellationToken);
                results.Add(result);
                
                _logger.LogInformation("Tool {ToolName} completed for subtask {SubtaskId}", toolName, subtaskId);
            }

            // Combine results
            var finalResult = string.Join("\n\n", results);

            // Save result and mark as completed
            await subtaskRepo.UpdateResultAsync(subtaskId, finalResult);
            _logger.LogInformation("Subtask {SubtaskId} completed successfully", subtaskId);

            // Check if all subtasks are done and update task status
            await CheckAndUpdateTaskStatusAsync(subtask.TaskId, taskRepo, subtaskRepo);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing subtask {SubtaskId}", subtaskId);
            
            // Increment retry count
            await subtaskRepo.IncrementRetryCountAsync(subtaskId);
            subtask.RetryCount++;
            
            // Update error message and status
            var errorMsg = $"Error on attempt {subtask.RetryCount}: {ex.Message}";
            subtask.ErrorMessage = errorMsg;
            await subtaskRepo.UpdateStatusAsync(subtaskId, SubtaskStatus.Failed);
            
            // If this was the last retry, send to dead letter queue on next attempt
            if (subtask.RetryCount >= MaxRetries)
            {
                _logger.LogWarning("Subtask {SubtaskId} will be moved to dead letter queue on next processing", subtaskId);
            }
        }
    }

    private async Task CheckAndUpdateTaskStatusAsync(
        Guid taskId,
        ITaskRepository taskRepo,
        ISubtaskRepository subtaskRepo)
    {
        var subtasks = await subtaskRepo.GetByTaskIdAsync(taskId);
        
        var allCompleted = subtasks.All(s => s.Status == SubtaskStatus.Completed);
        var anyFailed = subtasks.Any(s => s.Status == SubtaskStatus.Failed);
        
        if (allCompleted)
        {
            _logger.LogInformation("All subtasks completed for task {TaskId}, marking task as completed", taskId);
            await taskRepo.UpdateStatusAsync(taskId, ResearchTaskStatus.Completed);
        }
        else if (anyFailed && subtasks.All(s => s.Status == SubtaskStatus.Completed || s.Status == SubtaskStatus.Failed))
        {
            _logger.LogWarning("Some subtasks failed for task {TaskId}, marking task as failed", taskId);
            await taskRepo.UpdateStatusAsync(taskId, ResearchTaskStatus.Failed);
        }
    }
}
