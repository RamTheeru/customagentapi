using System.ComponentModel.DataAnnotations;

namespace AgentApi.Models;

public sealed class AgentChatRequest
{
    /// <summary>The message to send to the agent.</summary>
    /// <example>Explain dependency injection in .NET.</example>
    [Required]
    [StringLength(16000, MinimumLength = 1)]
    public string Message { get; set; } = "";
}

public sealed record AgentChatResponse(string AgentName, string ModelName, string Response);

public sealed record AgentInitializationResponse(
    string Status, string AgentName, string Description, string ModelName);

public sealed record AgentHealthResponse(
    string Status, bool OllamaConnected, bool ModelAvailable, bool AgentInitialized, string ModelName);
