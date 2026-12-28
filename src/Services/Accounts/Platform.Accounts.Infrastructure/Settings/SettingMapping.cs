using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Accounts.Domain.Settings;
using Platform.Application;
using Platform.Persistence;

namespace Platform.Accounts.Infrastructure.Settings;

internal sealed class SettingMapping : IEntityTypeConfiguration<Setting>
{
    public void Configure(EntityTypeBuilder<Setting> builder)
    {
        builder.Property(setting => setting.Key).HasMaxLength(SettingKey.MaximumLength);
        builder.HasIndex(setting => setting.Key).IsUnique();
        builder.Property(setting => setting.Audience).HasConversion<string>();
        builder.Property(setting => setting.Rules).HasJson();
        builder.Property(setting => setting.Texts).HasJson();
    }
}

internal sealed class SettingChangeMapping : IEntityTypeConfiguration<SettingChange>
{
    public void Configure(EntityTypeBuilder<SettingChange> builder)
    {
        builder.HasIndex(change => new { change.SettingId, change.Version }).IsUnique();
        builder.HasOne<Setting>().WithMany().HasForeignKey(change => change.SettingId);
        builder.Property(change => change.Reason).HasMaxLength(AuditSubject.MaximumReasonLength);
    }
}
