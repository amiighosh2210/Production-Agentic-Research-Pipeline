using Core.Interfaces;
using Workers.Tools.Data;
using Workers.Tools.Reasoning;
using Workers.Tools.Formatting;

namespace Workers.Services;

/// <summary>
/// Factory for creating and managing tool instances.
/// </summary>
public class ToolFactory : IToolFactory
{
    private readonly IServiceProvider _serviceProvider;
    private readonly Dictionary<string, Type> _toolTypes;

    public ToolFactory(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        
        // Register all available tools
        _toolTypes = new Dictionary<string, Type>
        {
            // Data Agent Tools
            { "web_scrape", typeof(WebScrapeTool) },
            { "api_call", typeof(ApiCallTool) },
            { "file_read", typeof(FileReadTool) },
            
            // Reasoning Agent Tools
            { "analyze", typeof(AnalyzeTool) },
            { "summarize", typeof(SummarizeTool) },
            { "compare", typeof(CompareTool) },
            
            // Formatter Agent Tools
            { "format_markdown", typeof(FormatMarkdownTool) },
            { "format_json", typeof(FormatJsonTool) },
            { "create_report", typeof(CreateReportTool) }
        };
    }

    public ITool GetTool(string toolName)
    {
        if (!_toolTypes.TryGetValue(toolName, out var toolType))
        {
            throw new ArgumentException($"Tool '{toolName}' not found");
        }

        var tool = _serviceProvider.GetService(toolType) as ITool;
        if (tool == null)
        {
            throw new InvalidOperationException($"Failed to create tool '{toolName}'");
        }

        return tool;
    }

    public bool HasTool(string toolName)
    {
        return _toolTypes.ContainsKey(toolName);
    }
}
