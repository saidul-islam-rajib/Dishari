using Platform.Accounts.Domain.Accounts;
using Platform.Domain;

namespace Platform.Accounts.Domain.SecondLocks;

public readonly record struct SecondLockId(Guid Value) : IEntityId<SecondLockId>
{
    public static SecondLockId From(Guid value) => new(value);
}

public static class SecondLockErrorCodes
{
    public const string Needed = "second_lock.needed";
    public const string Wrong = "second_lock.wrong";
    public const string Paused = "second_lock.paused";
    public const string AlreadyOn = "second_lock.already_on";
    public const string IsOff = "second_lock.is_off";
    public const string OwnNumber = "second_lock.own_number";
}

public sealed record SecondLockLimits(int Tries, TimeSpan PausedFor);

public sealed class SecondLock : AggregateRoot<SecondLockId>
{
    private SecondLock(SecondLockId id, AccountId accountId, byte[] secret)
        : base(id)
    {
        AccountId = accountId;
        KeyContent = secret;
    }

    private SecondLock()
    {
    }

    public AccountId AccountId { get; private set; }

    public byte[] KeyContent { get; private set; } = [];

    public DateTimeOffset? TurnedOnAt { get; private set; }

    public IReadOnlyList<string> SpareCodeHashes { get; private set; } = [];

    public long LastCodeStep { get; private set; }

    public int FailedTries { get; private set; }

    public DateTimeOffset? PausedUntil { get; private set; }

    public byte[]? BackupContent { get; private set; }

    public byte[]? BackupIndex { get; private set; }

    public bool IsOn => TurnedOnAt is not null;

    public static SecondLock Prepare(SecondLockId id, AccountId accountId, byte[] key) => new(id, accountId, key);

    public Result<Unit> ChangeKey(byte[] key)
    {
        if (IsOn)
        {
            return new Error(SecondLockErrorCodes.AlreadyOn, ErrorKind.Conflict);
        }

        KeyContent = key;
        return Unit.Value;
    }

    public Result<Unit> TurnOn(long? codeStep, IEnumerable<string> spareCodes, DateTimeOffset now)
    {
        if (IsOn)
        {
            return new Error(SecondLockErrorCodes.AlreadyOn, ErrorKind.Conflict);
        }

        if (codeStep is not { } step)
        {
            return CreateWrong();
        }

        LastCodeStep = step;
        SpareCodeHashes = [.. spareCodes.Select(HashText)];
        TurnedOnAt = now;
        return Unit.Value;
    }

    public Result<Unit> Open(long? codeStep, string? entered, SecondLockLimits limits, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(limits);

        if (now < PausedUntil)
        {
            return CreatePaused(PausedUntil.Value - now);
        }

        if (UseCodeStep(codeStep) || UseSpareCode(entered))
        {
            FailedTries = 0;
            PausedUntil = null;
            return Unit.Value;
        }

        FailedTries++;

        if (FailedTries < limits.Tries)
        {
            return CreateWrong();
        }

        FailedTries = 0;
        PausedUntil = now + limits.PausedFor;
        return CreatePaused(limits.PausedFor);
    }

    public void NameBackup(ProtectedContact number)
    {
        ArgumentNullException.ThrowIfNull(number);
        BackupContent = number.Content;
        BackupIndex = number.Index;
    }

    public bool HasBackup(byte[] index) => BackupIndex is { } own && own.AsSpan().SequenceEqual(index);

    private static Error CreateWrong() => new(SecondLockErrorCodes.Wrong, ErrorKind.Invalid, "secondCode");

    private static Error CreatePaused(TimeSpan left) => new(
        SecondLockErrorCodes.Paused,
        ErrorKind.Limited,
        "secondCode",
        new Dictionary<string, object> { ["minutes"] = (int)Math.Ceiling(left.TotalMinutes) });

    private static string HashText(string code) => Convert.ToHexStringLower(SecretHash.Of(code));

    private bool UseCodeStep(long? step)
    {
        if (step is not { } used || used <= LastCodeStep)
        {
            return false;
        }

        LastCodeStep = used;
        return true;
    }

    private bool UseSpareCode(string? code)
    {
        if (string.IsNullOrEmpty(code) || !SpareCodeHashes.Contains(HashText(code)))
        {
            return false;
        }

        SpareCodeHashes = [.. SpareCodeHashes.Except([HashText(code)])];
        return true;
    }
}
