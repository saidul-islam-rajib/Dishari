using Platform.Domain;

namespace Platform.Evidence.Domain.Rides;

public readonly record struct RideId(Guid Value) : IEntityId<RideId>
{
    public static RideId From(Guid value) => new(value);
}

public sealed record RidePart(Guid UploadId, long StartedMs, long EndedMs)
{
    public bool Covers(long atMs) => atMs >= StartedMs && atMs <= EndedMs;
}

public sealed record RidePicture(Guid Id, long AtMs);

public sealed record FeltBump(long AtMs, double Speed, double Strength, bool StartsDown, IReadOnlyList<double> Shape);

public sealed record RideBump(Guid Id, FeltBump Felt, Guid? VideoId, IReadOnlyList<RidePicture> Pictures);

public sealed record PicturePlan(int PicturesABump, int MetresApart, long LongestGapMs, LessonChoice? Lessons);

public sealed record WantedPicture(Guid Id, long AtMs);

public sealed record FilmedRide(
    DateTimeOffset StartedAt,
    DateTimeOffset EndedAt,
    IReadOnlyList<RidePart> Parts,
    IReadOnlyList<TrackPoint> Points,
    IReadOnlyList<FeltBump> Bumps);

public sealed class Ride : AggregateRoot<RideId>
{
    public Ride(
        RideId id, Guid collectorId, FilmedRide filmed, PicturePlan plan, Func<Guid> nextId, TimeSpan clockFault, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(filmed);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(nextId);
        CollectorId = collectorId;
        StartedAt = filmed.StartedAt + clockFault;
        EndedAt = filmed.EndedAt + clockFault;
        SentAt = now;
        Parts = [.. filmed.Parts.OrderBy(part => part.StartedMs)];
        VideoIds = [.. Parts.Select(part => part.UploadId)];
        Points = filmed.Points;
        Bumps = [.. filmed.Bumps.Select(bump => Plan(bump, plan, nextId))];
        Lessons = plan.Lessons is { } choice ? LessonPicker.Pick(this, choice, plan.LongestGapMs, nextId) : [];
    }

    private Ride()
    {
    }

    public Guid CollectorId { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset EndedAt { get; private set; }

    public DateTimeOffset SentAt { get; private set; }

    public IReadOnlyList<Guid> VideoIds { get; private set; } = [];

    public IReadOnlyList<RidePart> Parts { get; private set; } = [];

    public IReadOnlyList<TrackPoint> Points { get; private set; } = [];

    public IReadOnlyList<RideBump> Bumps { get; private set; } = [];

    public IReadOnlyList<RideLesson> Lessons { get; private set; } = [];

    public IReadOnlyList<RideFind> Finds { get; private set; } = [];

    public IReadOnlyList<Guid> LookedVideos { get; private set; } = [];

    public DateTimeOffset TimeOf(long atMs) => StartedAt.AddMilliseconds(atMs);

    public IReadOnlyList<WantedPicture> ListWanted(Guid videoId)
    {
        var part = Parts.Single(part => part.UploadId == videoId);
        return [.. Bumps
            .Where(bump => bump.VideoId == videoId)
            .SelectMany(bump => bump.Pictures)
            .Concat(FindsIn(videoId).SelectMany(find => find.Pictures))
            .Concat(LessonsIn(videoId).Select(lesson => new RidePicture(lesson.PictureId, lesson.AtMs)))
            .DistinctBy(picture => picture.Id)
            .Select(picture => new WantedPicture(picture.Id, picture.AtMs - part.StartedMs))];
    }

    public void Look(Guid videoId, IReadOnlyList<RideFind> finds)
    {
        LookedVideos = [.. LookedVideos, videoId];
        Finds = [.. Finds, .. finds];
    }

    public IEnumerable<RideFind> FindsIn(Guid videoId) => Finds.Where(find => find.VideoId == videoId);

    public IEnumerable<RideLesson> LessonsIn(Guid videoId) => Lessons.Where(lesson => lesson.VideoId == videoId);

    private RideBump Plan(FeltBump bump, PicturePlan plan, Func<Guid> nextId)
    {
        var part = Parts.FirstOrDefault(part => part.Covers(bump.AtMs));
        RidePicture[] pictures = part is null
            ? []
            : [.. Enumerable.Range(1, plan.PicturesABump)
                .Select(number => bump.AtMs - (long)(number * plan.MetresApart * 1000 / bump.Speed))
                .Select(atMs => Math.Max(atMs, part.StartedMs))
                .Distinct()
                .Select(atMs => new RidePicture(nextId(), atMs))];
        return new RideBump(nextId(), bump, part?.UploadId, pictures);
    }
}
