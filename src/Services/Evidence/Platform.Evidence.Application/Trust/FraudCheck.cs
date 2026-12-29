using Platform.Application;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Senders;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Trust;

namespace Platform.Evidence.Application.Trust;

public sealed record CompanyRule(IReadOnlyCollection<Guid> Riders, TimeSpan Within, int Holes, DateTimeOffset Since);

public interface IRiderPastStore
{
    Task<DateTimeOffset?> FindFirstReportAsync(Guid reporterId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PastReport>> ListAsync(Guid reporterId, DateTimeOffset since, CancellationToken cancellationToken);

    Task<IReadOnlyList<Sighting>> ListNeighboursAsync(Guid reporterId, DateTimeOffset seenAt, CancellationToken cancellationToken);

    Task<bool> HasCompanyAsync(Guid reporterId, CompanyRule rule, CancellationToken cancellationToken);
}

public sealed class FraudCheck(
    IRiderPastStore past,
    IReportStore reports,
    ISenderStore senders,
    TrustPoints points,
    ISettings settings,
    TimeProvider clock)
{
    public async Task MarkAsync(Report report, Report lead, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(lead);
        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var since = now.AddDays(-values.WholeNumber(EvidenceSettings.TrustDays));
        var rider = report.ReporterId!.Value;
        Report[] others = lead == report ? [] : [lead, .. await reports.ListJoinedAsync(lead.Id, cancellationToken)];
        var company = new CompanyRule(
            FindRidersNear(report, others, TimeSpan.FromMinutes(values.WholeNumber(EvidenceSettings.TogetherMinutes))),
            TimeSpan.FromMinutes(values.WholeNumber(EvidenceSettings.TogetherMinutes)),
            values.WholeNumber(EvidenceSettings.TogetherHoles) - 1,
            since);
        var rules = new FraudRules(
            values.WholeNumber(EvidenceSettings.FarMetres),
            values.WholeNumber(EvidenceSettings.FastestKmh),
            values.WholeNumber(EvidenceSettings.Repeats),
            TimeSpan.FromDays(values.WholeNumber(EvidenceSettings.NewRiderDays)),
            values.WholeNumber(EvidenceSettings.LowTrust));
        var known = new RiderPast(
            await senders.TrustsAnyAsync([rider], cancellationToken),
            await past.FindFirstReportAsync(rider, cancellationToken) ?? now,
            points.Count(await past.ListAsync(rider, since, cancellationToken)),
            others.Count(other => other.ReporterId == rider),
            company.Riders.Count > 0 && await past.HasCompanyAsync(rider, company, cancellationToken),
            await past.ListNeighboursAsync(rider, report.Sighting.SeenAt, cancellationToken));
        report.Mark(rules.Find(report.Sighting, known, now));
    }

    private static Guid[] FindRidersNear(Report report, IEnumerable<Report> others, TimeSpan within) =>
        [.. others
            .Where(other => (other.Sighting.SeenAt - report.Sighting.SeenAt).Duration() <= within)
            .Select(other => other.ReporterId)
            .OfType<Guid>()
            .Where(other => other != report.ReporterId)
            .Distinct()];
}
