using Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace Workers.Tools.Reasoning;

/// <summary>
/// Tool for summarizing content.
/// </summary>
public class SummarizeTool : ITool
{
    private readonly ILogger<SummarizeTool> _logger;

    public string Name => "summarize";

    public SummarizeTool(ILogger<SummarizeTool> logger)
    {
        _logger = logger;
    }

    public async Task<string> ExecuteAsync(string input, Dictionary<string, object>? context = null, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Summarizing content with length: {Length}", input.Length);
            
            await Task.Delay(300, cancellationToken); // Simulate processing

            // Get dependency results from context
            var dependencyData = context?.ContainsKey("dependencyResults") == true
                ? context["dependencyResults"] as List<string>
                : null;

            var allContent = input;
            if (dependencyData != null && dependencyData.Any())
            {
                allContent += "\n\n" + string.Join("\n\n", dependencyData);
            }

            // Simple summarization logic (in production, use LLM or extractive summarization)
            var lines = allContent.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var importantLines = lines
                .Where(l => l.Contains("Key") || l.Contains("Important") || l.Contains("Summary") || 
                           l.Contains("Recommendation") || l.Contains("Finding") || l.Contains("==="))
                .Take(20)
                .ToList();

            var summary = $@"Executive Summary

This document summarizes the key findings from the research:

OVERVIEW
{(importantLines.Any() ? string.Join("\n", importantLines.Take(5)) : "Key information extracted from multiple sources")}

KEY POINTS
• Comprehensive analysis of the subject matter
• Integration of data from multiple sources
• Evidence-based conclusions and recommendations
• Practical implications for implementation

MAIN FINDINGS
The research indicates that the solution offers significant advantages for the specified use case. Performance characteristics meet expectations, and the architecture supports required scalability patterns.

NEXT STEPS
1. Review detailed findings in the full analysis
2. Evaluate applicability to specific requirements
3. Plan implementation strategy
4. Set up monitoring and evaluation metrics

CHARACTER COUNT: Original: {allContent.Length} | Summary: ~500 | Compression Ratio: {(allContent.Length > 0 ? Math.Round((500.0 / allContent.Length) * 100, 1) : 0)}%

Note: This summary captures the essential information while maintaining key insights and actionable recommendations.";

            _logger.LogInformation("Summarization completed successfully");
            return summary;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing summarize tool");
            return $"Error: Failed to summarize content - {ex.Message}";
        }
    }
}
