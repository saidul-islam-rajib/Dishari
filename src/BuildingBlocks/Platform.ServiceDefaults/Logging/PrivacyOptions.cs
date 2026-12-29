using System.ComponentModel.DataAnnotations;

namespace Platform.ServiceDefaults.Logging;

public sealed class PrivacyOptions
{
    public const string Section = "Privacy";

    [Required]
    public string Replacement { get; set; } = string.Empty;

    [MinLength(1)]
    public IList<string> Patterns { get; } = [];
}
