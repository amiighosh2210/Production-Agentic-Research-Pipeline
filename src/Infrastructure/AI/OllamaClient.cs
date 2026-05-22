using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Core.Interfaces;
using Core.Models.Planning;
using Microsoft.Extensions.Logging;
using Infrastructure.Resilience;
using Infrastructure.Observability;
using System.Diagnostics;

namespace Infrastructure.AI;

/// <summary>
/// Client for communicating with Ollama API for task decomposition.
/// </summary>
public class OllamaClient : IOllamaClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<OllamaClient> _logger;
    private readonly string _model;
    private readonly string _baseUrl;
    private readonly JsonSerializerOptions _jsonOptions;

    public OllamaClient(HttpClient httpClient, ILogger<OllamaClient> logger, string baseUrl = "http://localhost:11434", string model = "llama3.2:1b")
    {
        _httpClient = httpClient;
        _httpClient.Timeout = TimeSpan.FromMinutes(5);
        _logger = logger;
        _model = model;
        _baseUrl = baseUrl.TrimEnd('/'); // Remove trailing slash
        
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
    }

    public async Task<TaskDecompositionResponse> DecomposeTaskAsync(TaskDecompositionRequest request, CancellationToken cancellationToken = default)
    {
        using var activity = Telemetry.ActivitySource.StartActivity(Telemetry.Activities.OllamaGenerate);
        activity?.SetTag("ollama.model", _model);
        activity?.SetTag("ollama.query", request.Query);
        activity?.SetTag("ollama.query_length", request.Query?.Length ?? 0);

        var retryPolicy = RetryHelper.CreateHttpRetryPolicy(
            maxRetryAttempts: 3,
            baseDelayMs: 2000,
            logger: _logger,
            operationName: "Ollama DecomposeTask"
        );

        try
        {
            _logger.LogInformation("Decomposing task with query: {Query}", request.Query);

            var prompt = BuildDecompositionPrompt(request.Query);
            var ollamaRequest = new
            {
                model = _model,
                prompt = prompt,
                stream = false,
                format = "json",
                options = new
                {
                    temperature = 0.7,
                    top_p = 0.9
                }
            };

            var url = $"{_baseUrl}/api/generate";
            _logger.LogInformation("Sending request to Ollama: {Url}, Model: {Model}", url, _model);
            
            var response = await retryPolicy.ExecuteAsync(async () =>
            {
                return await _httpClient.PostAsJsonAsync(url, ollamaRequest, cancellationToken);
            });
            
            _logger.LogInformation("Ollama response status: {StatusCode}", response.StatusCode);
            
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError("Ollama returned error: {StatusCode}, Content: {Content}", response.StatusCode, errorContent);
            }
            
            response.EnsureSuccessStatusCode();

            var ollamaResponse = await response.Content.ReadFromJsonAsync<OllamaGenerateResponse>(cancellationToken);
            if (ollamaResponse == null || string.IsNullOrEmpty(ollamaResponse.Response))
            {
                _logger.LogError("Empty response from Ollama");
                return new TaskDecompositionResponse
                {
                    IsValid = false,
                    ValidationErrors = new List<string> { "Empty response from LLM" }
                };
            }

            _logger.LogInformation("Ollama raw response: {Response}", ollamaResponse.Response);

            // Parse the JSON response
            var decomposition = JsonSerializer.Deserialize<TaskDecompositionResponse>(ollamaResponse.Response, _jsonOptions);
            if (decomposition == null)
            {
                _logger.LogError("Failed to parse LLM response");
                return new TaskDecompositionResponse
                {
                    IsValid = false,
                    ValidationErrors = new List<string> { "Failed to parse LLM response" }
                };
            }

            // Validate the decomposition
            decomposition = ValidateDecomposition(decomposition);
            
            _logger.LogInformation("Task decomposed into {Count} subtasks", decomposition.Subtasks.Count);
            return decomposition;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error decomposing task");
            return new TaskDecompositionResponse
            {
                IsValid = false,
                ValidationErrors = new List<string> { $"Error: {ex.Message}" }
            };
        }
    }

    public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var url = $"{_baseUrl}/api/tags";
            var response = await _httpClient.GetAsync(url, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<List<string>> GetAvailableModelsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var url = $"{_baseUrl}/api/tags";
            var response = await _httpClient.GetAsync(url, cancellationToken);
            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<OllamaModelsResponse>(cancellationToken);
            return result?.Models?.Select(m => m.Name).ToList() ?? new List<string>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting available models");
            return new List<string>();
        }
    }

    private string BuildDecompositionPrompt(string query)
    {
        return $@"You are a task planning AI assistant. Decompose THIS SPECIFIC research task into subtasks.

RESEARCH TASK TO DECOMPOSE: ""{query}""

IMPORTANT: Create subtasks that DIRECTLY address the query above. Do NOT use examples or create generic subtasks.

Available Agent Types:
- DataAgent: Fetches data from web, APIs, or files (tools: web_scrape, api_call, file_read)
- ReasoningAgent: Analyzes data and draws conclusions (tools: analyze, summarize, compare)
- FormatterAgent: Formats results into final output (tools: format_markdown, format_json, create_report)

CRITICAL RULES:
1. Subtask descriptions must DIRECTLY relate to the query: ""{query}""
2. Subtasks are indexed starting from 0
3. A subtask at index N can ONLY depend on subtasks with indices LESS than N (0 to N-1)
4. First subtask should gather information relevant to: ""{query}""
5. Middle subtasks should analyze that specific information
6. Last subtask should format the final answer to: ""{query}""

Return ONLY valid JSON with this exact structure (no extra text, no explanations before or after):
{{
  ""subtasks"": [
    {{
      ""description"": ""[Your description here that relates to: {query}]"",
      ""agentType"": ""DataAgent"",
      ""tools"": [""web_scrape""],
      ""dependsOn"": [],
      ""reasoning"": ""[Why this helps answer: {query}]""
    }},
    {{
      ""description"": ""[Your description here that relates to: {query}]"",
      ""agentType"": ""ReasoningAgent"",
      ""tools"": [""analyze""],
      ""dependsOn"": [0],
      ""reasoning"": ""[Why this helps answer: {query}]""
    }},
    {{
      ""description"": ""[Your description here that relates to: {query}]"",
      ""agentType"": ""FormatterAgent"",
      ""tools"": [""format_markdown""],
      ""dependsOn"": [1],
      ""reasoning"": ""[Why this helps answer: {query}]""
    }}
  ],
  ""explanation"": ""Plan to answer: {query}"",
  ""isValid"": true,
  ""validationErrors"": []
}}

NOW GENERATE THE PLAN FOR: ""{query}""";
    }

    private TaskDecompositionResponse ValidateDecomposition(TaskDecompositionResponse response)
    {
        var errors = new List<string>();

        // Check if we have subtasks
        if (response.Subtasks.Count == 0)
        {
            errors.Add("No subtasks generated");
        }

        // Check for valid agent types
        var validAgentTypes = new HashSet<string> { "DataAgent", "ReasoningAgent", "FormatterAgent" };
        foreach (var subtask in response.Subtasks)
        {
            if (!validAgentTypes.Contains(subtask.AgentType))
            {
                errors.Add($"Invalid agent type: {subtask.AgentType}");
            }
        }

        // Check for circular dependencies
        if (HasCircularDependencies(response.Subtasks))
        {
            errors.Add("Circular dependencies detected in task graph");
        }

        // Check for invalid dependency indices
        for (int i = 0; i < response.Subtasks.Count; i++)
        {
            foreach (var dep in response.Subtasks[i].DependsOn)
            {
                if (dep < 0 || dep >= response.Subtasks.Count)
                {
                    errors.Add($"Subtask {i} has invalid dependency index: {dep}");
                }
                if (dep >= i)
                {
                    errors.Add($"Subtask {i} depends on subtask {dep} which comes after it");
                }
            }
        }

        response.IsValid = errors.Count == 0;
        response.ValidationErrors = errors;
        return response;
    }

    private bool HasCircularDependencies(List<SubtaskPlan> subtasks)
    {
        var visited = new HashSet<int>();
        var recStack = new HashSet<int>();

        bool HasCycle(int node)
        {
            if (recStack.Contains(node))
                return true;

            if (visited.Contains(node))
                return false;

            visited.Add(node);
            recStack.Add(node);

            foreach (var dep in subtasks[node].DependsOn)
            {
                if (dep < 0 || dep >= subtasks.Count)
                    continue;

                if (HasCycle(dep))
                    return true;
            }

            recStack.Remove(node);
            return false;
        }

        for (int i = 0; i < subtasks.Count; i++)
        {
            if (HasCycle(i))
                return true;
        }

        return false;
    }

    // Internal DTOs for Ollama API
    private class OllamaGenerateResponse
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = string.Empty;

        [JsonPropertyName("response")]
        public string Response { get; set; } = string.Empty;

        [JsonPropertyName("done")]
        public bool Done { get; set; }
    }

    private class OllamaModelsResponse
    {
        [JsonPropertyName("models")]
        public List<OllamaModel> Models { get; set; } = new();
    }

    private class OllamaModel
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;
    }
}
