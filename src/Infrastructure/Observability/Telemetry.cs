using System.Diagnostics;

namespace Infrastructure.Observability;

/// <summary>
/// Centralized telemetry for the Agentic Research Pipeline
/// </summary>
public static class Telemetry
{
    public const string ServiceName = "AgenticResearchPipeline";
    
    /// <summary>
    /// ActivitySource for distributed tracing
    /// </summary>
    public static readonly ActivitySource ActivitySource = new(
        $"{ServiceName}.Core",
        "1.0.0");
    
    /// <summary>
    /// Common activity tags
    /// </summary>
    public static class Tags
    {
        public const string TaskId = "task.id";
        public const string SubtaskId = "subtask.id";
        public const string AgentType = "agent.type";
        public const string ToolName = "tool.name";
        public const string EventType = "event.type";
        public const string StreamName = "stream.name";
        public const string RetryAttempt = "retry.attempt";
        public const string ErrorType = "error.type";
    }
    
    /// <summary>
    /// Common activity names
    /// </summary>
    public static class Activities
    {
        public const string TaskCreated = "Task.Created";
        public const string TaskDecomposition = "Task.Decomposition";
        public const string SubtaskExecution = "Subtask.Execution";
        public const string ToolExecution = "Tool.Execution";
        public const string RedisPublish = "Redis.Publish";
        public const string RedisConsume = "Redis.Consume";
        public const string OllamaGenerate = "Ollama.Generate";
    }
}
