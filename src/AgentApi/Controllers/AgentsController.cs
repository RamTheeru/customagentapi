using System.Text.Json;
using AgentApi.Models;
using AgentApi.Services;
using Microsoft.AspNetCore.Mvc;
using OllamaSharp.Models.Exceptions;

namespace AgentApi.Controllers;

[ApiController]
[Route("api/agents")]
[Produces("application/json")]
public sealed class AgentsController(AgentService service, ILogger<AgentsController> logger) : ControllerBase
{
    /// <summary>Initialize the configured agent once the Ollama model is available.</summary>
    /// <response code="200">The agent is initialized.</response>
    /// <response code="503">Ollama or the configured model is unavailable.</response>
    [HttpPost("initialize")]
    [ProducesResponseType<AgentInitializationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<AgentInitializationResponse>> Initialize(CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await service.InitializeAsync(cancellationToken));
        }
        catch (AgentUnavailableException ex)
        {
            return Problem(statusCode: 503, title: ex.Message);
        }
        catch (ModelUnavailableException ex)
        {
            return Problem(statusCode: 503, title: ex.Message);
        }
    }

    /// <summary>Send a stateless message to the initialized agent.</summary>
    /// <response code="200">The generated response.</response>
    /// <response code="400">The message is invalid.</response>
    /// <response code="409">The agent has not been initialized.</response>
    /// <response code="503">Ollama could not process the request.</response>
    /// <response code="504">The model request timed out.</response>
    [HttpPost("chat")]
    [ProducesResponseType<AgentChatResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    public async Task<ActionResult<AgentChatResponse>> Chat(AgentChatRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await service.ChatAsync(request.Message, cancellationToken));
        }
        catch (AgentNotInitializedException)
        {
            return Problem(statusCode: 409, title: "Initialize the agent before chatting.");
        }
        catch (AgentTimeoutException)
        {
            return Problem(statusCode: 504, title: "The model request timed out.");
        }
        catch (Exception ex) when (ex is HttpRequestException or OllamaException or JsonException)
        {
            logger.LogWarning(ex, "Ollama chat request failed");
            return Problem(statusCode: 503, title: "Ollama could not process the request.");
        }
    }

    /// <summary>Check Ollama connectivity and whether the configured model is installed.</summary>
    /// <response code="200">Ollama is reachable and the model is installed.</response>
    /// <response code="503">Ollama or the model is unavailable.</response>
    [HttpGet("health")]
    [ProducesResponseType<AgentHealthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<AgentHealthResponse>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<AgentHealthResponse>> Health(CancellationToken cancellationToken)
    {
        var health = await service.HealthAsync(cancellationToken);
        return StatusCode(health.OllamaConnected && health.ModelAvailable ? 200 : 503, health);
    }
}
