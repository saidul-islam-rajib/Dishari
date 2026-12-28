namespace Platform.ServiceDefaults.Telemetry;

public sealed class TelemetryOptions
{
    public const string Section = "Telemetry";

    public Uri? Endpoint { get; set; }

    public IList<string> Sources { get; } = [];

    public IList<string> Meters { get; } = [];
}
