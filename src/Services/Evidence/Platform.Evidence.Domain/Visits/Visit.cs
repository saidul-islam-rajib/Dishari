using Platform.Dangers;
using Platform.Domain;

namespace Platform.Evidence.Domain.Visits;

public readonly record struct VisitId(Guid Value) : IEntityId<VisitId>
{
    public static VisitId From(Guid value) => new(value);
}

public enum VisitResult
{
    Found,
    Repaired,
}

public sealed record Sight(
    Guid HoleId, VisitResult Result, Place Place, double AccuracyMetres, DateTimeOffset SeenAt, Guid FileId);

public sealed record VisitProven(Guid EventId, DateTimeOffset OccurredAt, VisitId VisitId, Guid VisitorId, Sight Sight)
    : DomainEvent(EventId, OccurredAt);

public sealed class Visit : AggregateRoot<VisitId>
{
    public Visit(VisitId id, Guid visitorId, Sight sight, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(sight);
        VisitorId = visitorId;
        HoleId = sight.HoleId;
        Result = sight.Result;
        Latitude = sight.Place.Latitude;
        Longitude = sight.Place.Longitude;
        AccuracyMetres = sight.AccuracyMetres;
        SeenAt = sight.SeenAt;
        FileId = sight.FileId;
        SentAt = now;
    }

    private Visit()
    {
    }

    public Guid VisitorId { get; private set; }

    public Guid HoleId { get; private set; }

    public VisitResult Result { get; private set; }

    public double Latitude { get; private set; }

    public double Longitude { get; private set; }

    public double AccuracyMetres { get; private set; }

    public DateTimeOffset SeenAt { get; private set; }

    public Guid FileId { get; private set; }

    public DateTimeOffset SentAt { get; private set; }

    public DateTimeOffset? ProvenAt { get; private set; }

    public Sight Sight => new(HoleId, Result, new Place(Latitude, Longitude), AccuracyMetres, SeenAt, FileId);

    public bool IsSameAs(Guid visitorId, Sight sight) => VisitorId == visitorId && Sight == sight;

    public void Prove(Guid eventId, DateTimeOffset now)
    {
        if (ProvenAt is null)
        {
            ProvenAt = now;
            Raise(new VisitProven(eventId, now, Id, VisitorId, Sight));
        }
    }
}

public static class VisitErrorCodes
{
    public const string AlreadyThere = "visits.already_there";
    public const string Pretended = "visits.pretended";
    public const string OnePicture = "visits.one_picture";
}
