using Platform.Dangers;
using Platform.Domain;

namespace Platform.Rides.Domain.Work;

public readonly record struct RiskNoticeId(Guid Value) : IEntityId<RiskNoticeId>
{
    public static RiskNoticeId From(Guid value) => new(value);
}

public sealed class RiskNotice : AggregateRoot<RiskNoticeId>
{
    public RiskNotice(RiskNoticeId id, string text, IReadOnlyList<Place> corners, DateTimeOffset until)
        : base(id) => (Text, Corners, Until) = (text, corners, until);

    private RiskNotice()
    {
    }

    public string Text { get; private set; } = string.Empty;

    public IReadOnlyList<Place> Corners { get; private set; } = [];

    public DateTimeOffset Until { get; private set; }

    public bool IsAbout(IEnumerable<Place> stops, DateTimeOffset now)
    {
        var area = new Area(Corners);
        return now < Until && stops.Any(area.Holds);
    }

    public void End(DateTimeOffset now) => Until = now < Until ? now : Until;
}
