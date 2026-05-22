using Core.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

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
                // Determine the stream name based on event type
                var streamName = GetStreamNameForEvent(outboxEvent.EventType);

                // Publish to Redis Stream
                var messageId = await redisProducer.PublishAsync(
                    streamName,
                    new Dictionary<string, string>
                    {
                        { "eventId", outboxEvent.EventId.ToString() },
                        { "eventType", outboxEvent.EventType },
                        { "aggregateId", outboxEvent.AggregateId.ToString() },
                        { "payload", outboxEvent.Payload },
                        { "createdAt", outboxEvent.CreatedAt.ToString("O") }
                    });

                // Mark as processed
                await outboxRepo.MarkAsProcessedAsync(outboxEvent.EventId);

                _logger.LogDebug(
                    "Published event {EventId} ({EventType}) to stream {StreamName} with message ID {MessageId}",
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

    private string GetStreamNameForEvent(string eventType)
    {
        return eventType switch
        {
            "TaskCreated" => "planning-engine:task-created",
            "TaskCompleted" => "planning-engine:task-completed",
            "SubtaskCreated" => "workers:subtask-created",
            "SubtaskCompleted" => "workers:subtask-completed",
            "SubtaskFailed" => "workers:subtask-failed",
            _ => $"events:{eventType.ToLowerInvariant()}"
        };
    }
}
