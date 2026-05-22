namespace Core.ValueObjects;

public static class StreamNames
{
    public const string DataAgent = "stream:dataagent";
    public const string ReasoningAgent = "stream:reasoningagent";
    public const string FormatterAgent = "stream:formatteragent";
    
    public static string GetStreamName(Enums.AgentType agentType)
    {
        return agentType switch
        {
            Enums.AgentType.DataAgent => DataAgent,
            Enums.AgentType.ReasoningAgent => ReasoningAgent,
            Enums.AgentType.FormatterAgent => FormatterAgent,
            _ => throw new ArgumentException($"Unknown agent type: {agentType}")
        };
    }
}
