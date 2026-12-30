using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Domain.Finds;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Evidence.Infrastructure.Reports;

public sealed class ReportStore(EvidenceContext context) : IReportStore
{
    private const double CellDegrees = 0.01;

    private const string OpenHoles =
        """
        SELECT report.id AS "Value"
        FROM reports AS report
        WHERE report.lead_id IS NULL
            AND report.spot_latitude BETWEEN {0} AND {1}
            AND report.spot_longitude BETWEEN {2} AND {3}
            AND (report.state = 'Waiting' OR (report.state = 'Approved' AND NOT EXISTS (
                SELECT 1
                FROM known_holes AS hole
                WHERE hole.hole_id = report.id AND hole.gone)))
        ORDER BY report.id
        FOR UPDATE OF report
        """;

    public Task<Report?> FindAsync(ReportId id, CancellationToken cancellationToken) =>
        context.Reports.FirstOrDefaultAsync(report => report.Id == id, cancellationToken);

    public Task WaitForTurnAsync(Guid reporterId, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({$"report {reporterId}"}, 0))", cancellationToken);

    public async Task WaitForPlaceAsync(PlaceBox box, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(box);

        for (var row = Cell(box.South); row <= Cell(box.North); row++)
        {
            for (var column = Cell(box.West); column <= Cell(box.East); column++)
            {
                await context.Database.ExecuteSqlAsync(
                    $"SELECT pg_advisory_xact_lock(hashtextextended({$"reports at {row} {column}"}, 0))", cancellationToken);
            }
        }
    }

    public async Task<IReadOnlyList<Report>> ListOpenHolesAsync(PlaceBox box, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(box);
        var found = await context.Database.SqlQueryRaw<Guid>(OpenHoles, box.South, box.North, box.West, box.East)
            .ToListAsync(cancellationToken);
        ReportId[] ids = [.. found.Select(ReportId.From)];
        return ids.Length == 0
            ? []
            : await context.Reports.Where(report => ids.Contains(report.Id)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Report>> ListJoinedAsync(ReportId lead, CancellationToken cancellationToken) =>
        await context.Reports
            .Where(report => report.LeadId == lead)
            .OrderBy(report => report.Sighting.SeenAt)
            .ToListAsync(cancellationToken);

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

    public async Task<IReadOnlyList<Report>> ListUnansweredAsync(
        Guid reporterId, int size, CancellationToken cancellationToken) =>
        await context.Reports.AsNoTracking()
            .Where(report => report.ReporterId == reporterId
                && report.State == ReportState.Waiting
                && report.Find != null
                && report.Answer == null)
            .OrderByDescending(report => report.SentAt).ThenBy(report => report.Id)
            .Take(size)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<JudgedFind>> ListJudgedAsync(int model, CancellationToken cancellationToken) =>
        await context.Reports
            .Where(report => report.Find != null && report.Find.Model == model
                && (report.State == ReportState.Approved || report.State == ReportState.Rejected))
            .Select(report => new JudgedFind(report.Find!.Certainty, report.State == ReportState.Approved))
            .ToListAsync(cancellationToken);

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

    private static int Cell(double degrees) => (int)Math.Floor(degrees / CellDegrees);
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
        builder.ComplexProperty(report => report.Spot, spot =>
        {
            spot.Ignore(place => place.IsReal);
            spot.Property(place => place.Latitude).HasColumnName("spot_latitude");
            spot.Property(place => place.Longitude).HasColumnName("spot_longitude");
        });
        builder.ComplexProperty(report => report.Find);
        builder.HasOne<Report>().WithMany().HasForeignKey(report => report.LeadId);
        builder.Property(report => report.State).HasConversion<string>();
        builder.Property(report => report.Answer).HasConversion<string>();
        builder.Property(report => report.Hole!).HasJson().IsRequired(false);
        builder.PrimitiveCollection(report => report.Files);
        builder.PrimitiveCollection(report => report.Signs).ElementType(sign => sign.HasConversion<string>());
        builder.HasIndex(report => report.Files).HasMethod("gin");
        builder.HasIndex(report => report.SentAt).HasFilter("lead_id IS NULL AND (state = 'Waiting' OR needs_second_look)");
        builder.HasIndex(report => report.DoubtedAt).HasFilter("doubted_at IS NOT NULL");
        builder.HasIndex(report => new { report.ReporterId, report.SentAt });
    }
}
