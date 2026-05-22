using Core.Interfaces;
using StackExchange.Redis;
using Microsoft.Extensions.Logging;
using Infrastructure.Resilience;

namespace Infrastructure.Redis;

public class RedisStreamProducer : IRedisStreamProducer
{
    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisStreamProducer> _logger;

    public RedisStreamProducer(IConnectionMultiplexer redis, ILogger<RedisStreamProducer> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    public async Task<string> PublishAsync(string streamName, Dictionary<string, string> message)
    {
        var retryPolicy = RetryHelper.CreateExponentialBackoffPolicy(
            maxRetryAttempts: 5,
            baseDelayMs: 500,
            logger: _logger,
            operationName: $"Redis XADD to {streamName}"
        );

        return await retryPolicy.ExecuteAsync(async () =>
        {
            var db = _redis.GetDatabase();
            
            // Convert dictionary to NameValueEntry array for Redis
            var entries = message
                .Select(kvp => new NameValueEntry(kvp.Key, kvp.Value))
                .ToArray();

            // XADD to Redis Stream with retry
            var messageId = await db.StreamAddAsync(streamName, entries);

            _logger.LogInformation(
                "Published message to stream {StreamName} with ID {MessageId}",
                streamName,
                messageId
            );

            return messageId.ToString();
        });
    }

    public async Task<long> GetStreamLengthAsync(string streamName)
    {
        var retryPolicy = RetryHelper.CreateExponentialBackoffPolicy(
            maxRetryAttempts: 3,
            baseDelayMs: 500,
            logger: _logger,
            operationName: $"Redis XLEN {streamName}"
        );

        return await retryPolicy.ExecuteAsync(async () =>
        {
            var db = _redis.GetDatabase();
            return await db.StreamLengthAsync(streamName);
        });
    }
}
