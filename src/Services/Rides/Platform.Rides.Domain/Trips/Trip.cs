using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Domain.Cancelling;
using Platform.Rides.Domain.Offers;
using Platform.Rides.Domain.Prices;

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

    public Guid? RiderId { get; private set; }

    public IReadOnlyList<SearchHint> Hints { get; private set; } = [];

    public DateTimeOffset? AcceptedAt { get; private set; }

    public DateTimeOffset? ExpectedAt { get; private set; }

    public int PickupMetres { get; private set; }

    public DateTimeOffset? RematchAt { get; private set; }

    public DateTimeOffset? ArrivedAt { get; private set; }

    public DateTimeOffset? StartedAt { get; private set; }

    public int WrongCodes { get; private set; }

    public int NewCodes { get; private set; }

    public int Riders { get; private set; }

    public TripChange? Change { get; private set; }

    public int Changes { get; private set; }

    public DateTimeOffset? FreeUntil { get; private set; }

    public Approach? Approach { get; private set; }

    public IReadOnlyList<CancelAnswer> CancelAnswers { get; private set; } = [];

    public IReadOnlyList<TripCancel> Cancels { get; private set; } = [];

    public TripExtras Extras { get; private set; } = TripExtras.None;

    public TripEnding? Ending { get; private set; }

    public DateTimeOffset? RiderGotCashAt { get; private set; }

    public DateTimeOffset? CustomerPaidAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public IReadOnlyList<TripStep> Steps { get; private set; } = [];

    public Guid? FilmedBy { get; private set; }

    public DateTimeOffset? FilmedSince { get; private set; }

    public int Version { get; private set; } = 1;

    public bool IsFilmed => IsOpen && FilmedBy is not null && FilmedBy == RiderId;

    public bool IsOpen => OpenStates.Contains(State);

    public void Carry(TripExtras extras)
    {
        Extras = extras;
        Version++;
    }

    public void DropFine(Guid id) => Carry(Extras with { Fines = [.. Extras.Fines.Where(part => part.Id != id)] });

    public Result<Unit> StopSearch(DateTimeOffset now)
    {
        if (State != TripState.Searching)
        {
            return new Error(TripErrorCodes.StateChanged, ErrorKind.Conflict);
        }

        Close(TripState.Cancelled, TripPerson.Customer, now);
        return Unit.Value;
    }

    public Result<Unit> TakeAnyRider()
    {
        if (State != TripState.Searching)
        {
            return new Error(TripErrorCodes.StateChanged, ErrorKind.Conflict);
        }

        Wishes = Wishes with { WantsWoman = false, RiderId = null };
        Hints = [];
        Version++;
        return Unit.Value;
    }

    public bool Tell(IReadOnlyList<SearchHint> hints)
    {
        var news = hints.Except(Hints).ToList();

        if (news.Count == 0)
        {
            return false;
        }

        Hints = [.. Hints, .. news];
        Version++;
        return true;
    }

    public void GiveUp(DateTimeOffset now) => Close(TripState.NotFound, TripPerson.Platform, now);

    public bool IsWantedAt(DateTimeOffset now) =>
        State == TripState.Searching || (State == TripState.Accepted && RematchAt <= now);

    public void Accept(Guid riderId, OfferWay way, AcceptRule rule, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(way);
        ArgumentNullException.ThrowIfNull(rule);
        ForgetApproach();
        FreeUntil = now + rule.FreeFor;
        RematchAt = Wishes.Rematches ? now.AddSeconds(way.Seconds) + rule.LateAfter : null;
        RiderId = riderId;
        AcceptedAt = now;
        ExpectedAt = now.AddSeconds(way.Seconds);
        PickupMetres = way.Metres;
        Riders++;
        Move(TripState.Accepted, TripPerson.Rider, now);
    }

    public void MeetOnStreet(Guid riderId, TimeSpan freeFor, DateTimeOffset now)
    {
        FreeUntil = now + freeFor;
        (RiderId, AcceptedAt, ExpectedAt, ArrivedAt) = (riderId, now, now, now);
        Riders++;
        Move(TripState.Accepted, TripPerson.Customer, now);
        Move(TripState.Arrived, TripPerson.Customer, now);
    }

    public Result<Unit> Arrive(DateTimeOffset at)
    {
        if (State == TripState.Arrived)
        {
            return Unit.Value;
        }

        if (State != TripState.Accepted)
        {
            return Changed();
        }

        ArrivedAt = at;
        RematchAt = null;
        Move(TripState.Arrived, TripPerson.Rider, at);
        return Unit.Value;
    }

    public Result<Unit> Start(bool isRightCode, int tries, WaitingRule waiting, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(waiting);

        if (State == TripState.Riding)
        {
            return Unit.Value;
        }

        if (State != TripState.Arrived)
        {
            return Changed();
        }

        if (CheckCode(isRightCode, tries) is { } wrong)
        {
            return wrong;
        }

        if (waiting.CostOf(at - ArrivedAt!.Value) is > 0 and var cost)
        {
            Plan = Plan with { Price = Plan.Price.With(new PricePart(PricePartKind.Waiting, cost)) };
        }

        StartedAt = at;
        WrongCodes = 0;
        Move(TripState.Riding, TripPerson.Rider, at);
        return Unit.Value;
    }

    public void KeepCode(byte[] codeContent) => CodeContent = codeContent;

    public Result<Unit> RenewCode(byte[] codeContent, int most)
    {
        if (State is not (TripState.Accepted or TripState.Arrived or TripState.Riding))
        {
            return Changed();
        }

        if (NewCodes >= most)
        {
            return new Error(TripErrorCodes.NoMoreCodes, ErrorKind.Limited);
        }

        (CodeContent, WrongCodes) = (codeContent, 0);
        NewCodes++;
        Version++;
        return Unit.Value;
    }

    public Result<Unit> Finish(Place place, int reachMetres, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(place);

        if (Ending is not null)
        {
            return Unit.Value;
        }

        if (State != TripState.Riding)
        {
            return Changed();
        }

        if (place.MetresTo(Plan.Goal()) > reachMetres)
        {
            return new Error(TripErrorCodes.FarFromGoal, ErrorKind.Conflict);
        }

        Ending = new TripEnding(EndReason.Arrived, TripPerson.Rider, place, Plan.Route.Metres, Plan.Price.Total(), Plan.FeePaisa, false);
        Close(TripState.Finished, TripPerson.Rider, at);
        return Unit.Value;
    }

    public Error? CheckEndCode(EndReason reason, bool? isRightCode, int tries)
    {
        if (State != TripState.Riding || TripEnding.IsSafety(reason))
        {
            return null;
        }

        return isRightCode is { } isRight ? CheckCode(isRight, tries) : new Error(TripErrorCodes.CodeNeeded, ErrorKind.Conflict, "code");
    }

    public Result<Unit> EndEarly(EndReason reason, TripPerson by, Place place, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(place);

        if (Ending is not null)
        {
            return Unit.Value;
        }

        if (State != TripState.Riding)
        {
            return Changed();
        }

        var share = Plan.Route.ShareAt(place);
        var whole = Plan.Price.Total();
        var total = Plan.Price.PartFor(share, reason == EndReason.CustomerWish);
        var fee = whole > 0 ? Math.Min(Plan.FeePaisa, Plan.FeePaisa * total / whole) : 0;
        Ending = new TripEnding(reason, by, place, (int)(Plan.Route.Metres * share), total, fee, TripEnding.IsSafety(reason));
        Close(TripState.Finished, by, at);
        return Unit.Value;
    }

    public Result<Unit> ConfirmCash(Guid accountId, DateTimeOffset now)
    {
        if (OtherOf(accountId) is null)
        {
            return new Error(TripErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        if (PayWay != PayWay.Cash || State is not (TripState.Finished or TripState.Closed))
        {
            return new Error(TripErrorCodes.NoCash, ErrorKind.Conflict);
        }

        if (accountId == RiderId ? RiderGotCashAt is not null : CustomerPaidAt is not null)
        {
            return Unit.Value;
        }

        if (accountId == RiderId)
        {
            RiderGotCashAt = now;
        }
        else
        {
            CustomerPaidAt = now;
        }

        Version++;

        if (State == TripState.Finished && RiderGotCashAt is not null && CustomerPaidAt is not null)
        {
            Move(TripState.Closed, accountId == RiderId ? TripPerson.Rider : TripPerson.Customer, now);
        }

        return Unit.Value;
    }

    public void Settle(DateTimeOffset now) => Move(TripState.Closed, TripPerson.Platform, now);

    public Result<Unit> LookAgain(AgainRule rule, DateTimeOffset until, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(rule);

        if (State == TripState.Searching)
        {
            return Unit.Value;
        }

        var isRefused = Change is { } change && change.StateAt(now) != ChangeState.Asked;

        if (State != TripState.Accepted && !(isRefused && State == TripState.Arrived))
        {
            return Changed();
        }

        if (Riders >= rule.MostRiders)
        {
            return new Error(TripErrorCodes.NoMoreRiders, ErrorKind.Limited);
        }

        if (!isRefused && now < AcceptedAt!.Value.AddMinutes(rule.AfterMinutes) && now < ExpectedAt)
        {
            return new Error(TripErrorCodes.TooEarly, ErrorKind.Conflict);
        }

        if (isRefused)
        {
            Use(Change!);
        }

        LoseRider(TripPerson.Customer, until, now);
        return Unit.Value;
    }

    public Result<Unit> AskChange(TripChange change, ChangeRule rule, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(rule);

        if (!IsOpen)
        {
            return Changed();
        }

        if (State == TripState.Riding && change.Plan.Pickup() != Plan.Pickup())
        {
            return new Error(TripErrorCodes.PickupPassed, ErrorKind.Conflict);
        }

        if (Changes >= rule.MostChanges)
        {
            return new Error(TripErrorCodes.TooManyChanges, ErrorKind.Limited);
        }

        Changes++;
        Version++;

        if (State == TripState.Searching)
        {
            Use(change);
            return Unit.Value;
        }

        Change = change;
        return Unit.Value;
    }

    public Price PriceOf(TripChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return change.Plan.Price with
        {
            Parts = [.. change.Plan.Price.Parts, .. Plan.Price.Parts.Where(part => part.Kind == PricePartKind.Waiting)],
        };
    }

    public void DropChange()
    {
        if (Change is not null)
        {
            Change = null;
            Version++;
        }
    }

    public Result<Unit> AnswerChange(Guid quoteId, bool accepts, int samePickupMetres, DateTimeOffset now)
    {
        if (QuoteId == quoteId && accepts)
        {
            return Unit.Value;
        }

        if (!IsOpen || Change is not { } change || change.QuoteId != quoteId || change.StateAt(now) == ChangeState.Silent
            || (change.IsRefused && accepts) || (State == TripState.Riding && change.Plan.Pickup() != Plan.Pickup()))
        {
            return new Error(TripErrorCodes.ChangeGone, ErrorKind.Conflict);
        }

        if (!accepts)
        {
            if (!change.IsRefused)
            {
                Change = change with { IsRefused = true };
                Version++;
            }

            return Unit.Value;
        }

        var isSamePickup = change.Plan.Pickup().MetresTo(Plan.Pickup()) <= samePickupMetres;
        Use(change);
        Change = null;

        if (State == TripState.Arrived && !isSamePickup)
        {
            ArrivedAt = null;
            Move(TripState.Accepted, TripPerson.Rider, now);
        }
        else
        {
            Version++;
        }

        return Unit.Value;
    }

    public bool Learn(Approach approach)
    {
        ArgumentNullException.ThrowIfNull(approach);

        if (State is not (TripState.Accepted or TripState.Arrived)
            || approach.Since < AcceptedAt
            || (Approach is { } known && (approach.Since <= known.Since || approach.State == known.State)))
        {
            return false;
        }

        Approach = approach;
        Version++;
        return true;
    }

    public Result<Unit> AskCancel(
        Guid accountId, CancelReason reason, CancelRule rule, DateTimeOffset goodUntil, DateTimeOffset now, out CancelAnswer? answer)
    {
        ArgumentNullException.ThrowIfNull(rule);
        answer = null;

        if (PersonOf(accountId) is not { } person)
        {
            return new Error(TripErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        if (State is not (TripState.Accepted or TripState.Arrived))
        {
            return Changed();
        }

        if (!reason.Suits(person))
        {
            return new Error(CancelErrorCodes.WrongReason, ErrorKind.Invalid, "reason");
        }

        if (reason == CancelReason.CustomerMissing && !CancelJudge.IsMissing(this, rule, now))
        {
            return new Error(CancelErrorCodes.NotMissing, ErrorKind.Conflict);
        }

        var verdict = CancelJudge.Judge(this, person, reason, rule, now);
        answer = new CancelAnswer(Guid.CreateVersion7(), person, reason, verdict, rule.FineFor(verdict.Fined), goodUntil);
        CancelAnswers = [.. CancelAnswers.Where(one => one.Person != person), answer];
        Version++;
        return Unit.Value;
    }

    public Result<Unit> Cancel(Guid accountId, Guid number, DateTimeOffset searchUntil, DateTimeOffset now)
    {
        if (Cancels.Any(one => one.Number == number && accountId == (one.By == TripPerson.Customer ? CustomerId : one.RiderId)))
        {
            return Unit.Value;
        }

        if (PersonOf(accountId) is not { } person)
        {
            return new Error(TripErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        if (State is not (TripState.Accepted or TripState.Arrived))
        {
            return Changed();
        }

        if (CancelAnswers.FirstOrDefault(one => one.Number == number && one.Person == person) is not { } answer || now > answer.GoodUntil)
        {
            return new Error(CancelErrorCodes.AskAgain, ErrorKind.Conflict);
        }

        Cancels =
        [
            .. Cancels,
            new TripCancel(number, person, RiderId!.Value, answer.Reason, answer.Verdict, answer.FinePaisa, HasTravelled(), now),
        ];

        if (person == TripPerson.Customer || answer.Reason == CancelReason.CustomerMissing)
        {
            Close(TripState.Cancelled, person, now);
        }
        else
        {
            LoseRider(person, searchUntil, now);
        }

        return Unit.Value;
    }

    public Result<Unit> Film(bool isOn, DateTimeOffset now)
    {
        if (State is not (TripState.Accepted or TripState.Arrived or TripState.Riding))
        {
            return Changed();
        }

        if (isOn != IsFilmed)
        {
            (FilmedBy, FilmedSince) = (isOn ? RiderId : null, isOn ? now : null);
            Version++;
        }

        return Unit.Value;
    }

    public DateTimeOffset? FinishedAt() => Steps.LastOrDefault(step => step.What == nameof(TripState.Finished))?.At;

    public Guid? OtherOf(Guid accountId) =>
        accountId == CustomerId ? RiderId : accountId == RiderId ? CustomerId : null;

    public void ForgetRider(Guid riderId)
    {
        if (RiderId == riderId)
        {
            RiderId = null;
            (FilmedBy, FilmedSince) = (null, null);
            Version++;
        }
    }

    public void ForgetCustomer(DateTimeOffset now)
    {
        if (State == TripState.Searching)
        {
            Close(TripState.Cancelled, TripPerson.Customer, now);
        }

        CustomerId = Guid.Empty;
        Traveller = null;
        CodeContent = [];
        Change = null;
        Wishes = new TripWishes();
        Plan = Plan with
        {
            Stops =
            [
                .. Plan.Stops.Select(stop => new TripStop(Blur(stop.Place), null)),
            ],
            Route = Plan.Route with { Line = [] },
        };
        Ending = Ending is null ? null : Ending with { Place = Blur(Ending.Place) };
        Version++;
    }

    private void LoseRider(TripPerson by, DateTimeOffset until, DateTimeOffset now)
    {
        Change = null;
        (RiderId, AcceptedAt, ExpectedAt, ArrivedAt, RematchAt, FreeUntil, SearchUntil) = (null, null, null, null, null, null, until);
        Wishes = Wishes with { RiderId = null };
        Hints = [];
        ForgetApproach();
        Move(TripState.Searching, by, now);
    }

    private bool HasTravelled() => State == TripState.Arrived || Approach?.State is ApproachState.Coming or ApproachState.AtPickup;

    private void ForgetApproach() => (Approach, CancelAnswers) = (null, []);

    private void Use(TripChange change)
    {
        QuoteId = change.QuoteId;
        Plan = change.Plan with { Price = PriceOf(change) };
    }

    private TripPerson? PersonOf(Guid accountId) =>
        accountId == CustomerId ? TripPerson.Customer : accountId == RiderId ? TripPerson.Rider : null;

    private static Error Changed() => new(TripErrorCodes.StateChanged, ErrorKind.Conflict);

    private static Place Blur(Place place) =>
        new(Math.Round(place.Latitude, KeptDecimals), Math.Round(place.Longitude, KeptDecimals));

    private Error? CheckCode(bool isRight, int tries)
    {
        if (WrongCodes >= tries)
        {
            return new Error(TripErrorCodes.CodeLocked, ErrorKind.Limited, "code");
        }

        if (isRight)
        {
            return null;
        }

        WrongCodes++;
        Version++;
        return new Error(WrongCodes >= tries ? TripErrorCodes.CodeLocked : TripErrorCodes.WrongCode, ErrorKind.Conflict, "code");
    }

    private void Close(TripState state, TripPerson by, DateTimeOffset now)
    {
        Move(state, by, now);
        ClosedAt = now;
    }

    private void Move(TripState state, TripPerson by, DateTimeOffset now)
    {
        State = state;
        Change = OpenStates.Contains(state) ? Change : null;
        Steps = [.. Steps, new TripStep(now, by, state.ToString())];
        Version++;
    }
}
