using AgentApi.Configuration;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OllamaSharp;

namespace AgentApi.Factories;

public sealed class CustomAgentFactory(
    OllamaApiClient client,
    IOptions<AgentSettings> agentSettings,
    IOptions<OllamaSettings> ollamaSettings,
    ILoggerFactory loggerFactory) : ICustomAgentFactory
{
    public AIAgent Create()
    {
        var agent = agentSettings.Value;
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
