using Platform.Dangers.Catalog;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Infrastructure.Dangers;

public static class DangerRuleFile
{
    public static DangerRules Read() => new(CatalogFiles.Read<HoleMapLimits>(CatalogFiles.HoleMap));
}
