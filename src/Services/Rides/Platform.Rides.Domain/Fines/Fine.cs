using Platform.Domain;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Domain.Fines;

public readonly record struct FineId(Guid Value) : IEntityId<FineId>
{
    public static FineId From(Guid value) => new(value);
}

public enum FineState
{
    Open,
    OnTrip,
    Taken,
    Removed,
}

public sealed record FineGift(Guid AccountId, long Paisa);

public sealed record FineQuestion(byte[] WordsContent, DateTimeOffset AskedAt, DateTimeOffset AnswerBy)
{
    public bool? WasRight { get; init; }

    public string? Answer { get; init; }

    public DateTimeOffset? AnsweredAt { get; init; }
}

public sealed class Fine : AggregateRoot<FineId>
{
    public Fine(FineId id, Guid accountId, TripPerson person, Guid tripId, long paisa, FineGift? gift, DateTimeOffset givenAt)
        : base(id) => (AccountId, Person, TripId, Paisa, Gift, GivenAt) = (accountId, person, tripId, paisa, gift, givenAt);

    private Fine()
    {
    }

    public Guid AccountId { get; private set; }

    public TripPerson Person { get; private set; }

    public Guid TripId { get; private set; }

    public long Paisa { get; private set; }

    public FineGift? Gift { get; private set; }

    public DateTimeOffset GivenAt { get; private set; }

    public FineState State { get; private set; }

    public Guid? CarriedBy { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public FineQuestion? Question { get; private set; }

    public int Version { get; private set; } = 1;

    public bool IsQuestioned() => Question is { AnsweredAt: null };

    public bool CanBeCarried() => State == FineState.Open && Person == TripPerson.Customer && !IsQuestioned();

    public void PutOn(Guid trip) => Move(FineState.OnTrip, trip, null);

    public void Release() => Move(FineState.Open, null, null);

    public void Take(DateTimeOffset now) => Move(FineState.Taken, CarriedBy, now);

    public void Remove(DateTimeOffset now) => Move(FineState.Removed, CarriedBy, now);

    public void ForgetGift()
    {
        Gift = null;
        Version++;
    }

    public Result<Unit> Ask(byte[] words, DateTimeOffset now, DateTimeOffset lastMoment, DateTimeOffset answerBy)
    {
        if (Question is not null)
        {
            return IsQuestioned() ? Unit.Value : new Error(FineErrorCodes.Answered, ErrorKind.Conflict);
        }

        if (State == FineState.Removed || now > lastMoment)
        {
            return new Error(FineErrorCodes.TooLate, ErrorKind.Conflict);
        }

        Question = new FineQuestion(words, now, answerBy);
        Version++;
        return Unit.Value;
    }

    public void Answer(bool wasRight, string answer, DateTimeOffset now)
    {
        Question = Question! with { WasRight = wasRight, Answer = answer, AnsweredAt = now };
        Version++;
    }

    private void Move(FineState state, Guid? trip, DateTimeOffset? endedAt)
    {
        (State, CarriedBy, EndedAt) = (state, trip, endedAt);
        Version++;
    }
}

public static class FineErrorCodes
{
    public const string Unknown = "fines.unknown";
    public const string Answered = "fines.answered";
    public const string TooLate = "fines.too_late";
    public const string NotAsked = "fines.not_asked";
    public const string OwnCase = "fines.own_case";
    public const string Decided = "cancelling.decided";
    public const string Paused = "cancelling.paused";
}
