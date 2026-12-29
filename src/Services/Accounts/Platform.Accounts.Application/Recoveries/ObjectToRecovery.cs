using Platform.Accounts.Domain.Accounts;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Recoveries;

public sealed record OwnRecoveryView(Guid Id, DateTimeOffset RequestedAt, bool Objected);

public sealed record ListOwnRecoveries : IQuery<IReadOnlyList<OwnRecoveryView>>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ListOwnRecoveriesHandler(IRecoveryStore recoveries, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<ListOwnRecoveries, IReadOnlyList<OwnRecoveryView>>
{
    public async Task<Result<IReadOnlyList<OwnRecoveryView>>> HandleAsync(
        ListOwnRecoveries request,
        CancellationToken cancellationToken)
    {
        var open = await recoveries.ListOpenAsync(new AccountId(user.AccountId!.Value), clock.GetUtcNow(), cancellationToken);

        return Result.Success<IReadOnlyList<OwnRecoveryView>>(
        [
            .. open.Select(recovery => new OwnRecoveryView(
                recovery.Id.Value, recovery.RequestedAt, recovery.ObjectedAt is not null)),
        ]);
    }
}

public sealed record ObjectToRecoveries : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ObjectToRecoveriesHandler(IRecoveryStore recoveries, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<ObjectToRecoveries, Unit>
{
    public async Task<Result<Unit>> HandleAsync(ObjectToRecoveries request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();

        foreach (var recovery in await recoveries.ListOpenAsync(new AccountId(user.AccountId!.Value), now, cancellationToken))
        {
            recovery.RecordObjection(now);
        }

        return Unit.Value;
    }
}
