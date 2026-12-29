using System.ComponentModel.DataAnnotations;

namespace Platform.Live.Infrastructure;

public sealed class HoleMapTimes
{
    public const string Section = "HoleMap";

    [Required]
    public TimeSpan? RefreshAfter { get; set; }
}
