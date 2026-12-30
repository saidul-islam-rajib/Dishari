using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Domain.Areas;
using Platform.Rides.Domain.Routes;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Domain.Prices;

public readonly record struct QuoteId(Guid Value) : IEntityId<QuoteId>
{
    public static QuoteId From(Guid value) => new(value);
}

public sealed record QuoteChoice(
    string Key, string Kind, PriceLevel Level, Guid AreaId, Price Price, long FeePaisa, int WaitMinutes, RoadUser User);

public sealed record QuoteRoutes(RoadUser User, IReadOnlyList<Route> Ways);

public sealed record ClosedKind(string Kind, string State, DateTimeOffset? OpensAt, string? Note);

public sealed record QuoteContent(
    IReadOnlyList<Place> Stops,
    IReadOnlyList<QuoteRoutes> Routes,
    IReadOnlyList<QuoteChoice> Choices,
    IReadOnlyList<ClosedKind> Closed)
{
    public TripExtras Extras { get; init; } = TripExtras.None;
}

public sealed class Quote : AggregateRoot<QuoteId>
{
    public Quote(QuoteId id, Guid accountId, QuoteContent content, DateTimeOffset madeAt, DateTimeOffset validUntil)
        : base(id) => (AccountId, Content, MadeAt, ValidUntil) = (accountId, content, madeAt, validUntil);

    private Quote()
    {
    }

    public Guid AccountId { get; private set; }

    public QuoteContent Content { get; private set; } = new([], [], [], []);

    public DateTimeOffset MadeAt { get; private set; }

    public DateTimeOffset ValidUntil { get; private set; }

    public bool IsGoodAt(DateTimeOffset now) => now < ValidUntil;

    public QuoteChoice? Find(string key) => Content.Choices.FirstOrDefault(choice => choice.Key == key);
}
