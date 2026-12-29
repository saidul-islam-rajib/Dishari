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

public sealed class FoundBumps(
    IRideStore rides,
    IUploadStore uploads,
    IReportStore reports,
    ReportRules rules,
    RideLimits limits,
    SameHole holes,
    FraudCheck fraud,
    IUnitOfWork work,
    TimeProvider clock)
{
    public async Task<IReadOnlyList<Guid>> ListAsync(Guid videoId, CancellationToken cancellationToken) =>
        await FindRideAsync(videoId, cancellationToken) is { } ride
            ? [.. ride.Bumps.Where(bump => bump.VideoId == videoId).Select(bump => bump.Id)]
            : [];

    public Task<Result<Unit>> AddAsync(
        Guid videoId, Guid bumpId, IReadOnlyCollection<KeptPicture> cut, string checkedBy, CancellationToken cancellationToken) =>
        work.ExecuteAsync<Unit>(
            async token =>
            {
                if (await FindRideAsync(videoId, token) is { } ride)
                {
                    await AddAsync(ride, ride.Bumps.Single(bump => bump.Id == bumpId), cut, checkedBy, token);
                }

                return Unit.Value;
            },
            keepChangesOnFailure: false,
            cancellationToken);

    private async Task AddAsync(
        Ride ride, RideBump bump, IReadOnlyCollection<KeptPicture> cut, string checkedBy, CancellationToken cancellationToken)
    {
        await reports.WaitForTurnAsync(ride.CollectorId, cancellationToken);
        var id = new ReportId(bump.Id);

        if (await reports.FindAsync(id, cancellationToken) is not null)
        {
            return;
        }

        var now = clock.GetUtcNow();
        var pictures = bump.Pictures.Join(cut, wanted => wanted.Id, picture => picture.Id, (_, picture) => picture).ToArray();

        foreach (var picture in pictures)
        {
            var copy = new CheckedCopy(picture.ContentType, picture.Bytes, checkedBy);
            uploads.Add(Upload.CutFrom(bump.VideoId!.Value, new UploadId(picture.Id), ride.CollectorId, copy, now));
        }

        if (pictures.Length == 0 || FindSighting(ride, bump.Felt) is not { } sighting
            || !rules.Check(sighting, pictures.Length).Succeeded)
        {
            return;
        }

        var report = new Report(id, ride.CollectorId, sighting, [.. pictures.Select(picture => picture.Id)], now);
        var lead = await holes.JoinAsync(report, cancellationToken);
        await fraud.MarkAsync(report, lead, cancellationToken);
        reports.Add(report);
    }

    private async Task<Ride?> FindRideAsync(Guid videoId, CancellationToken cancellationToken) =>
        await uploads.FindAsync(new UploadId(videoId), cancellationToken) is { OwnerId: { } owner }
            ? await rides.FindOfVideoAsync(owner, videoId, cancellationToken)
            : null;

    private Sighting? FindSighting(Ride ride, FeltBump bump) =>
        new RideTrack(ride.Points, limits.LongestGapMs).PointAt(bump.AtMs) is { } point
            ? new Sighting
            {
                Type = limits.TypeOf(bump),
                Latitude = point.Latitude,
                Longitude = point.Longitude,
                AccuracyMetres = point.AccuracyMetres,
                PhoneMetres = 0,
                Pretended = point.Pretended,
                Direction = point.Direction % Compass.FullCircle,
                SeenAt = DateTimeOffset.FromUnixTimeMilliseconds(ride.TimeOf(bump.AtMs).ToUnixTimeMilliseconds()),
            }
            : null;
}
