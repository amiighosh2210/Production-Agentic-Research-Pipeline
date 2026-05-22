using Core.Models.Planning;

namespace Core.Interfaces;

/// <summary>
/// Interface for communicating with Ollama LLM for task decomposition.
/// </summary>
public interface IOllamaClient
{
    /// <summary>
    /// Decompose a research task into subtasks with dependencies.
    /// </summary>
    Task<TaskDecompositionResponse> DecomposeTaskAsync(TaskDecompositionRequest request, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Check if Ollama service is available.
    /// </summary>
    Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Get list of available models.
    /// </summary>
    Task<List<string>> GetAvailableModelsAsync(CancellationToken cancellationToken = default);
}
