using System.Text.Json.Serialization;

namespace Platform.Live.Domain;

public sealed record TimeLimits(int Default, int Minimum, int Maximum)
{
    [JsonIgnore]
    public bool AreComplete => Minimum > 0 && Minimum <= Default && Default <= Maximum;

    public bool Allow(int value) => value >= Minimum && value <= Maximum;
}
