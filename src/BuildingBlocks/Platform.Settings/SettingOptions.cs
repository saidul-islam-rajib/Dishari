using System.ComponentModel.DataAnnotations;

namespace Platform.Settings;

public sealed class SettingOptions
{
    public const string Section = "Settings";

    [Required]
    public TimeSpan? RefreshAfter { get; set; }
}
