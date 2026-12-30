using Platform.Application;
using Platform.Domain;
using Platform.Orders.Contracts.Events;
using Platform.Rides.Application.Changes;
using Platform.Rides.Application.Work;
using Platform.Rides.Domain.Cancelling;
using Platform.Rides.Domain.Fines;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Fines;

public enum CancelEffect
{
    Nothing,
    Warning,
    Pause,
}

public sealed class FineDesk(
    IFineStore store,
    IWorkStore work,
    IEventPublisher publisher,
    IChangeSignals signals,
    ISettings settings,
    IIdentifierSource identifiers,
    LocalCalendar calendar,
    TimeProvider clock)
{
    private const string OrderKind = "Ride";
    private const long WholePercent = 100;

    public async Task<long> FineForAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);
        var fine = values.WholeNumber(RideSettings.FinePaisa);
        var open = (await store.ListAsync(accountId, cancellationToken))
            .Where(one => one.State is FineState.Open or FineState.OnTrip)
            .Sum(one => one.Paisa);
        return open + fine > values.WholeNumber(RideSettings.HighestFinesPaisa) ? 0 : fine;
    }

    public async Task<CancelEffect> ForeseeAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var after = (await settings.ReadAsync(cancellationToken)).WholeNumber(RideSettings.PauseAfter);
        var next = await CountAsync(accountId, cancellationToken) + 1;
        return after == 0 || next < after - 1 ? CancelEffect.Nothing : next < after ? CancelEffect.Warning : CancelEffect.Pause;
    }

    public async Task KeepAsync(Trip trip, TripCancel cancel, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(cancel);
        await store.LockAsync(trip.CustomerId, cancellationToken);
        await store.LockAsync(cancel.RiderId, cancellationToken);
        var values = await settings.ReadAsync(cancellationToken);
        var isSamePair = cancel.Verdict.Fined is not null
            && await store.HasPairAsync(trip.CustomerId, cancel.RiderId, cancel.At.AddDays(-values.WholeNumber(RideSettings.SamePairDays)), cancellationToken);
        var record = new CancelRecord(cancel, trip, values.WholeNumber(RideSettings.FinePaisa), isSamePair);

        if (cancel.Verdict.Fined is { } person)
        {
            await GiveAsync(record, person, cancel.FinePaisa, cancellationToken);
        }

        if (record.CountsFor is { } account)
        {
            await CountInAsync(account, cancellationToken);
        }

        store.Add(record);
    }

    public async Task GiveAsync(CancelRecord record, TripPerson person, long paisa, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);

        if (paisa == 0)
        {
            return;
        }

        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var share = paisa * values.WholeNumber(RideSettings.FineSharePercent) / WholePercent;
        var gift = share == 0 || (person == TripPerson.Customer && !record.HadTravelled)
            ? null
            : new FineGift(record.AccountOf(person == TripPerson.Customer ? TripPerson.Rider : TripPerson.Customer), share);
        var id = record.Id.Value;
        store.Add(new Fine(new FineId(id), record.AccountOf(person), person, record.TripId, paisa, gift, now));

        if (person != TripPerson.Rider)
        {
            return;
        }

        await publisher.PublishAsync(new EarnerFined(id, record.RiderId, paisa, now), record.RiderId.ToString());

        if (gift is not null)
        {
            var waits = record.IsSamePair || await CountAdvancesAsync(gift.AccountId, now, cancellationToken) >= values.WholeNumber(RideSettings.AdvancesAMonth);
            store.Add(new FineCredit(new FineCreditId(identifiers.Next()), gift.AccountId, id, CreditReason.RiderCancelled, gift.Paisa, waits, now));
        }
    }

    public async Task CountInAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);
        var after = values.WholeNumber(RideSettings.PauseAfter);

        if (after == 0 || await CountAsync(accountId, cancellationToken) + 1 < after)
        {
            return;
        }

        var now = clock.GetUtcNow();
        var until = now.AddHours(values.WholeNumber(RideSettings.PauseHours));

        if (await store.FindPauseAsync(accountId, cancellationToken) is { } pause)
        {
            pause.Again(now, until);
        }
        else
        {
            store.Add(new Pause(new PauseId(accountId), now, until));
        }

        if (await work.FindAsync(accountId, cancellationToken) is { IsOnline: true } rider)
        {
            rider.GoOffline(now);
        }

        await signals.TellAsync(accountId, cancellationToken);
    }

    public async Task<DateTimeOffset?> FindPauseEndAsync(Guid accountId, CancellationToken cancellationToken) =>
        await store.FindPauseAsync(accountId, cancellationToken) is { } pause && pause.HoldsAt(clock.GetUtcNow()) ? pause.Until : null;

    public async Task<TripExtras> OfferAsync(Guid accountId, CancellationToken cancellationToken) => new(
        [.. (await store.ListAsync(accountId, cancellationToken)).Where(fine => fine.CanBeCarried()).Select(fine => new CarriedPart(fine.Id.Value, fine.Paisa))],
        [
            .. (await store.ListCreditsAsync(accountId, cancellationToken))
                .Where(credit => credit.State == CreditState.Open)
                .Select(credit => new CarriedPart(credit.Id.Value, credit.Paisa)),
        ]);

    public async Task PutOnAsync(Trip trip, TripExtras shown, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(shown);
        var open = await OfferAsync(trip.CustomerId, cancellationToken);
        var carried = new TripExtras([.. shown.Fines.Intersect(open.Fines)], [.. shown.Credits.Intersect(open.Credits)]).Fit(trip.Plan.Price.Total());

        foreach (var fine in (await store.ListAsync(trip.CustomerId, cancellationToken)).Where(one => carried.Fines.Any(part => part.Id == one.Id.Value)))
        {
            fine.PutOn(trip.Id.Value);
        }

        foreach (var credit in (await store.ListCreditsAsync(trip.CustomerId, cancellationToken)).Where(one => carried.Credits.Any(part => part.Id == one.Id.Value)))
        {
            credit.PutOn(trip.Id.Value);
        }

        if (!carried.IsEmpty())
        {
            trip.Carry(carried);
        }
    }

    public async Task ReleaseAsync(Trip trip, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(trip);

        if (trip.Extras.IsEmpty())
        {
            return;
        }

        await store.LockAsync(trip.CustomerId, cancellationToken);

        foreach (var fine in await store.ListCarriedAsync(trip.Id.Value, cancellationToken))
        {
            fine.Release();
        }

        foreach (var credit in await store.ListCarriedCreditsAsync(trip.Id.Value, cancellationToken))
        {
            credit.Release();
        }

        trip.Carry(TripExtras.None);
    }

    public async Task SettleAsync(Trip trip, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(trip);
        var ending = trip.Ending!;

        if (ending.TotalPaisa == 0)
        {
            await ReleaseAsync(trip, cancellationToken);
            return;
        }

        var now = clock.GetUtcNow();
        var fits = trip.Extras.Fit(ending.TotalPaisa);
        var fines = await store.ListCarriedAsync(trip.Id.Value, cancellationToken);

        foreach (var fine in fines)
        {
            fine.Take(now);
        }

        foreach (var credit in await store.ListCarriedCreditsAsync(trip.Id.Value, cancellationToken))
        {
            if (fits.Credits.Any(part => part.Id == credit.Id.Value))
            {
                credit.Use();
            }
            else
            {
                credit.Release();
            }
        }

        trip.Carry(fits);
        await publisher.PublishAsync(
            new OrderFinished(
                OrderKind,
                trip.Id.Value,
                trip.RiderId!.Value,
                trip.CustomerId,
                trip.Steps[^1].At,
                trip.PayWay == PayWay.Cash,
                new OrderParts(ending.TotalPaisa, 0, ending.FeePaisa, 0, fits.Credits.Sum(part => part.Paisa)),
                [.. fines.Select(fine => new CollectedFine(fine.Id.Value, fine.Paisa, fine.Gift?.AccountId, fine.Gift?.Paisa ?? 0))],
                null,
                ending.NeedsLook),
            trip.Id.Value.ToString());
    }

    public async Task RemoveAsync(Fine fine, Trip? carrier, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fine);
        var now = clock.GetUtcNow();

        if (fine.State == FineState.Removed)
        {
            return;
        }

        if (fine.Person == TripPerson.Rider)
        {
            await publisher.PublishAsync(new EarnerFineRemoved(fine.Id.Value, fine.AccountId), fine.AccountId.ToString());

            if (await store.FindWaitingAsync(fine.Id.Value, cancellationToken) is { } waiting)
            {
                waiting.Free();
            }
        }
        else if (fine.State == FineState.Taken)
        {
            store.Add(new FineCredit(new FineCreditId(identifiers.Next()), fine.AccountId, fine.Id.Value, CreditReason.WrongFine, fine.Paisa, false, now));
        }
        else if (fine.State == FineState.OnTrip)
        {
            carrier?.DropFine(fine.Id.Value);
        }

        fine.Remove(now);
        await signals.TellAsync(fine.AccountId, cancellationToken);
    }

    private async Task<int> CountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var hours = (await settings.ReadAsync(cancellationToken)).WholeNumber(RideSettings.CancelCountHours);
        var since = clock.GetUtcNow().AddHours(-hours);
        var last = (await store.FindPauseAsync(accountId, cancellationToken))?.GivenAt;
        return await store.CountCancelsAsync(accountId, last > since ? last.Value : since, cancellationToken);
    }

    private async Task<int> CountAdvancesAsync(Guid accountId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var today = TimeZoneInfo.ConvertTime(now, calendar.Zone);
        return (await store.ListCreditsAsync(accountId, cancellationToken))
            .Select(credit => (credit.IsAdvance, Given: TimeZoneInfo.ConvertTime(credit.GivenAt, calendar.Zone)))
            .Count(credit => credit.IsAdvance && (credit.Given.Year, credit.Given.Month) == (today.Year, today.Month));
    }
}

public sealed class FineNews(IFineStore store)
{
    public async Task LearnTakenAsync(Guid fineId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        if (await store.FindAsync(fineId, cancellationToken) is { State: FineState.Open } fine)
        {
            fine.Take(at);
        }

        if (await store.FindWaitingAsync(fineId, cancellationToken) is { } credit)
        {
            await store.LockAsync(credit.AccountId, cancellationToken);
            credit.Free();
        }
    }
}
