namespace Core.Interfaces;

/// <summary>
/// Factory for creating tool instances by name.
/// </summary>
public interface IToolFactory
{
    /// <summary>
    /// Get a tool instance by name.
    /// </summary>
    ITool GetTool(string toolName);
    
    /// <summary>
    /// Check if a tool exists.
    /// </summary>
    bool HasTool(string toolName);
}
