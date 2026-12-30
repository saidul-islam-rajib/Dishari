using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Trust;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Rides;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Rides;

public sealed record KeptPicture(Guid Id, string ContentType, long Bytes);

public sealed class FoundHoles(
    IRideStore rides,
    IUploadStore uploads,
    IReportStore reports,
    ReportRules rules,
    RideLimits limits,
    SameHole holes,
    FraudCheck fraud,
    ISettings settings,
    IUnitOfWork work,
    TimeProvider clock)
{
    public async Task<IReadOnlyList<Guid>> ListAsync(Guid videoId, CancellationToken cancellationToken) =>
        await FindRideAsync(videoId, cancellationToken) is { } ride
            ? [.. List(ride).Where(hole => hole.VideoId == videoId).Select(hole => hole.Id)]
            : [];

    public Task<Result<Unit>> AddAsync(
        Guid videoId, Guid holeId, IReadOnlyCollection<KeptPicture> cut, string checkedBy, CancellationToken cancellationToken) =>
        work.ExecuteAsync<Unit>(
            async token =>
            {
                if (await FindRideAsync(videoId, token) is { } ride)
                {
                    await AddAsync(ride, List(ride).Single(hole => hole.Id == holeId), cut, checkedBy, token);
                }

                return Unit.Value;
            },
            keepChangesOnFailure: false,
            cancellationToken);

    private async Task AddAsync(
        Ride ride, RideHole hole, IReadOnlyCollection<KeptPicture> cut, string checkedBy, CancellationToken cancellationToken)
    {
        await reports.WaitForTurnAsync(ride.CollectorId, cancellationToken);
        var id = new ReportId(hole.Id);

        if (await reports.FindAsync(id, cancellationToken) is not null)
        {
            return;
        }

        var now = clock.GetUtcNow();
        var pictures = hole.Pictures.Join(cut, wanted => wanted.Id, picture => picture.Id, (_, picture) => picture).ToArray();

        foreach (var picture in pictures)
        {
            if (await uploads.FindAsync(new UploadId(picture.Id), cancellationToken) is null)
            {
                var copy = new CheckedCopy(picture.ContentType, picture.Bytes, checkedBy);
                uploads.Add(Upload.CutFrom(hole.VideoId!.Value, new UploadId(picture.Id), ride.CollectorId, copy, now));
            }
        }

        if (pictures.Length == 0 || hole.Sighting is not { } sighting || !rules.Check(sighting, pictures.Length).Succeeded)
        {
            return;
        }

        if (await FindSameAsync(ride, hole, sighting, cancellationToken) is { } same)
        {
            same.MeetSameHole(hole.Find);
            return;
        }

        var report = new Report(id, ride.CollectorId, sighting, [.. pictures.Select(picture => picture.Id)], now, hole.Find);
        var lead = await holes.JoinAsync(report, cancellationToken);
        await fraud.MarkAsync(report, lead, cancellationToken);
        reports.Add(report);
    }

    private async Task<Report?> FindSameAsync(Ride ride, RideHole hole, Sighting sighting, CancellationToken cancellationToken)
    {
        var metres = (await settings.ReadAsync(cancellationToken)).WholeNumber(EvidenceSettings.JoinMetres);
        var spot = new Place(sighting.Latitude, sighting.Longitude);
        var near = List(ride).Where(other => other.Id != hole.Id
            && other.Sighting is { } seen && new Place(seen.Latitude, seen.Longitude).MetresTo(spot) <= metres);

        foreach (var other in near)
        {
            if (await reports.FindAsync(new ReportId(other.Id), cancellationToken) is { } report
                && report.IsSameHoleAs(sighting, metres))
            {
                return report;
            }
        }

        return null;
    }

    private IEnumerable<RideHole> List(Ride ride)
    {
        var track = new RideTrack(ride.Points, limits.LongestGapMs);
        return ride.Bumps
            .Select(bump => new RideHole(
                bump.Id, bump.VideoId, bump.Pictures, See(ride, limits.TypeOf(bump.Felt), track.PointAt(bump.Felt.AtMs)), null))
            .Concat(ride.Finds.Select(find => new RideHole(
                find.Id, find.VideoId, find.Pictures, See(ride, find.Type, find.Point), find.Found)));
    }

    private async Task<Ride?> FindRideAsync(Guid videoId, CancellationToken cancellationToken) =>
        await uploads.FindAsync(new UploadId(videoId), cancellationToken) is { OwnerId: { } owner }
            ? await rides.FindOfVideoAsync(owner, videoId, cancellationToken)
            : null;

    private static Sighting? See(Ride ride, string type, TrackPoint? point) => point is null
        ? null
        : new Sighting
        {
            Type = type,
            Latitude = point.Latitude,
            Longitude = point.Longitude,
            AccuracyMetres = point.AccuracyMetres,
            PhoneMetres = 0,
            Pretended = point.Pretended,
            Direction = point.Direction % Compass.FullCircle,
            SeenAt = DateTimeOffset.FromUnixTimeMilliseconds(ride.TimeOf(point.AtMs).ToUnixTimeMilliseconds()),
        };

    private sealed record RideHole(
        Guid Id, Guid? VideoId, IReadOnlyList<RidePicture> Pictures, Sighting? Sighting, ModelFind? Find);
}
