using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.People;
using Platform.Identity.Application.Rules;
using Platform.Identity.Application.WorkPhotos;
using Platform.Identity.Contracts.Events;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.People;
using Platform.Identity.Domain.Riders;

namespace Platform.Identity.Application.Riders;

public sealed class Standings(
    IRiderStore riders,
    IPaperStore papers,
    IPersonStore people,
    VehicleNeedsReader needs,
    IPaperCatalog catalog,
    ReadinessReader readiness,
    WorkPhotoBook photos,
    IEventPublisher publisher,
    LocalCalendar calendar,
    TimeProvider clock)
{
    public async Task RefreshAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (await people.FindAsync(accountId, cancellationToken) is not { } person)
        {
            return;
        }

        var own = await papers.ListAsync(accountId, cancellationToken);
        var isChecked = own.Any(paper => paper.State == PaperState.Accepted && paper.Kind == catalog.Proof.Key);

        if (person.Stand(isChecked ? new PersonStanding(true, person.IsWoman) : PersonStanding.None))
        {
            await publisher.PublishAsync(
                new PersonChecked(accountId, person.Standing.IsChecked, person.Standing.IsWoman, person.Version),
                accountId.ToString());
        }

        if (await riders.FindAsync(accountId, cancellationToken) is { } rider
            && rider.Stand(await ReadAsync(rider, person, own, cancellationToken), clock.GetUtcNow()))
        {
            var (mayRide, vehicle, seats, goodUntil, isWoman) = rider.Standing;
            await publisher.PublishAsync(
                new RiderProfileChanged(accountId, mayRide, vehicle, seats, goodUntil, isWoman, rider.Version), accountId.ToString());
        }
    }

    private async Task<RiderStanding> ReadAsync(
        RiderProfile rider, Person person, IReadOnlyCollection<Paper> own, CancellationToken cancellationToken)
    {
        if (rider.State != RiderState.Approved || rider.LessonPassedAt is null)
        {
            return RiderStanding.None;
        }

        var vehicles = await riders.ListVehiclesAsync(rider.AccountId, cancellationToken);
        var kind = vehicles.SingleOrDefault(vehicle => vehicle.Id == rider.VehicleInUse)?.Kind;
        var photoDay = await photos.KeepAsync(rider, cancellationToken);
        return !(photoDay < clock.GetDate(calendar.Zone))
            && await readiness.ReadAsync(rider, vehicles, own, cancellationToken) is { AreAllGood: true } ready
            && await needs.FindAsync(kind, cancellationToken) is { } needed
                ? new RiderStanding(true, kind, needed.Seats, new[] { ready.GoodUntil, photoDay }.Min(), person.IsWoman)
                : RiderStanding.None;
    }
}

public sealed class StandingRound(
    IRiderStore riders, Standings standings, WorkPhotoBook photos, IUnitOfWork work, LocalCalendar calendar, TimeProvider clock)
{
    private const int AtOnce = 100;

    public async Task WatchAsync(CancellationToken cancellationToken)
    {
        var today = clock.GetStartOfDay(calendar.Zone).ToUniversalTime();
        var areOn = (await photos.ReadRulesAsync(cancellationToken)).IsNeeded;
        IReadOnlyList<Guid> due;

        do
        {
            due = await riders.ListDueAsync(today, areOn, AtOnce, cancellationToken);

            foreach (var account in due)
            {
                await work.ExecuteAsync(
                    async token =>
                    {
                        await riders.LockAsync(account, token);
                        await standings.RefreshAsync(account, token);
                        return Result.Success(Unit.Value);
                    },
                    keepChangesOnFailure: false,
                    cancellationToken);
            }
        }
        while (due.Count == AtOnce);
    }
}
