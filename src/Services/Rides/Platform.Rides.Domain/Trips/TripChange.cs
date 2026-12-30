namespace Platform.Rides.Domain.Trips;

public enum ChangeState
{
    Asked,
    Refused,
    Silent,
}

public sealed record TripChange(Guid QuoteId, TripPlan Plan, DateTimeOffset AskedAt, DateTimeOffset EndsAt, bool IsRefused = false)
{
    public ChangeState StateAt(DateTimeOffset now) =>
        IsRefused ? ChangeState.Refused : now < EndsAt ? ChangeState.Asked : ChangeState.Silent;
}

public sealed record ChangeRule(int MostChanges, int SamePickupMetres, TimeSpan AnswerWithin);
