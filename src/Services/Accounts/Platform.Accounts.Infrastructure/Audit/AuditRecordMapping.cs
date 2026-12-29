using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Application;

namespace Platform.Accounts.Infrastructure.Audit;

internal sealed class AuditRecordMapping : IEntityTypeConfiguration<AuditRecord>
{
    public void Configure(EntityTypeBuilder<AuditRecord> builder)
    {
        builder.HasIndex(record => new { record.By, record.Id });
        builder.HasIndex(record => new { record.Target, record.Id });
        builder.Property(record => record.Reason).HasMaxLength(AuditSubject.MaximumReasonLength);
    }
}
