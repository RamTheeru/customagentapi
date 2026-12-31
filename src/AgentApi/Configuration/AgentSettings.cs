using System.ComponentModel.DataAnnotations;

namespace AgentApi.Configuration;

public sealed class AgentSettings
{
    public const string SectionName = "AgentSettings";

    [Required]
    public string Name { get; set; } = "";

    [Required]
    public string Description { get; set; } = "";

    [Required]
    public string Instructions { get; set; } = "";
}
