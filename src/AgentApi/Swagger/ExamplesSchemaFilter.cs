using AgentApi.Models;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace AgentApi.Swagger;

public sealed class ExamplesSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type == typeof(AgentChatRequest))
            schema.Example = new OpenApiObject { ["message"] = new OpenApiString("Explain dependency injection in .NET.") };
        else if (context.Type == typeof(AgentChatResponse))
            schema.Example = new OpenApiObject
            {
                ["agentName"] = new OpenApiString("CustomerSupportAgent"),
                ["modelName"] = new OpenApiString("llama3.1:8b"),
                ["response"] = new OpenApiString("Dependency injection supplies an object's dependencies from the outside.")
            };
        else if (context.Type == typeof(AgentInitializationResponse))
            schema.Example = new OpenApiObject
            {
                ["status"] = new OpenApiString("initialized"),
                ["agentName"] = new OpenApiString("CustomerSupportAgent"),
                ["description"] = new OpenApiString("An AI assistant that helps customers."),
                ["modelName"] = new OpenApiString("llama3.1:8b")
            };
        else if (context.Type == typeof(AgentHealthResponse))
            schema.Example = new OpenApiObject
            {
                ["status"] = new OpenApiString("healthy"),
                ["ollamaConnected"] = new OpenApiBoolean(true),
                ["modelAvailable"] = new OpenApiBoolean(true),
                ["agentInitialized"] = new OpenApiBoolean(true),
                ["modelName"] = new OpenApiString("llama3.1:8b")
            };
    }
}
