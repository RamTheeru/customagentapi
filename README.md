# Ollama Agent API

A .NET 8 Web API that creates a Microsoft Agent Framework agent backed by an
Ollama model through the [Ollama Integration API](https://github.com/RamTheeru/local-llm-api-agent).
Each chat is independent: this example does not retain conversation history.

**Support:** .NET 8 reached the end of standard support in November 2026.
This project targets it as requested; use a supported .NET release or arrange
appropriate extended support before production deployment.

## Requirements and setup

1. Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
2. Start the Ollama Integration API and its Ollama server, and install the
   desired model on that server. Verify that the wrapper's
   `GET /api/ollama/models` returns the model. The wrapper must be reachable
   from this API; its native Ollama server does not need to be directly exposed.
3. Edit `src/AgentApi/appsettings.json`: set `OllamaSettings:BaseUrl` to the
   wrapper's base URL (not the native Ollama URL), `ModelName` to an installed
   model, optional `Temperature` (0–2) and `TimeoutSeconds`, plus the agent's
   name, description, and instructions. Environment variables such as
   `OllamaSettings__BaseUrl` can override these settings. Restart the API after
   changes; it uses a startup configuration snapshot.
4. Open `AgentApi.sln` in Visual Studio, or run `dotnet build AgentApi.sln`
   from the repository root. To run the API, use
   `dotnet run --project src/AgentApi/AgentApi.csproj --urls http://localhost:5000`.
   The project and pinned package references are already included; do not
   create a second project. To add them to a new project instead:

   ```sh
   dotnet add package Microsoft.Agents.AI --version 1.28.0
   dotnet add package OllamaSharp --version 5.5.0
   dotnet add package Swashbuckle.AspNetCore --version 6.9.0
   dotnet add package System.Text.Json --version 10.0.16
   ```

5. Open <http://localhost:5000/swagger>, expand each endpoint, and choose
   **Try it out**. Check health, initialize, then chat. Swagger is enabled in
   all environments for this sample; restrict it and add authentication,
   authorization, TLS, rate limits, and network controls before public use.

## API examples

```sh
curl http://localhost:5000/api/agents/health
curl -X POST http://localhost:5000/api/agents/initialize
curl -X POST http://localhost:5000/api/agents/chat \
  -H 'Content-Type: application/json' \
  -d '{"message":"Explain dependency injection in .NET."}'
```

An initialized agent returns `{"status":"initialized","agentName":"CustomerSupportAgent","description":"An AI assistant that helps customers.","modelName":"qwen3.5:2b"}`.
A chat response has the form
`{"agentName":"CustomerSupportAgent","modelName":"qwen3.5:2b","response":"Dependency injection supplies dependencies to a class..."}`;
the generated text varies. Health reports `status`, `ollamaConnected`,
`modelAvailable`, `agentInitialized`, and `modelName`. It queries the
wrapper's model list on every call; HTTP 503 means the wrapper or model is unavailable.
Initialization also checks availability and is idempotent. Chat before
initialization returns 409, invalid input returns 400, an upstream failure
returns 503, and a model request timeout returns 504.

## How it works

```text
Swagger / API client -> AgentsController -> AgentService
                          |                    |
                          |             CustomAgentFactory
                          |                    |
                          +-> wrapper /api/ollama/models
                          +-> OllamaApiClient (IChatClient)
                                    |
                            wrapper /api/ollama/chat -> Ollama -> model
```

`Program.cs` validates configuration at startup and registers a DI-owned
`HttpClient` with no independent timeout. Health and initialization query the
wrapper's model list; initialization uses the matching installed model name
when creating an `OllamaApiClient`. A handler routes its chat requests to the
wrapper's chat endpoint. The factory uses that client to create a Microsoft
Agent Framework `ChatClientAgent`, supplying
name, description, configured instructions, and temperature through
`ChatClientAgentOptions`/`ChatOptions`. The framework supplies the instructions
as system context when executing each run; they are not appended to user text.
The singleton service lazily creates one agent on explicit initialization,
serialized across concurrent requests. Initialization validates availability
but does not load or warm up the model. Chat executes the agent asynchronously,
propagates cancellation and applies a configured timeout. The health endpoint
is a connectivity/model inventory check, not a model inference test.

Configuration classes are under `Configuration/`, the agent construction
boundary is in `Factories/`, API orchestration is in `Services/`, request and
response types are in `Models/`, endpoints are in `Controllers/`, and Swagger
examples are in `Swagger/`. The source files are the complete implementation.

Agent Framework 1.28.0 contains a .NET 8 target; OllamaSharp 5.5.0 implements
the compatible `IChatClient` integration. Later versions may change their
target frameworks or APIs. Top-p and output-token settings are intentionally
not configured. The explicit `System.Text.Json` reference updates a transitive
dependency to a patched release.

For a local integration check without downloading a model, build the project
and run `python3 tests/integration_test.py`. The test uses a local wrapper
protocol stub; it is not a substitute for testing against a real model.

## Extending and deploying

Only one configured agent and model are implemented. For multiple agents or
models, use named configurations and a bounded registry of client/agent pairs;
never share one user's conversation state with another. To retain history,
introduce Agent Framework sessions and a persistent, access-controlled session
store; the present API creates no shared history. Tools can be added via
Agent Framework chat options, with validation and approval for side effects.
In Docker, use a .NET 8 runtime image and a wrapper URL reachable from the
container (`localhost` inside a container refers to that container). For
Azure, provide configuration via environment variables, deploy a reachable
wrapper and Ollama service with appropriate compute/networking, and protect
the APIs and their configuration. Neither Docker nor Azure deployment is implemented here.
