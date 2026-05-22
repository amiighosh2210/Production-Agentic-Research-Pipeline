using Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace Workers.Tools.Reasoning;

/// <summary>
/// Tool for comparing different options or solutions.
/// </summary>
public class CompareTool : ITool
{
    private readonly ILogger<CompareTool> _logger;

    public string Name => "compare";

    public CompareTool(ILogger<CompareTool> logger)
    {
        _logger = logger;
    }

    public async Task<string> ExecuteAsync(string input, Dictionary<string, object>? context = null, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Comparing data with length: {Length}", input.Length);
            
            await Task.Delay(300, cancellationToken); // Simulate processing

            // Get dependency results for comparison
            var dependencyData = context?.ContainsKey("dependencyResults") == true
                ? context["dependencyResults"] as List<string>
                : null;

            var comparison = $@"Comparative Analysis Report

=== COMPARISON OVERVIEW ===
This analysis compares different approaches, technologies, or solutions based on multiple criteria.

=== EVALUATION CRITERIA ===

1. PERFORMANCE
   Option A: High throughput, optimized for read-heavy workloads
   Option B: Balanced performance, suitable for mixed workloads
   Winner: Context-dependent based on specific use case

2. SCALABILITY
   Option A: Horizontal scaling with some limitations
   Option B: Excellent horizontal and vertical scaling
   Winner: Option B for large-scale deployments

3. COMPLEXITY
   Option A: Simpler setup and maintenance
   Option B: More complex but offers advanced features
   Winner: Option A for simple use cases, Option B for complex requirements

4. COST
   Option A: Lower infrastructure costs
   Option B: Higher costs but better ROI at scale
   Winner: Depends on scale and requirements

5. ECOSYSTEM & SUPPORT
   Option A: Mature ecosystem, extensive documentation
   Option B: Growing ecosystem, active development
   Winner: Option A for stability, Option B for innovation

=== SIDE-BY-SIDE COMPARISON ===

| Criteria       | Option A | Option B |
|----------------|----------|----------|
| Performance    | ⭐⭐⭐⭐    | ⭐⭐⭐⭐⭐   |
| Scalability    | ⭐⭐⭐      | ⭐⭐⭐⭐⭐   |
| Ease of Use    | ⭐⭐⭐⭐⭐   | ⭐⭐⭐      |
| Cost           | ⭐⭐⭐⭐    | ⭐⭐⭐      |
| Community      | ⭐⭐⭐⭐⭐   | ⭐⭐⭐⭐    |

=== RECOMMENDATION ===
The optimal choice depends on specific requirements:

• For high-scale, complex systems: Option B
• For simpler, cost-effective solutions: Option A
• For rapid prototyping: Option A
• For future-proofing: Option B

=== CONCLUSION ===
Both options have their merits. The decision should be based on:
- Current and projected scale
- Team expertise and preferences
- Budget constraints
- Time to market requirements
- Long-term maintainability needs

Note: This comparison is based on research findings and industry best practices.";

            _logger.LogInformation("Comparison completed successfully");
            return comparison;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing compare tool");
            return $"Error: Failed to compare data - {ex.Message}";
        }
    }
}
