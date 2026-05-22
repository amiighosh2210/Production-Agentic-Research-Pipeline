using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;

namespace Infrastructure.Resilience;

public static class RetryHelper
{
    /// <summary>
    /// Creates an exponential backoff retry policy with jitter
    /// </summary>
    public static AsyncRetryPolicy CreateExponentialBackoffPolicy(
        int maxRetryAttempts = 5,
        int baseDelayMs = 1000,
        ILogger? logger = null,
        string operationName = "Operation")
    {
        return Policy
            .Handle<Exception>(ex => IsTransientError(ex))
            .WaitAndRetryAsync(
                retryCount: maxRetryAttempts,
                sleepDurationProvider: retryAttempt =>
                {
                    // Exponential backoff: 1s, 2s, 4s, 8s, 16s
                    var delay = TimeSpan.FromMilliseconds(baseDelayMs * Math.Pow(2, retryAttempt - 1));
                    
                    // Add jitter to prevent thundering herd
                    var jitter = TimeSpan.FromMilliseconds(Random.Shared.Next(0, 500));
                    return delay + jitter;
                },
                onRetry: (exception, timeSpan, retryCount, context) =>
                {
                    logger?.LogWarning(
                        exception,
                        "{OperationName} failed (Attempt {RetryCount}/{MaxRetries}). Retrying in {RetryDelay}ms",
                        operationName,
                        retryCount,
                        maxRetryAttempts,
                        (int)timeSpan.TotalMilliseconds
                    );
                }
            );
    }

    /// <summary>
    /// Creates a retry policy for HTTP operations
    /// </summary>
    public static AsyncRetryPolicy<HttpResponseMessage> CreateHttpRetryPolicy(
        int maxRetryAttempts = 3,
        int baseDelayMs = 500,
        ILogger? logger = null,
        string operationName = "HTTP Request")
    {
        return Policy<HttpResponseMessage>
            .Handle<HttpRequestException>()
            .Or<TaskCanceledException>()
            .OrResult(response => !response.IsSuccessStatusCode && IsTransientHttpStatusCode((int)response.StatusCode))
            .WaitAndRetryAsync(
                retryCount: maxRetryAttempts,
                sleepDurationProvider: retryAttempt =>
                {
                    var delay = TimeSpan.FromMilliseconds(baseDelayMs * Math.Pow(2, retryAttempt - 1));
                    var jitter = TimeSpan.FromMilliseconds(Random.Shared.Next(0, 200));
                    return delay + jitter;
                },
                onRetry: (outcome, timeSpan, retryCount, context) =>
                {
                    var exception = outcome.Exception;
                    var statusCode = outcome.Result?.StatusCode;

                    if (exception != null)
                    {
                        logger?.LogWarning(
                            exception,
                            "{OperationName} failed with exception (Attempt {RetryCount}/{MaxRetries}). Retrying in {RetryDelay}ms",
                            operationName,
                            retryCount,
                            maxRetryAttempts,
                            (int)timeSpan.TotalMilliseconds
                        );
                    }
                    else
                    {
                        logger?.LogWarning(
                            "{OperationName} returned {StatusCode} (Attempt {RetryCount}/{MaxRetries}). Retrying in {RetryDelay}ms",
                            operationName,
                            statusCode,
                            retryCount,
                            maxRetryAttempts,
                            (int)timeSpan.TotalMilliseconds
                        );
                    }
                }
            );
    }

    /// <summary>
    /// Determines if an exception is transient and should be retried
    /// </summary>
    private static bool IsTransientError(Exception ex)
    {
        return ex switch
        {
            TaskCanceledException => true,
            StackExchange.Redis.RedisTimeoutException => true,
            StackExchange.Redis.RedisConnectionException => true,
            HttpRequestException => true,
            TimeoutException => true,
            System.Net.Sockets.SocketException => true,
            System.IO.IOException => true,
            _ => false
        };
    }

    /// <summary>
    /// Determines if HTTP status code is transient
    /// </summary>
    private static bool IsTransientHttpStatusCode(int statusCode)
    {
        return statusCode switch
        {
            408 => true, // Request Timeout
            429 => true, // Too Many Requests
            500 => true, // Internal Server Error
            502 => true, // Bad Gateway
            503 => true, // Service Unavailable
            504 => true, // Gateway Timeout
            _ => false
        };
    }
}
