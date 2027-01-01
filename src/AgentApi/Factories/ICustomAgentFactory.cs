using Microsoft.Agents.AI;

namespace AgentApi.Factories;

public interface ICustomAgentFactory
{
    AIAgent Create(string modelName);
}
