using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Evidence.Infrastructure.Reports;

public sealed class ReportStore(EvidenceContext context) : IReportStore
{
    public Task<Report?> FindAsync(ReportId id, CancellationToken cancellationToken) =>
        context.Reports.FirstOrDefaultAsync(report => report.Id == id, cancellationToken);

    public Task WaitForTurnAsync(Guid reporterId, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({$"report {reporterId}"}, 0))", cancellationToken);

    public async Task<IReadOnlyList<DateTimeOffset>> ListTimesAsync(
        Guid reporterId, DateTimeOffset since, CancellationToken cancellationToken) =>
        await context.Reports
            .Where(report => report.ReporterId == reporterId && report.SentAt > since)
            .OrderBy(report => report.SentAt)
            .Select(report => report.SentAt)
            .ToListAsync(cancellationToken);

    public Task<bool> UsesAnyAsync(IReadOnlyCollection<Guid> files, CancellationToken cancellationToken) =>
        context.Reports.AnyAsync(report => report.Files.Any(file => files.Contains(file)), cancellationToken);

    public async Task<IReadOnlyList<Upload>> ListFilesAsync(
        IReadOnlyCollection<Guid> files, CancellationToken cancellationToken)
    {
        UploadId[] ids = [.. files.Select(UploadId.From)];
        return ids.Length == 0
            ? []
            : await context.Uploads.AsNoTracking().Where(upload => ids.Contains(upload.Id)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Report>> ListOfAsync(
        Guid reporterId, Guid? after, int size, CancellationToken cancellationToken)
    {
        var own = context.Reports.AsNoTracking().Where(report => report.ReporterId == reporterId);
        var last = after is { } id ? new ReportId(id) : default;
        return await own
            .Where(report => after == null
                || own.Any(other => other.Id == last && other.SentAt > report.SentAt))
            .OrderByDescending(report => report.SentAt)
            .Take(size)
            .ToListAsync(cancellationToken);
    }

    public async Task ForgetReporterAsync(Guid reporterId, CancellationToken cancellationToken)
    {
        await foreach (var report in context.Reports
            .Where(report => report.ReporterId == reporterId).AsAsyncEnumerable().WithCancellation(cancellationToken))
        {
            report.ForgetReporter();
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    public void Add(Report report) => context.Reports.Add(report);
}

internal static class ReportLimitFile
{
    private const string Resource = "reports.json";

    public static ReportLimits Read() => CatalogFiles.Read<ReportLimits>(Assembly.GetExecutingAssembly(), Resource);
}

internal sealed class ReportMapping : IEntityTypeConfiguration<Report>
{
    public void Configure(EntityTypeBuilder<Report> builder)
    {
        builder.ComplexProperty(
            report => report.Sighting, sighting => sighting.Property(part => part.Height).HasConversion<string>());
        builder.Property(report => report.State).HasConversion<string>();
        builder.Property(report => report.Hole!).HasJson().IsRequired(false);
        builder.PrimitiveCollection(report => report.Files);
        builder.HasIndex(report => report.Files).HasMethod("gin");
        builder.HasIndex(report => report.SentAt).HasFilter("state = 'Waiting' OR needs_second_look");
        builder.HasIndex(report => new { report.ReporterId, report.SentAt });
    }
}
