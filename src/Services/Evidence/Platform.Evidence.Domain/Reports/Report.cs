using Platform.Dangers;
using Platform.Domain;

namespace Platform.Evidence.Domain.Reports;

public readonly record struct ReportId(Guid Value) : IEntityId<ReportId>
{
    public static ReportId From(Guid value) => new(value);
}

public enum ReportState
{
    Waiting,
    Approved,
    Rejected,
    Unsure,
}

public sealed record Sighting
{
    public required string Type { get; init; }

    public required double Latitude { get; init; }

    public required double Longitude { get; init; }

    public double? AccuracyMetres { get; init; }

    public int? Direction { get; init; }

    public RoadHeight Height { get; init; }

    public string? Note { get; init; }

    public required DateTimeOffset SeenAt { get; init; }
}

public sealed class Report : AggregateRoot<ReportId>
{
    public Report(ReportId id, Guid reporterId, Sighting sighting, IReadOnlyCollection<Guid> files, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(files);
        ReporterId = reporterId;
        Sighting = sighting;
        Files = [.. files.Order()];
        SentAt = now;
    }

    private Report()
    {
    }

    public Guid? ReporterId { get; private set; }

    public Sighting Sighting { get; private set; } = null!;

    public IReadOnlyList<Guid> Files { get; private set; } = [];

    public DateTimeOffset SentAt { get; private set; }

    public ReportState State { get; private set; }

    public Guid? HolderId { get; private set; }

    public DateTimeOffset? HeldUntil { get; private set; }

    public bool IsSameAs(Guid reporterId, Sighting sighting, IReadOnlyCollection<Guid> files) =>
        ReporterId == reporterId && Sighting == sighting && Files.SequenceEqual(files.Order());

    public void Hold(Guid reviewerId, DateTimeOffset until)
    {
        HolderId = reviewerId;
        HeldUntil = until;
    }

    public Result<Unit> CheckHold(Guid reviewerId, DateTimeOffset now) =>
        HolderId == reviewerId && HeldUntil > now
            ? Unit.Value
            : new Error(ReviewErrorCodes.NotHeld, ErrorKind.Conflict);

    public void LetGo()
    {
        HolderId = null;
        HeldUntil = null;
    }

    public void ForgetReporter()
    {
        ReporterId = null;
        Sighting = Sighting with { Note = null };
        Files = [];
    }
}
