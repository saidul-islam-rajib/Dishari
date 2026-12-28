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

    public IList<string> TrustedProxies { get; } = [];

    [Required]
    public string SettingsService { get; set; } = string.Empty;

    [Required]
    public string SettingsPath { get; set; } = string.Empty;

    [Required]
    public string KeysService { get; set; } = string.Empty;

    [Required]
    public string KeysPath { get; set; } = string.Empty;

    [Required]
    public TimeSpan? RefreshSettingsAfter { get; set; }

    [Required]
    public TimeSpan? AnswerWithin { get; set; }

    [Required]
    public TimeSpan? CountWithin { get; set; }

    [Range(1, long.MaxValue)]
    public long LargestBody { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (TrustedProxies.Any(network => !IPNetwork.TryParse(network, out _)))
        {
            yield return new ValidationResult("A proxy is written as address/length.", [nameof(TrustedProxies)]);
        }
    }
}

internal sealed class ServiceAddresses(IConfiguration configuration)
{
    public Uri Find(string service) =>
        Uri.TryCreate(configuration[$"services:{service}:http:0"], UriKind.Absolute, out var address)
            ? address
            : throw new InvalidOperationException($"The address services:{service}:http:0 is missing.");
}
