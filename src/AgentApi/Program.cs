using System.Reflection;
using AgentApi.Configuration;
using AgentApi.Factories;
using AgentApi.Services;
using AgentApi.Swagger;
using Microsoft.Extensions.Options;
using OllamaSharp;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<OllamaSettings>()
    .Bind(builder.Configuration.GetSection(OllamaSettings.SectionName))
    .ValidateDataAnnotations()
    .Validate(settings => Uri.TryCreate(settings.BaseUrl, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && string.IsNullOrEmpty(uri.UserInfo)
        && string.IsNullOrEmpty(uri.Query)
        && string.IsNullOrEmpty(uri.Fragment), "BaseUrl must be an absolute HTTP(S) URL without credentials, query, or fragment.")
    .Validate(settings => !string.IsNullOrWhiteSpace(settings.ModelName), "ModelName is required.")
    .ValidateOnStart();
builder.Services.AddOptions<AgentSettings>()
    .Bind(builder.Configuration.GetSection(AgentSettings.SectionName))
    .ValidateDataAnnotations()
    .Validate(settings => !string.IsNullOrWhiteSpace(settings.Name)
        && !string.IsNullOrWhiteSpace(settings.Description)
        && !string.IsNullOrWhiteSpace(settings.Instructions), "Agent name, description, and instructions are required.")
    .ValidateOnStart();

builder.Services.AddSingleton(sp =>
{
    var settings = sp.GetRequiredService<IOptions<OllamaSettings>>().Value;
    return new HttpClient { BaseAddress = new Uri(settings.BaseUrl), Timeout = Timeout.InfiniteTimeSpan };
});
builder.Services.AddSingleton(sp => new OllamaApiClient(
    sp.GetRequiredService<HttpClient>(), sp.GetRequiredService<IOptions<OllamaSettings>>().Value.ModelName));
builder.Services.AddSingleton<ICustomAgentFactory, CustomAgentFactory>();
builder.Services.AddSingleton<AgentService>();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler(options => { });
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new() { Title = "Ollama Agent API", Version = "v1" });
    options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml"));
    options.SchemaFilter<ExamplesSchemaFilter>();
});

var app = builder.Build();
app.UseExceptionHandler();
app.UseSwagger();
app.UseSwaggerUI();
app.MapControllers();
app.Run();

public partial class Program;
