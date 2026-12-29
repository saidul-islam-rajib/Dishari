using System.ComponentModel.DataAnnotations;

namespace Platform.AppHost;

public sealed class LocalOptions
{
    public const string Section = "Local";

    [Range(1, 65535)]
    public int GatewayPort { get; set; }

    public string GatewayAddress => new UriBuilder(Uri.UriSchemeHttp, "localhost", GatewayPort).Uri.ToString();

    public string ExtraCertificates { get; set; } = string.Empty;

    public string OwnerSetupCode { get; set; } = string.Empty;

    [Required]
    public string DatabaseImage { get; set; } = string.Empty;

    [Required]
    public string DatabaseTag { get; set; } = string.Empty;

    [Required]
    public string StorageImage { get; set; } = string.Empty;

    [Required]
    public string StorageTag { get; set; } = string.Empty;
}
