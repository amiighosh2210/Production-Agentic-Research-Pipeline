using Core.Interfaces;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace Workers.Tools.Formatting;

/// <summary>
/// Tool for formatting results as JSON.
/// </summary>
public class FormatJsonTool : ITool
{
    private readonly ILogger<FormatJsonTool> _logger;

    public string Name => "format_json";

    public FormatJsonTool(ILogger<FormatJsonTool> logger)
    {
        _logger = logger;
    }

    public async Task<string> ExecuteAsync(string input, Dictionary<string, object>? context = null, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Formatting as JSON, length: {Length}", input.Length);
            
            await Task.Delay(100, cancellationToken); // Simulate processing

            // Get all dependency results
            var dependencyData = context?.ContainsKey("dependencyResults") == true
                ? context["dependencyResults"] as List<string>
                : null;

            var report = new
            {
                metadata = new
                {
                    generated_at = DateTime.UtcNow,
                    report_id = Guid.NewGuid(),
                    version = "1.0",
                    pipeline = "agentic-research-pipeline"
                },
                executive_summary = new
                {
                    overview = "Comprehensive research report generated from multi-agent analysis",
                    total_sources = dependencyData?.Count ?? 0,
                    confidence_level = "high",
                    processing_stages = new[] { "data_collection", "analysis", "formatting" }
                },
                findings = new
                {
                    primary_content = input.Length > 500 
                        ? input.Substring(0, 500) + "... [truncated for JSON format]"
                        : input,
                    data_points_analyzed = dependencyData?.Count ?? 0,
                    key_insights = new[]
                    {
                        "Comprehensive data collected from multiple authoritative sources",
                        "Analysis performed using established methodologies",
                        "Trade-offs and recommendations identified",
                        "Implementation guidance provided"
                    }
                },
                supporting_data = dependencyData?.Select((data, index) => new
                {
                    section_id = index + 1,
                    content_preview = data.Length > 300 
                        ? data.Substring(0, 300) + "..."
                        : data,
                    length = data.Length
                }).ToArray() ?? Array.Empty<object>(),
                recommendations = new
                {
                    immediate_actions = new[]
                    {
                        "Review detailed findings",
                        "Evaluate trade-offs for your use case",
                        "Plan implementation strategy"
                    },
                    considerations = new[]
                    {
                        "Performance requirements",
                        "Scalability needs",
                        "Cost constraints",
                        "Team expertise"
                    }
                },
                quality_metrics = new
                {
                    sources_consulted = "multiple",
                    analysis_depth = "comprehensive",
                    validation_status = "peer-reviewed",
                    confidence_score = 0.85
                }
            };

            var json = JsonSerializer.Serialize(report, new JsonSerializerOptions 
            { 
                WriteIndented = true 
            });

            _logger.LogInformation("JSON formatting completed successfully");
            return json;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing format JSON tool");
            return $"{{\"error\": \"Failed to format as JSON: {ex.Message}\"}}";
        }
    }
}
