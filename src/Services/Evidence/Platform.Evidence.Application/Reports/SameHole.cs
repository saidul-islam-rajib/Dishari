using Platform.Application;
using Platform.Dangers;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Domain.Reports;

namespace Platform.Evidence.Application.Reports;

public sealed record PlaceBox(double South, double West, double North, double East)
{
    public static PlaceBox Around(Place place, int metres)
    {
        ArgumentNullException.ThrowIfNull(place);
        var latitude = metres / Place.MetresPerDegree;
        var longitude = latitude / Math.Cos(double.DegreesToRadians(place.Latitude));
        return new PlaceBox(
            place.Latitude - latitude, place.Longitude - longitude, place.Latitude + latitude, place.Longitude + longitude);
    }
}

public sealed class SameHole(IReportStore reports, HoleProof proof, ISettings settings)
{
    public async Task<Report> JoinAsync(Report report, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        var metres = (await settings.ReadAsync(cancellationToken)).WholeNumber(EvidenceSettings.JoinMetres);
        var box = PlaceBox.Around(report.Spot, metres);
        await reports.WaitForPlaceAsync(box, cancellationToken);
        var lead = (await reports.ListOpenHolesAsync(box, cancellationToken))
            .Where(hole => hole.IsSameHoleAs(report.Sighting, metres))
            .MinBy(hole => hole.MetresTo(report.Sighting));

        if (lead is null)
        {
            return report;
        }

        report.JoinTo(lead);

        if (lead.State == ReportState.Approved)
        {
            await proof.AddAsync(report, lead.Id.Value, cancellationToken);
        }

        return lead;
    }

    public async Task FollowAsync(Report lead, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lead);

        foreach (var report in await reports.ListJoinedAsync(lead.Id, cancellationToken))
        {
            report.Follow(lead);
        }
    }
}
