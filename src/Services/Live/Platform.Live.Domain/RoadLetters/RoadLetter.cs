using Platform.Domain;

namespace Platform.Live.Domain.RoadLetters;

public readonly record struct RoadLetterId(Guid Value) : IEntityId<RoadLetterId>
{
    public static RoadLetterId From(Guid value) => new(value);
}

public static class RoadLetterErrorCodes
{
    public const string UnknownHole = "road_letters.unknown_hole";
    public const string AlreadyThere = "road_letters.already_there";
}

public sealed class RoadLetter : AggregateRoot<RoadLetterId>
{
    public RoadLetter(RoadLetterId id, string office, IEnumerable<Guid> holes, Guid sentBy, DateTimeOffset sentAt)
        : base(id)
    {
        Office = office;
        Holes = [.. holes.Distinct().Order()];
        SentBy = sentBy;
        SentAt = sentAt;
    }

    private RoadLetter()
    {
    }

    public string Office { get; private set; } = string.Empty;

    public IReadOnlyList<Guid> Holes { get; private set; } = [];

    public Guid SentBy { get; private set; }

    public DateTimeOffset SentAt { get; private set; }

    public bool Says(string office, IEnumerable<Guid> holes) =>
        Office == office && Holes.SequenceEqual(holes.Distinct().Order());
}
