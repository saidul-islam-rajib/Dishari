using System.ComponentModel.DataAnnotations;

namespace Platform.AppHost;

public sealed class LocalOptions
{
    public const string Section = "Local";

    [Range(1, 65535)]
    public int GatewayPort { get; set; }

    [Required]
    public string DatabaseImage { get; set; } = string.Empty;

    [Required]
    public string DatabaseTag { get; set; } = string.Empty;
}
