using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Workers.Services;

/// <summary>
/// Manages tenant-specific Redis stream subscriptions.
/// Dynamically discovers and monitors streams for multiple tenants.
/// </summary>
public class TenantStreamManager
{
    private readonly ILogger<TenantStreamManager> _logger;
    private readonly IConnectionMultiplexer _redis;
    private readonly HashSet<Guid> _activeTenants = new();
    private readonly SemaphoreSlim _lock = new(1, 1);

    public TenantStreamManager(
        ILogger<TenantStreamManager> logger,
        IConnectionMultiplexer redis)
    {
        _logger = logger;
        _redis = redis;
    }

    /// <summary>
    /// Register a tenant for stream monitoring
    /// </summary>
    public async Task RegisterTenantAsync(Guid tenantId)
    {
        await _lock.WaitAsync();
        try
        {
            if (_activeTenants.Add(tenantId))
            {
                _logger.LogInformation("Registered tenant {TenantId} for stream monitoring", tenantId);
                
                // Create consumer groups for this tenant's streams
                await EnsureConsumerGroupsAsync(tenantId);
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Get stream name for tenant
    /// </summary>
    public string GetStreamName(Guid tenantId, string streamType = "subtask-created")
    {
        return $"tenant:{tenantId}:workers:{streamType}";
    }

    /// <summary>
    /// Get all active tenant IDs
    /// </summary>
    public IReadOnlyCollection<Guid> GetActiveTenants()
    {
        return _activeTenants.ToList().AsReadOnly();
    }

    /// <summary>
    /// Auto-discover tenants by scanning Redis keys
    /// </summary>
    public async Task DiscoverTenantsAsync()
    {
        try
        {
            var server = _redis.GetServer(_redis.GetEndPoints().First());
            var keys = server.Keys(pattern: "tenant:*:workers:subtask-created");

            foreach (var key in keys)
            {
                // Extract tenant ID from key: tenant:{guid}:workers:subtask-created
                var keyStr = key.ToString();
                var parts = keyStr.Split(':');
                if (parts.Length >= 2 && Guid.TryParse(parts[1], out var tenantId))
                {
                    await RegisterTenantAsync(tenantId);
                }
            }

            _logger.LogInformation("Auto-discovered {Count} tenants", _activeTenants.Count);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to auto-discover tenants from Redis");
        }
    }

    private async Task EnsureConsumerGroupsAsync(Guid tenantId)
    {
        var db = _redis.GetDatabase();
        var streams = new[]
        {
            $"tenant:{tenantId}:workers:subtask-created",
            $"tenant:{tenantId}:workers:subtask-completed",
            $"tenant:{tenantId}:workers:subtask-failed"
        };

        foreach (var streamName in streams)
        {
            try
            {
                await db.StreamCreateConsumerGroupAsync(
                    streamName,
                    "workers-group",
                    StreamPosition.NewMessages);
                
                _logger.LogDebug("Created consumer group for stream {StreamName}", streamName);
            }
            catch (RedisServerException ex) when (ex.Message.Contains("BUSYGROUP"))
            {
                // Group already exists
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not create consumer group for {StreamName}", streamName);
            }
        }
    }
}
