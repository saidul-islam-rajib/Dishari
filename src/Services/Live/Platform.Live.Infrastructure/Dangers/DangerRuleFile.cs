using Platform.Live.Domain.Dangers;

namespace Platform.Live.Infrastructure.Dangers;

public static class DangerRuleFile
{
    private const string Resource = "hole-map.json";

    public static DangerRules Read() => new(HoleMapFiles.Read<HoleMapLimits>(Resource));
}
