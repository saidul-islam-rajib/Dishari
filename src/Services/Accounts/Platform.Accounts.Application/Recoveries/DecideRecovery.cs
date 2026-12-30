using FluentValidation;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Ages;
using Platform.Accounts.Application.QuickKeys;
using Platform.Accounts.Application.SecondLocks;
using Platform.Accounts.Application.Sessions;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Recoveries;
using Platform.Accounts.Domain.Sessions;
using Platform.Application;
using Platform.Contacts;
using Platform.Domain;

namespace Platform.Accounts.Application.Recoveries;

public sealed record RecoveryView(
    Guid Id,
    Guid? AccountId,
    string? AccountName,
    string GivenName,
    string OldNumber,
    string NewNumber,
    string? Note,
    DateTimeOffset RequestedAt,
    DateTimeOffset DecidableFrom,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? ObjectedAt) : IPersonRecord;

public sealed record ListRecoveries(Guid? After, int? Size) : IQuery<Page<RecoveryView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.RecoverAccounts);
}

public sealed class ListRecoveriesValidator : AbstractValidator<ListRecoveries>
{
    public ListRecoveriesValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListRecoveriesHandler(
    IRecoveryStore recoveries,
    IAccountStore accounts,
    IPersonalData personalData,
    TimeProvider clock) : IRequestHandler<ListRecoveries, Page<RecoveryView>>
{
    public async Task<Result<Page<RecoveryView>>> HandleAsync(ListRecoveries request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var open = await recoveries.ListOpenAsync(request.After, size + 1, clock.GetUtcNow(), cancellationToken);
        var names = await accounts.ReadNamesAsync(
            [.. open.Select(recovery => recovery.AccountId).OfType<AccountId>()], cancellationToken);

        return open.Select(recovery => new RecoveryView(
            recovery.Id.Value,
            recovery.AccountId?.Value,
            recovery.AccountId is { } account ? names.GetValueOrDefault(account) : null,
            recovery.Name,
            Mask(recovery.OldNumberContent),
            Mask(recovery.NewNumberContent),
            recovery.Note,
            recovery.RequestedAt,
            recovery.DecidableFrom,
            recovery.ExpiresAt,
            recovery.ObjectedAt)).ToPage(size);
    }

    private string Mask(byte[] content) => PhoneNumber.Create(personalData.Reveal(content)).Value.ToString();
}

public sealed record DecideRecovery(Guid RecoveryId, bool Approve, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.RecoverAccounts);

    public AuditSubject Audit =>
        new(Approve ? "recoveries.approve" : "recoveries.decline", RecoveryId.ToString(), Reason);
}

public sealed class DecideRecoveryHandler(
    IRecoveryStore recoveries,
    IAccountStore accounts,
    GuardianNumbers guardians,
    ISecondLockStore secondLocks,
    IQuickKeyStore quickKeys,
    ISessionStore sessions,
    SessionKeeper keeper,
    TimeProvider clock) : IRequestHandler<DecideRecovery, Unit>
{
    public async Task<Result<Unit>> HandleAsync(DecideRecovery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await recoveries.FindAsync(new RecoveryId(request.RecoveryId), cancellationToken) is not { } recovery)
        {
            return new Error(RecoveryErrorCodes.Unknown, ErrorKind.NotFound, "recoveryId");
        }

        var decided = recovery.Decide(request.Approve, clock.GetUtcNow());

        if (!decided.Succeeded || !request.Approve)
        {
            return decided;
        }

        if (await accounts.FindByNumberAsync(recovery.NewNumberIndex, cancellationToken) is not null)
        {
            return new Error(AccountErrorCodes.NumberInUse, ErrorKind.Conflict);
        }

        var accountId = recovery.AccountId!.Value;
        var account = await accounts.FindAsync(accountId, cancellationToken);
        await guardians.MoveAsync(account!, recovery.NewNumber, cancellationToken);
        account!.MoveTo(recovery.NewNumber);

        if (await secondLocks.FindAsync(accountId, cancellationToken) is { } secondLock)
        {
            secondLocks.Remove(secondLock);
        }

        await quickKeys.RemoveAsync(accountId, except: null, cancellationToken);
        keeper.End(await sessions.ListOpenAsync(accountId, cancellationToken), SessionEnd.AccountMoved);
        return Unit.Value;
    }
}
