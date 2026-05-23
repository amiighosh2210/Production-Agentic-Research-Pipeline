using System.Text.Json;
using Core.Entities;
using Core.Enums;
using Core.Interfaces;
using Core.Models.Planning;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Planning.Services;

/// <summary>
/// Background service that listens for TaskCreated events and decomposes tasks into subtasks.
/// </summary>
public class PlanningEngine : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<PlanningEngine> _logger;
    private readonly IConnectionMultiplexer _redis;
    private readonly string _streamName = "planning-engine:task-created";
    private readonly string _consumerGroup = "planning-engine-group";
    private readonly string _consumerName = $"planning-engine-{Environment.MachineName}-{Guid.NewGuid():N}";

    public PlanningEngine(
        IServiceProvider serviceProvider,
        ILogger<PlanningEngine> logger,
        IConnectionMultiplexer redis)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _redis = redis;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Planning Engine started with consumer: {ConsumerName}", _consumerName);

        // Create consumer group if it doesn't exist
        await EnsureConsumerGroupExistsAsync();

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessTaskCreatedEventsAsync(stoppingToken);
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Planning Engine is stopping");
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in Planning Engine");
                await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            }
        }

        _logger.LogInformation("Planning Engine stopped");
    }

    private async Task EnsureConsumerGroupExistsAsync()
    {
        try
        {
            var db = _redis.GetDatabase();
            await db.StreamCreateConsumerGroupAsync(_streamName, _consumerGroup, StreamPosition.NewMessages);
            _logger.LogInformation("Created consumer group: {ConsumerGroup}", _consumerGroup);
        }
        catch (RedisServerException ex) when (ex.Message.Contains("BUSYGROUP"))
        {
            _logger.LogDebug("Consumer group {ConsumerGroup} already exists", _consumerGroup);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not create consumer group (stream might not exist yet)");
        }
    }

    private async Task ProcessTaskCreatedEventsAsync(CancellationToken cancellationToken)
    {
        var db = _redis.GetDatabase();

        try
        {
            // Read messages from the stream
            var messages = await db.StreamReadGroupAsync(
                _streamName,
                _consumerGroup,
                _consumerName,
                position: ">",
                count: 10);

            if (messages.Length == 0)
            {
                return;
            }

            _logger.LogInformation("Processing {Count} TaskCreated events", messages.Length);

            foreach (var message in messages)
            {
                try
                {
                    await ProcessTaskCreatedEventAsync(message, cancellationToken);

                    // Acknowledge the message
                    await db.StreamAcknowledgeAsync(_streamName, _consumerGroup, message.Id);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing message {MessageId}", message.Id);
                    // Don't acknowledge - it will be reprocessed
                }
            }
        }
        catch (RedisServerException ex) when (ex.Message.Contains("NOGROUP"))
        {
            _logger.LogWarning("Consumer group does not exist, will retry creation");
            await EnsureConsumerGroupExistsAsync();
        }
    }

    private async Task ProcessTaskCreatedEventAsync(StreamEntry message, CancellationToken cancellationToken)
    {
        var eventData = message.Values.ToDictionary(
            v => v.Name.ToString(),
            v => v.Value.ToString());

        if (!eventData.TryGetValue("aggregateId", out var taskIdStr) ||
            !Guid.TryParse(taskIdStr, out var taskId))
        {
            _logger.LogWarning("Invalid message format: missing or invalid aggregateId");
            return;
        }

        _logger.LogInformation("Processing TaskCreated event for task {TaskId}", taskId);

        using var scope = _serviceProvider.CreateScope();
        var taskRepo = scope.ServiceProvider.GetRequiredService<ITaskRepository>();
        var subtaskRepo = scope.ServiceProvider.GetRequiredService<ISubtaskRepository>();
        var ollamaClient = scope.ServiceProvider.GetRequiredService<IOllamaClient>();
        var outboxRepo = scope.ServiceProvider.GetRequiredService<IOutboxRepository>();

        // Get the task
        var task = await taskRepo.GetByIdAsync(taskId);
        if (task == null)
        {
            _logger.LogWarning("Task {TaskId} not found", taskId);
            return;
        }

        if (task.Status != ResearchTaskStatus.Pending)
        {
            _logger.LogInformation("Task {TaskId} is not pending (status: {Status}), skipping", taskId, task.Status);
            return;
        }

        // Update task status to Planning
        await taskRepo.UpdateStatusAsync(task.TaskId, ResearchTaskStatus.Planning);

        try
        {
            // Decompose the task using Ollama
            var decompositionRequest = new TaskDecompositionRequest
            {
                Query = task.Query,
                Metadata = task.Metadata != null 
                    ? JsonSerializer.Deserialize<Dictionary<string, object>>(task.Metadata) ?? new Dictionary<string, object>()
                    : new Dictionary<string, object>()
            };

            var decomposition = await ollamaClient.DecomposeTaskAsync(decompositionRequest, cancellationToken);

            if (!decomposition.IsValid)
            {
                _logger.LogError(
                    "Task decomposition failed for task {TaskId}: {Errors}",
                    taskId,
                    string.Join(", ", decomposition.ValidationErrors));

                await taskRepo.UpdateStatusAsync(taskId, ResearchTaskStatus.Failed);
                return;
            }

            _logger.LogInformation(
                "Task {TaskId} decomposed into {Count} subtasks",
                taskId,
                decomposition.Subtasks.Count);

            // Create subtasks
            var subtasks = new List<Subtask>();
            for (int i = 0; i < decomposition.Subtasks.Count; i++)
            {
                var plan = decomposition.Subtasks[i];
                
                var subtask = new Subtask
                {
                    SubtaskId = Guid.NewGuid(),
                    TaskId = taskId,
                    AgentType = Enum.Parse<AgentType>(plan.AgentType),
                    Status = SubtaskStatus.Pending,
                    Description = plan.Description,
                    Tools = plan.Tools.Count > 0 ? JsonSerializer.Serialize(plan.Tools) : null,
                    RetryCount = 0,
                    CreatedAt = DateTime.UtcNow
                };

                subtasks.Add(subtask);
                await subtaskRepo.CreateAsync(subtask);

                _logger.LogDebug(
                    "Created subtask {SubtaskId} for task {TaskId}: {Description}",
                    subtask.SubtaskId,
                    taskId,
                    subtask.Description);
            }

            // Create dependencies
            for (int i = 0; i < decomposition.Subtasks.Count; i++)
            {
                var plan = decomposition.Subtasks[i];
                foreach (var depIndex in plan.DependsOn)
                {
                    if (depIndex >= 0 && depIndex < subtasks.Count)
                    {
                        await subtaskRepo.AddDependencyAsync(
                            subtasks[i].SubtaskId,
                            subtasks[depIndex].SubtaskId);

                        _logger.LogDebug(
                            "Added dependency: Subtask {SubtaskId} depends on {DependsOnSubtaskId}",
                            subtasks[i].SubtaskId,
                            subtasks[depIndex].SubtaskId);
                    }
                }
            }

            // Update task status to InProgress
            await taskRepo.UpdateStatusAsync(taskId, ResearchTaskStatus.InProgress);

            // Create outbox events for each subtask
            foreach (var subtask in subtasks)
            {
                var subtaskEvent = new OutboxEvent
                {
                    EventId = Guid.NewGuid(),
                    EventType = "SubtaskCreated",
                    AggregateId = subtask.SubtaskId,
                    Payload = JsonSerializer.Serialize(new
                    {
                        subtask.SubtaskId,
                        subtask.TaskId,
                        tenantId = task.TenantId,  // Include tenantId for stream isolation
                        AgentType = subtask.AgentType.ToString(),
                        subtask.Description,
                        subtask.Tools,
                        subtask.Status
                    }),
                    CreatedAt = DateTime.UtcNow,
                    Processed = false
                };

                await outboxRepo.CreateAsync(subtaskEvent);
            }

            _logger.LogInformation(
                "Successfully planned task {TaskId} with {Count} subtasks",
                taskId,
                subtasks.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error planning task {TaskId}", taskId);
            await taskRepo.UpdateStatusAsync(taskId, ResearchTaskStatus.Failed);
            throw;
        }
    }
}
