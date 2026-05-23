using Core.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace Infrastructure.Services;

/// <summary>
/// Background service that processes events from the outbox table and publishes them to Redis.
/// Implements the Transactional Outbox pattern.
/// </summary>
public class OutboxProcessor : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<OutboxProcessor> _logger;
    private readonly TimeSpan _pollingInterval = TimeSpan.FromSeconds(5);
    private readonly int _batchSize = 100;

    public OutboxProcessor(
        IServiceProvider serviceProvider,
        ILogger<OutboxProcessor> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Outbox Processor started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessOutboxEventsAsync(stoppingToken);
                await Task.Delay(_pollingInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Outbox Processor is stopping");
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing outbox events");
                await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            }
        }

        _logger.LogInformation("Outbox Processor stopped");
    }

    private async Task ProcessOutboxEventsAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var outboxRepo = scope.ServiceProvider.GetRequiredService<IOutboxRepository>();
        var redisProducer = scope.ServiceProvider.GetRequiredService<IRedisStreamProducer>();

        var unprocessedEvents = await outboxRepo.GetUnprocessedAsync(_batchSize);
        
        if (unprocessedEvents.Count == 0)
        {
            return;
        }

        _logger.LogInformation("Processing {Count} outbox events", unprocessedEvents.Count);

        foreach (var outboxEvent in unprocessedEvents)
        {
            try
            {
                // Extract tenantId from payload
                Guid tenantId;
                try
                {
                    var payloadDoc = JsonDocument.Parse(outboxEvent.Payload);
                    tenantId = payloadDoc.RootElement.GetProperty("tenantId").GetGuid();
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Failed to extract tenantId from outbox event {EventId} payload",
                        outboxEvent.EventId);
                    continue; // Skip this event
                }

                // Determine the tenant-aware stream name
                var streamName = GetStreamNameForEvent(outboxEvent.EventType, tenantId);

                // Publish to Redis Stream
                var messageId = await redisProducer.PublishAsync(
                    streamName,
                    new Dictionary<string, string>
                    {
                        { "eventId", outboxEvent.EventId.ToString() },
                        { "eventType", outboxEvent.EventType },
                        { "aggregateId", outboxEvent.AggregateId.ToString() },
                        { "tenantId", tenantId.ToString() },
                        { "payload", outboxEvent.Payload },
                        { "createdAt", outboxEvent.CreatedAt.ToString("O") }
                    });

                // Mark as processed
                await outboxRepo.MarkAsProcessedAsync(outboxEvent.EventId);

                _logger.LogDebug(
                    "Published event {EventId} ({EventType}) to tenant-isolated stream {StreamName} with message ID {MessageId}",
                    outboxEvent.EventId,
                    outboxEvent.EventType,
                    streamName,
                    messageId);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to process outbox event {EventId} ({EventType})",
                    outboxEvent.EventId,
                    outboxEvent.EventType);
                // Continue processing other events
            }
        }

        _logger.LogInformation("Finished processing {Count} outbox events", unprocessedEvents.Count);
    }

    /// <summary>
    /// Get stream name for event type with tenant isolation where appropriate
    /// 
    /// Hybrid isolation model:
    /// - Planning events: Global streams (planning engine is server-side trusted)
    /// - Worker events: Tenant-isolated streams (workers process sensitive task data)
    /// - Database: Always protected by RLS + Query Filters
    /// 
    /// Format for tenant-isolated: tenant:{tenantId}:{streamName}
    /// </summary>
    private string GetStreamNameForEvent(string eventType, Guid tenantId)
    {
        return eventType switch
        {
            // Planning events: Global (tenantId in message payload, RLS protects DB)
            "TaskCreated" => "planning-engine:task-created",
            "TaskCompleted" => "planning-engine:task-completed",
            
            // Worker events: Tenant-isolated (prevent cross-tenant data leakage)
            "SubtaskCreated" => $"tenant:{tenantId}:workers:subtask-created",
            "SubtaskCompleted" => $"tenant:{tenantId}:workers:subtask-completed",
            "SubtaskFailed" => $"tenant:{tenantId}:workers:subtask-failed",
            
            // Default: Tenant-isolated
            _ => $"tenant:{tenantId}:events:{eventType.ToLowerInvariant()}"
        };
    }
}
