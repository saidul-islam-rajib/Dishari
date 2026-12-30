using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Application.Staff;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.SecondLocks;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.SecondLocks;

public interface ISecondLockStore
{
    Task<SecondLock?> FindAsync(AccountId accountId, CancellationToken cancellationToken);

    void Add(SecondLock secondLock);

    void Remove(SecondLock secondLock);
}

public sealed record SecondCode(string? Code, Guid? BackupRequestId);

public sealed class SecondLockCheck(
    ISecondLockStore locks,
    CodeCheck codes,
    ISecondStep steps,
    IPersonalData personalData,
    ISettings settings,
    TimeProvider clock)
{
    public async Task<Result<Unit>> CheckAsync(
        AccountId accountId,
        PhoneProof? phone,
        SecondCode given,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(given);

        if (await locks.FindAsync(accountId, cancellationToken) is not { IsOn: true } secondLock)
        {
            return Unit.Value;
        }

        if (string.IsNullOrWhiteSpace(given.Code))
        {
            return new Error(
                SecondLockErrorCodes.Needed,
                ErrorKind.Conflict,
                "secondCode",
                new Dictionary<string, object> { ["hasBackup"] = secondLock.BackupIndex is not null });
        }

        return given.BackupRequestId is { } request
            ? await CheckBackupAsync(secondLock, phone, request, given.Code, cancellationToken)
            : await OpenAsync(secondLock, given.Code, cancellationToken);
    }

    public async Task<Result<Unit>> OpenAsync(SecondLock secondLock, string? entered, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(secondLock);
        var values = await settings.ReadAsync(cancellationToken);
        return secondLock.Open(
            FindStep(secondLock, entered),
            entered?.Trim(),
            new SecondLockLimits(
                values.WholeNumber(AccountSettings.SecondLockTries),
                TimeSpan.FromMinutes(values.WholeNumber(AccountSettings.SecondLockPauseMinutes))),
            clock.GetUtcNow());
    }

    public long? FindStep(SecondLock secondLock, string? entered)
    {
        ArgumentNullException.ThrowIfNull(secondLock);
        return string.IsNullOrWhiteSpace(entered)
            ? null
            : steps.FindStep(personalData.Reveal(secondLock.KeyContent), entered.Trim());
    }

    private async Task<Result<Unit>> CheckBackupAsync(
        SecondLock secondLock,
        PhoneProof? phone,
        Guid requestId,
        string entered,
        CancellationToken cancellationToken)
    {
        var code = await codes.CheckAsync(
            phone, requestId, entered, CodePurpose.Backup, ContactKind.Number, cancellationToken);

        if (!code.Succeeded)
        {
            return Result.Failure<Unit>(code.Errors);
        }

        code.Value.Use(clock.GetUtcNow());
        return secondLock.HasBackup(code.Value.ContactIndex)
            ? Unit.Value
            : new Error(SecondLockErrorCodes.Wrong, ErrorKind.Invalid, "secondCode");
    }
}

public sealed record SecondLockView(bool IsOn, int SpareCodesLeft, string? BackupNumber);

public sealed record ReadSecondLock : IQuery<SecondLockView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadSecondLockHandler(ISecondLockStore locks, IPersonalData personalData, ICurrentUser user)
    : IRequestHandler<ReadSecondLock, SecondLockView>
{
    public async Task<Result<SecondLockView>> HandleAsync(ReadSecondLock request, CancellationToken cancellationToken) =>
        await locks.FindAsync(new AccountId(user.AccountId!.Value), cancellationToken) is { IsOn: true } secondLock
            ? new SecondLockView(
                true,
                secondLock.SpareCodeHashes.Count,
                secondLock.BackupContent is { } number ? personalData.Reveal(number) : null)
            : new SecondLockView(false, 0, null);
}

public sealed record SecondLockKey(string Key, string Address);

