namespace Core.Interfaces;

public interface IRedisStreamProducer
{
    Task<string> PublishAsync(string streamName, Dictionary<string, string> message);
    Task<long> GetStreamLengthAsync(string streamName);
}
