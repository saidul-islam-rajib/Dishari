using Platform.Domain;

namespace Platform.Rides.Domain.Trips;

public sealed record NewTrip(
    Guid CustomerId, Guid QuoteId, TripPlan Plan, TripWishes Wishes, PayWay PayWay, Traveller? Traveller, byte[] CodeContent, DateTimeOffset BookedAt, DateTimeOffset SearchUntil);

public sealed class Trip : AggregateRoot<TripId>
{
    private const int KeptDecimals = 2;

    public Trip(TripId id, NewTrip trip)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(trip);
        CustomerId = trip.CustomerId;
        QuoteId = trip.QuoteId;
        Plan = trip.Plan;
        Wishes = trip.Wishes;
        PayWay = trip.PayWay;
        Traveller = trip.Traveller;
        CodeContent = trip.CodeContent;
        BookedAt = trip.BookedAt;
        SearchUntil = trip.SearchUntil;
        Steps = [new TripStep(trip.BookedAt, TripPerson.Customer, nameof(TripState.Searching))];
    }

    private Trip()
    {
    }

    public static IReadOnlyList<TripState> OpenStates { get; } =
        [TripState.Searching, TripState.Accepted, TripState.Arrived, TripState.Riding];

    public Guid CustomerId { get; private set; }

    public Guid QuoteId { get; private set; }

    public TripState State { get; private set; } = TripState.Searching;

    public TripPlan Plan { get; private set; } = null!;

    public TripWishes Wishes { get; private set; } = new();

    public PayWay PayWay { get; private set; }

    public Traveller? Traveller { get; private set; }

    public byte[] CodeContent { get; private set; } = [];

    public DateTimeOffset BookedAt { get; private set; }

    public DateTimeOffset SearchUntil { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public IReadOnlyList<TripStep> Steps { get; private set; } = [];

    public int Version { get; private set; } = 1;

    public bool IsOpen => OpenStates.Contains(State);

    public Result<Unit> StopSearch(DateTimeOffset now)
    {
        if (State != TripState.Searching)
        {
            return new Error(TripErrorCodes.StateChanged, ErrorKind.Conflict);
        }

        Close(TripState.Cancelled, TripPerson.Customer, now);
        return Unit.Value;
    }

    public void ForgetCustomer()
    {
        CustomerId = Guid.Empty;
        Traveller = null;
        CodeContent = [];
        Wishes = new TripWishes();
        Plan = Plan with
        {
            Stops =
            [
                .. Plan.Stops.Select(stop => new TripStop(
                    new(Math.Round(stop.Place.Latitude, KeptDecimals), Math.Round(stop.Place.Longitude, KeptDecimals)), null)),
            ],
            Route = Plan.Route with { Line = [] },
        };
        Version++;
    }

    private void Close(TripState state, TripPerson by, DateTimeOffset now)
    {
        Move(state, by, now);
        ClosedAt = now;
    }

    private void Move(TripState state, TripPerson by, DateTimeOffset now)
    {
        State = state;
        Steps = [.. Steps, new TripStep(now, by, state.ToString())];
        Version++;
    }
}
