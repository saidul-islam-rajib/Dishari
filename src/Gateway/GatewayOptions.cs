using System.ComponentModel.DataAnnotations;
using System.Net;

namespace Platform.Gateway;

internal sealed class GatewayOptions : IValidatableObject
{
    public const string Section = "Gateway";

    [MinLength(1)]
    public IList<string> Services { get; } = [];

    [Required]
    public string PagesService { get; set; } = string.Empty;

    public IList<string> HiddenPaths { get; } = [];

    public IList<string> PathsForOldApps { get; } = [];

    public IList<string> TrustedProxies { get; } = [];

    [Required]
    public string SettingsService { get; set; } = string.Empty;

    [Required]
    public string SettingsPath { get; set; } = string.Empty;

    [Required]
    public TimeSpan? RefreshSettingsAfter { get; set; }

    [Required]
    public TimeSpan? AnswerWithin { get; set; }

    [Required]
    public TimeSpan? CountWithin { get; set; }

    [Range(1, long.MaxValue)]
    public long LargestBody { get; set; }

    public Dictionary<string, long> LargerBodies { get; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (TrustedProxies.Any(network => !IPNetwork.TryParse(network, out _)))
        {
            yield return new ValidationResult("A proxy is written as address/length.", [nameof(TrustedProxies)]);
        }

        if (LargerBodies.Any(body => !body.Key.StartsWith('/') || body.Value <= LargestBody))
        {
            yield return new ValidationResult("A larger body needs a path and more bytes than the others.", [nameof(LargerBodies)]);
        }
    }
}
