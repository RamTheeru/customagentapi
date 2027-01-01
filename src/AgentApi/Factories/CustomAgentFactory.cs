using AgentApi.Configuration;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OllamaSharp;

namespace AgentApi.Factories;

public sealed class CustomAgentFactory(
    HttpClient httpClient,
    IOptions<AgentSettings> agentSettings,
    IOptions<OllamaSettings> ollamaSettings,
    ILoggerFactory loggerFactory) : ICustomAgentFactory
{
    public AIAgent Create(string modelName)
    {
        var agent = agentSettings.Value;
        var client = new OllamaApiClient(httpClient, modelName);
        return new ChatClientAgent(client, new ChatClientAgentOptions
        {
            Name = agent.Name,
            Description = agent.Description,
            ChatOptions = new ChatOptions
            {
                Instructions = agent.Instructions,
                Temperature = ollamaSettings.Value.Temperature
            }
        }, loggerFactory);
    }
}
