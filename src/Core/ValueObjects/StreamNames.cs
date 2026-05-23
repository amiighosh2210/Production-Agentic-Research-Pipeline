namespace Core.ValueObjects;

public static class StreamNames
{
    // Base stream names (without tenant isolation)
    private const string DataAgentBase = "stream:dataagent";
    private const string ReasoningAgentBase = "stream:reasoningagent";
    private const string FormatterAgentBase = "stream:formatteragent";
    
    // Legacy properties for backward compatibility (NOT tenant-isolated)
    [Obsolete("Use GetStreamName with tenantId parameter for multi-tenancy support")]
    public const string DataAgent = DataAgentBase;
    
    [Obsolete("Use GetStreamName with tenantId parameter for multi-tenancy support")]
    public const string ReasoningAgent = ReasoningAgentBase;
    
    [Obsolete("Use GetStreamName with tenantId parameter for multi-tenancy support")]
    public const string FormatterAgent = FormatterAgentBase;
    
    /// <summary>
    /// Get tenant-isolated stream name
    /// Format: tenant:{tenantId}:stream:{agentType}
    /// </summary>
    public static string GetStreamName(Enums.AgentType agentType, Guid tenantId)
    {
        var baseStreamName = agentType switch
        {
            Enums.AgentType.DataAgent => "dataagent",
            Enums.AgentType.ReasoningAgent => "reasoningagent",
            Enums.AgentType.FormatterAgent => "formatteragent",
            _ => throw new ArgumentException($"Unknown agent type: {agentType}")
        };
        
        return $"tenant:{tenantId}:stream:{baseStreamName}";
    }
    
    /// <summary>
    /// Get stream name without tenant isolation (for legacy code)
    /// </summary>
    [Obsolete("Use GetStreamName with tenantId parameter for multi-tenancy support")]
    public static string GetStreamName(Enums.AgentType agentType)
    {
        return agentType switch
        {
            Enums.AgentType.DataAgent => DataAgentBase,
            Enums.AgentType.ReasoningAgent => ReasoningAgentBase,
            Enums.AgentType.FormatterAgent => FormatterAgentBase,
            _ => throw new ArgumentException($"Unknown agent type: {agentType}")
        };
    }
    
    /// <summary>
    /// Get consumer group name for tenant-isolated streams
    /// Format: tenant:{tenantId}:group:{groupName}
    /// </summary>
    public static string GetConsumerGroupName(string groupName, Guid tenantId)
    {
        return $"tenant:{tenantId}:group:{groupName}";
    }
}
