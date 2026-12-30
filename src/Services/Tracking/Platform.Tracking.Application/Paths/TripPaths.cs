using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Tracking.Application.Access;
using Platform.Tracking.Application.Meetings;
using Platform.Tracking.Domain.Meetings;
using Platform.Tracking.Domain.Paths;

namespace Platform.Tracking.Application.Paths;

public interface IPathStore
{
    Task<IReadOnlyList<PathPart>> ListAsync(Guid tripId, CancellationToken cancellationToken);

    void Add(PathPart part);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);
}

public interface IPathBook
{
    Task<long> AddAsync(Guid tripId, PathPoint point, CancellationToken cancellationToken);

    Task<IReadOnlyList<PathPoint>> ReadAsync(Guid tripId, CancellationToken cancellationToken);

    Task CutAsync(Guid tripId, int count, CancellationToken cancellationToken);
}

public sealed class PathSaver(IPathBook book, IPathStore paths, TimeProvider clock)
{
    public async Task<int> SaveAsync(Meeting meeting, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(meeting);
        var points = await book.ReadAsync(meeting.Id.Value, cancellationToken);

        if (points.Count > 0 && meeting.RiderId is { } rider)
        {
            paths.Add(new PathPart(new PathPartId(Guid.CreateVersion7()), meeting.Id.Value, meeting.CustomerId, rider, points, clock.GetUtcNow()));
        }

        return points.Count;
    }
}

public sealed class PathKeeper(IPathBook book, PathSaver saver, IMeetingStore meetings, IUnitOfWork unitOfWork, ISettings settings)
{
    public async Task AddAsync(Meeting meeting, LivePoint point, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(meeting);
        ArgumentNullException.ThrowIfNull(point);
        var waiting = await book.AddAsync(meeting.Id.Value, new PathPoint(point.Place, point.AccuracyMetres, point.At), cancellationToken);

        if (waiting < (await settings.ReadAsync(cancellationToken)).WholeNumber(TrackingSettings.PathPartPoints))
        {
            return;
        }

        var saved = await unitOfWork.ExecuteAsync(
            async token =>
            {
                await meetings.LockAsync(meeting.Id.Value, token);
                return Result.Success(await saver.SaveAsync(meeting, token));
            },
            keepChangesOnFailure: false,
            cancellationToken);

        if (saved.Succeeded)
        {
            await book.CutAsync(meeting.Id.Value, saved.Value, cancellationToken);
        }
    }
}

public sealed record TripPath(Guid TripId, double Metres, IReadOnlyList<PathPoint> Points);

public sealed record OpenTripPath(Guid TripId, string? Reason) : ICommand<TripPath>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ReadPaths);

    public AuditSubject Audit => new("ride_paths.open", TripId.ToString(), Reason);
}

public sealed class OpenTripPathHandler(IPathStore paths, IPathBook book) : IRequestHandler<OpenTripPath, TripPath>
{
    public async Task<Result<TripPath>> HandleAsync(OpenTripPath request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var saved = await paths.ListAsync(request.TripId, cancellationToken);
        var waiting = await book.ReadAsync(request.TripId, cancellationToken);
        var points = PathPart.Join(saved.SelectMany(part => part.Points).Concat(waiting));
        return points.Count == 0
            ? new Error(PathErrorCodes.Unknown, ErrorKind.NotFound)
            : new TripPath(request.TripId, points.Zip(points.Skip(1), (from, to) => from.Place.MetresTo(to.Place)).Sum(), points);
    }
}

public static class PathErrorCodes
{
    public const string Unknown = "paths.unknown";
}
