namespace Core.Interfaces;

/// <summary>
/// Base interface for all agent tools.
/// </summary>
public interface ITool
{
    /// <summary>
    /// Name of the tool (web_scrape, api_call, analyze, etc.)
    /// </summary>
    string Name { get; }
    
    /// <summary>
    /// Execute the tool with given input and return the result.
    /// </summary>
    Task<string> ExecuteAsync(string input, Dictionary<string, object>? context = null, CancellationToken cancellationToken = default);
}
