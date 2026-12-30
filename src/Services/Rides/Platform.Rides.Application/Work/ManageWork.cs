using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Domain.Fines;
using Platform.Rides.Domain.Work;

namespace Platform.Rides.Application.Work;

public sealed record ReadWork : IQuery<OwnWork>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadWorkHandler(WorkDesk desk, IWorkStore store, ICurrentUser user) : IRequestHandler<ReadWork, OwnWork>
{
    public async Task<Result<OwnWork>> HandleAsync(ReadWork request, CancellationToken cancellationToken) =>
        await desk.DescribeAsync(await store.FindAsync(user.AccountId!.Value, cancellationToken), cancellationToken);
}

public sealed record GoOnline : ICommand<OwnWork>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class GoOnlineHandler(WorkDesk desk, ICurrentUser user) : IRequestHandler<GoOnline, OwnWork>
{
    public async Task<Result<OwnWork>> HandleAsync(GoOnline request, CancellationToken cancellationToken)
    {
        var found = await desk.TakeAsync(cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<OwnWork>(found.Errors);
        }

        if (await desk.FindPauseEndAsync(cancellationToken) is not null)
        {
            return new Error(FineErrorCodes.Paused, ErrorKind.Forbidden);
        }

        var limits = await desk.ReadLimitsAsync(cancellationToken);

        if (found.Value.StateAt(desk.Now, desk.Today, limits) == WorkState.MustRest)
        {
            return new Error(WorkErrorCodes.MustRest, ErrorKind.Conflict);
        }

        found.Value.GoOnline(user.SessionId, desk.Now, limits);
        return await desk.DescribeAsync(found.Value, cancellationToken);
    }
}

public sealed record StayOnline : ICommand<OwnWork>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class StayOnlineHandler(WorkDesk desk, IWorkStore store, ICurrentUser user) : IRequestHandler<StayOnline, OwnWork>
{
    public async Task<Result<OwnWork>> HandleAsync(StayOnline request, CancellationToken cancellationToken)
    {
        var account = user.AccountId!.Value;
        await store.LockAsync(account, cancellationToken);
        var rider = await store.FindAsync(account, cancellationToken);

        if (rider is not { IsOnline: true })
        {
            return new Error(WorkErrorCodes.NotOnline, ErrorKind.Conflict);
        }

        if (rider.PhoneSession != user.SessionId)
        {
            return new Error(WorkErrorCodes.OtherPhone, ErrorKind.Conflict);
        }

        rider.See(desk.Now);
        return await desk.DescribeAsync(rider, cancellationToken);
    }
}

public sealed record GoOffline : ICommand<OwnWork>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class GoOfflineHandler(WorkDesk desk, IWorkStore store, ICurrentUser user) : IRequestHandler<GoOffline, OwnWork>
{
    public async Task<Result<OwnWork>> HandleAsync(GoOffline request, CancellationToken cancellationToken)
    {
        var account = user.AccountId!.Value;
        await store.LockAsync(account, cancellationToken);
        var rider = await store.FindAsync(account, cancellationToken);
        rider?.GoOffline(desk.Now);
        return await desk.DescribeAsync(rider, cancellationToken);
    }
}

public sealed record ChooseWork(bool TakesRides, bool TakesSaver, bool OnlyWomen) : ICommand<OwnWork>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ChooseWorkHandler(WorkDesk desk) : IRequestHandler<ChooseWork, OwnWork>
{
    public async Task<Result<OwnWork>> HandleAsync(ChooseWork request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await desk.TakeAsync(cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<OwnWork>(found.Errors);
        }

        if (request.OnlyWomen && found.Value.Standing.IsWoman != true)
        {
            return new Error(WorkErrorCodes.OnlyForWomen, ErrorKind.Invalid, "onlyWomen");
        }

        found.Value.Choose(new WorkChoices(request.TakesRides, request.TakesSaver, request.OnlyWomen));
        return await desk.DescribeAsync(found.Value, cancellationToken);
    }
}

public sealed record HeadHome(Place? Goal) : ICommand<OwnWork>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class HeadHomeValidator : AbstractValidator<HeadHome>
{
    public HeadHomeValidator() =>
        RuleFor(request => request.Goal).Must(goal => goal is null || goal.IsReal).WithErrorCode(RequestErrorCodes.OutOfRange);
}

public sealed class HeadHomeHandler(WorkDesk desk, ISettings settings) : IRequestHandler<HeadHome, OwnWork>
{
    public async Task<Result<OwnWork>> HandleAsync(HeadHome request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await desk.TakeAsync(cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<OwnWork>(found.Errors);
        }

        if (!found.Value.IsOnline)
        {
            return new Error(WorkErrorCodes.NotOnline, ErrorKind.Conflict);
        }

        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(RideSettings.TripsHomeADay);

        if (request.Goal is not null && (found.Value.Home?.UsedOn(desk.Today) ?? 0) >= most)
        {
            return new Error(WorkErrorCodes.NoTripsHome, ErrorKind.Conflict);
        }

        found.Value.HeadHome(request.Goal is { } goal ? Place.Create(goal.Latitude, goal.Longitude) : null, desk.Today);
        return await desk.DescribeAsync(found.Value, cancellationToken);
    }
}

public sealed class RiderNews(IWorkStore store, TimeProvider clock)
{
    public async Task LearnAsync(Guid accountId, RiderStanding standing, CancellationToken cancellationToken)
    {
        await store.LockAsync(accountId, cancellationToken);
        var rider = await store.FindAsync(accountId, cancellationToken);

        if (rider is null)
        {
            rider = new Rider(new RiderId(accountId));
            store.Add(rider);
        }

        rider.Learn(standing, clock.GetUtcNow());
    }
}

public sealed class SilentRiders(IWorkStore store, IUnitOfWork work, ISettings settings, TimeProvider clock)
{
    public async Task SendOfflineAsync(CancellationToken cancellationToken)
    {
        var minutes = (await settings.ReadAsync(cancellationToken)).WholeNumber(RideSettings.SilentMinutes);
        var old = clock.GetUtcNow().AddMinutes(-minutes);

        foreach (var account in await store.ListSilentAsync(old, cancellationToken))
        {
            await work.ExecuteAsync(
                async token =>
                {
                    await store.LockAsync(account, token);
                    var rider = await store.FindAsync(account, token);

                    if (rider is { IsOnline: true, SeenAt: { } seen } && seen < old)
                    {
                        rider.GoOffline(seen);
                    }

                    return Result.Success(Unit.Value);
                },
                keepChangesOnFailure: false,
                cancellationToken);
        }
    }
}