public sealed record PrepareSecondLock : ICommand<SecondLockKey>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class PrepareSecondLockHandler(
    ISecondLockStore locks,
    IAccountStore accounts,
    ISecondStep steps,
    IPersonalData personalData,
    ICurrentUser user,
    IIdentifierSource identifiers) : IRequestHandler<PrepareSecondLock, SecondLockKey>
{
    public async Task<Result<SecondLockKey>> HandleAsync(PrepareSecondLock request, CancellationToken cancellationToken)
    {
        var accountId = new AccountId(user.AccountId!.Value);
        var key = steps.CreateSecret();
        var content = personalData.Protect(key);

        if (await locks.FindAsync(accountId, cancellationToken) is { } known)
        {
            var changed = known.ChangeKey(content);

            if (!changed.Succeeded)
            {
                return Result.Failure<SecondLockKey>(changed.Errors);
            }
        }
        else
        {
            locks.Add(SecondLock.Prepare(new SecondLockId(identifiers.Next()), accountId, content));
        }

        var account = await accounts.FindAsync(accountId, cancellationToken);
        return new SecondLockKey(key, steps.CreateAddress(key, account!.Name));
    }
}

public sealed record NewSpareCodes(IReadOnlyList<string> Codes);

public sealed record TurnOnSecondLock(string? Code) : ICommand<NewSpareCodes>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class TurnOnSecondLockHandler(
    ISecondLockStore locks,
    SecondLockCheck check,
    ICurrentUser user,
    TimeProvider clock) : IRequestHandler<TurnOnSecondLock, NewSpareCodes>
{
    public async Task<Result<NewSpareCodes>> HandleAsync(TurnOnSecondLock request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await locks.FindAsync(new AccountId(user.AccountId!.Value), cancellationToken) is not { } secondLock)
        {
            return new Error(SecondLockErrorCodes.IsOff, ErrorKind.Conflict);
        }

        var spare = StaffSecrets.CreateSpareCodes();
        var turnedOn = secondLock.TurnOn(check.FindStep(secondLock, request.Code), spare, clock.GetUtcNow());
        return turnedOn.Succeeded ? new NewSpareCodes(spare) : Result.Failure<NewSpareCodes>(turnedOn.Errors);
    }
}

public sealed record TurnOffSecondLock(string? Code) : ICommand<Unit>, IKeepsChangesOnFailure
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class TurnOffSecondLockHandler(ISecondLockStore locks, SecondLockCheck check, ICurrentUser user)
    : IRequestHandler<TurnOffSecondLock, Unit>
{
    public async Task<Result<Unit>> HandleAsync(TurnOffSecondLock request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await locks.FindAsync(new AccountId(user.AccountId!.Value), cancellationToken) is not { IsOn: true } secondLock)
        {
            return new Error(SecondLockErrorCodes.IsOff, ErrorKind.Conflict);
        }

        var opened = await check.OpenAsync(secondLock, request.Code, cancellationToken);

        if (opened.Succeeded)
        {
            locks.Remove(secondLock);
        }

        return opened;
    }
}

public sealed record NameBackupNumber(PhoneProof? Phone, Guid RequestId, string? Code) : ICommand<Unit>, IKeepsChangesOnFailure
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class NameBackupNumberHandler(
    ISecondLockStore locks,
    IAccountStore accounts,
    CodeCheck codes,
    ICurrentUser user,
    TimeProvider clock) : IRequestHandler<NameBackupNumber, Unit>
{
    public async Task<Result<Unit>> HandleAsync(NameBackupNumber request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var accountId = new AccountId(user.AccountId!.Value);

        if (await locks.FindAsync(accountId, cancellationToken) is not { IsOn: true } secondLock)
        {
            return new Error(SecondLockErrorCodes.IsOff, ErrorKind.Conflict);
        }

        var code = await codes.CheckAsync(
            request.Phone, request.RequestId, request.Code, CodePurpose.Backup, ContactKind.Number, cancellationToken);

        if (!code.Succeeded)
        {
            return Result.Failure<Unit>(code.Errors);
        }

        var account = await accounts.FindAsync(accountId, cancellationToken);

        if (account!.IsReachedBy(ContactKind.Number, code.Value.ContactIndex))
        {
            return new Error(SecondLockErrorCodes.OwnNumber, ErrorKind.Invalid, "number");
        }

        code.Value.Use(clock.GetUtcNow());
        secondLock.NameBackup(code.Value.Contact);
        return Unit.Value;
    }
}
