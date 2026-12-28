using Microsoft.EntityFrameworkCore;

namespace Platform.Settings;

public sealed class KnownSetting
{
    public required string Key { get; init; }

    public required string Value { get; set; }

    public required int Version { get; set; }
}

public static class KnownSettingMapping
{
    public static ModelBuilder HasKnownSettings(this ModelBuilder model)
    {
        ArgumentNullException.ThrowIfNull(model);
        model.Entity<KnownSetting>(setting =>
        {
            setting.ToTable("KnownSettings");
            setting.HasKey(entity => entity.Key);
            setting.Property(entity => entity.Version).IsConcurrencyToken();
        });
        return model;
    }
}
