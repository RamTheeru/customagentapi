using System.ComponentModel.DataAnnotations;

namespace AgentApi.Configuration;

public sealed class OllamaSettings
{
    public const string SectionName = "OllamaSettings";

    [Required]
    public string BaseUrl { get; set; } = "";

    [Required]
    public string ModelName { get; set; } = "";

    [Range(0.0, 2.0)]
    public float? Temperature { get; set; }

    [Range(1, 1800)]
    public int TimeoutSeconds { get; set; } = 120;
}
