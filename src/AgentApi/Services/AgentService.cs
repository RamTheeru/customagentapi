using AgentApi.Configuration;
using AgentApi.Factories;
using AgentApi.Models;
using Microsoft.Agents.AI;
using Microsoft.Extensions.Options;
using OllamaSharp;
using OllamaSharp.Models.Exceptions;

namespace AgentApi.Services;

public sealed class AgentService(
    ICustomAgentFactory factory,
    OllamaApiClient client,
    IOptions<AgentSettings> agentOptions,
    IOptions<OllamaSettings> ollamaOptions,
    ILogger<AgentService> logger)
{
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
    private AIAgent? _agent;
    private readonly AgentSettings _agentSettings = agentOptions.Value;
    private readonly OllamaSettings _ollamaSettings = ollamaOptions.Value;

    public bool IsInitialized => Volatile.Read(ref _agent) is not null;

    public async Task<AgentHealthResponse> HealthAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(_ollamaSettings.TimeoutSeconds));
        try
        {
            var models = await client.ListLocalModelsAsync(timeout.Token);
            var available = models.Any(model => ModelMatches(model.Name, _ollamaSettings.ModelName));
            return new(available ? "healthy" : "model_unavailable", true, available, IsInitialized, _ollamaSettings.ModelName);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Ollama health check timed out");
        }
        catch (Exception ex) when (ex is HttpRequestException or OllamaException)
        {
            logger.LogWarning(ex, "Ollama health check failed");
        }
        catch (System.Text.Json.JsonException ex)
        {
            logger.LogWarning(ex, "Ollama returned an invalid health response");
        }
        return new("ollama_unavailable", false, false, IsInitialized, _ollamaSettings.ModelName);
    }

    public async Task<AgentInitializationResponse> InitializeAsync(CancellationToken cancellationToken)
    {
        await _initializationLock.WaitAsync(cancellationToken);
        try
        {
            if (_agent is null)
            {
                var health = await HealthAsync(cancellationToken);
                if (!health.OllamaConnected)
                    throw new AgentUnavailableException("Ollama is unavailable.");
                if (!health.ModelAvailable)
                    throw new ModelUnavailableException("The configured model is not available.");

                Volatile.Write(ref _agent, factory.Create());
                logger.LogInformation("Initialized agent {AgentName} for model {ModelName}", _agentSettings.Name, _ollamaSettings.ModelName);
            }
            return new("initialized", _agentSettings.Name, _agentSettings.Description, _ollamaSettings.ModelName);
        }
        finally
        {
            _initializationLock.Release();
        }
    }

    public async Task<AgentChatResponse> ChatAsync(string message, CancellationToken cancellationToken)
    {
        var agent = Volatile.Read(ref _agent) ?? throw new AgentNotInitializedException();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(_ollamaSettings.TimeoutSeconds));
        try
        {
            var result = await agent.RunAsync(message, cancellationToken: timeout.Token);
            return new(_agentSettings.Name, _ollamaSettings.ModelName, result.Text);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AgentTimeoutException();
        }
    }

    private static bool ModelMatches(string? actual, string configured)
    {
        static string Normalize(string name)
        {
            if (name.LastIndexOf(':') <= name.LastIndexOf('/'))
                name += ":latest";
            var parts = name.Split('/');
            return parts.Length switch
            {
                1 => $"registry.ollama.ai/library/{name}",
                2 => $"registry.ollama.ai/{name}",
                _ => name
            };
        }
        return actual is not null && string.Equals(Normalize(actual), Normalize(configured), StringComparison.Ordinal);
    }
}

public sealed class AgentUnavailableException(string message) : Exception(message);
public sealed class ModelUnavailableException(string message) : Exception(message);
public sealed class AgentNotInitializedException : Exception;
public sealed class AgentTimeoutException : Exception;
