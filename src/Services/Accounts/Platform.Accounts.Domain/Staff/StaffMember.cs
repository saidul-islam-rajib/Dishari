using Platform.Accounts.Domain.Accounts;
using Platform.Domain;

namespace Platform.Accounts.Domain.Staff;

public readonly record struct StaffId(Guid Value) : IEntityId<StaffId>
{
    public static StaffId From(Guid value) => new(value);
}

public enum StaffState
{
    Invited,
    Active,
    Blocked,
}

public static class StaffErrorCodes
{
    public const string Unknown = "staff.unknown";
    public const string AlreadyInvited = "staff.already_invited";
    public const string WrongInvitation = "staff.wrong_invitation";
    public const string WrongSetupCode = "staff.wrong_setup_code";
    public const string OwnerExists = "staff.owner_exists";
    public const string WrongPassword = "staff.wrong_password";
    public const string WrongSecondStep = "staff.wrong_second_step";
    public const string WrongSignIn = "staff.wrong_sign_in";
    public const string Locked = "staff.locked";
    public const string NotActive = "staff.not_active";
    public const string IsOwner = "staff.is_owner";
    public const string IsSelf = "staff.is_self";
}

public sealed record SignInLimits(int Tries, TimeSpan LockedFor);

public sealed class StaffMember : AggregateRoot<StaffId>
{
    private StaffMember(StaffId id, AccountId accountId, DateTimeOffset now)
        : base(id)
    {
        AccountId = accountId;
        JoinedAt = now;
    }

    private StaffMember()
    {
    }

    public AccountId AccountId { get; private set; }

    public StaffState State { get; private set; }

    public DateTimeOffset JoinedAt { get; private set; }

    public DateTimeOffset? LastSignedInAt { get; private set; }

    public byte[]? InvitationHash { get; private set; }

    public DateTimeOffset? InvitationEndsAt { get; private set; }

    public byte[] SecondStepSecret { get; private set; } = [];

    public string? PasswordHash { get; private set; }

    public IReadOnlyList<string> SpareCodeHashes { get; private set; } = [];

    public long LastCodeStep { get; private set; }

    public int FailedTries { get; private set; }

    public DateTimeOffset? LockedUntil { get; private set; }

    public static StaffMember Invite(
        StaffId id,
        AccountId accountId,
        string invitation,
        byte[] secondStepSecret,
        DateTimeOffset endsAt,
        DateTimeOffset now)
    {
        var member = new StaffMember(id, accountId, now);
        member.InviteAgain(invitation, secondStepSecret, endsAt);
        return member;
    }

    public void InviteAgain(string invitation, byte[] secondStepSecret, DateTimeOffset endsAt)
    {
        State = StaffState.Invited;
        InvitationHash = SecretHash.Of(invitation);
        InvitationEndsAt = endsAt;
        SecondStepSecret = secondStepSecret;
        PasswordHash = null;
        SpareCodeHashes = [];
        LastCodeStep = 0;
        ForgetFailures();
    }

    public bool AcceptsInvitation(DateTimeOffset now) => State == StaffState.Invited && now < InvitationEndsAt;

    public void Activate(string passwordHash, IEnumerable<string> spareCodes, long codeStep)
    {
        State = StaffState.Active;
        PasswordHash = passwordHash;
        SpareCodeHashes = [.. spareCodes.Select(HashText)];
        LastCodeStep = codeStep;
        InvitationHash = null;
        InvitationEndsAt = null;
    }

    public bool IsLocked(DateTimeOffset now) => now < LockedUntil;

    public void CountFailure(SignInLimits limits, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(limits);
        FailedTries++;

        if (FailedTries >= limits.Tries)
        {
            FailedTries = 0;
            LockedUntil = now + limits.LockedFor;
        }
    }

    public bool UseCodeStep(long? step)
    {
        if (step is not { } used || used <= LastCodeStep)
        {
            return false;
        }

        LastCodeStep = used;
        return true;
    }

    public bool UseSpareCode(string code)
    {
        if (string.IsNullOrEmpty(code) || !SpareCodeHashes.Contains(HashText(code)))
        {
            return false;
        }

        SpareCodeHashes = [.. SpareCodeHashes.Except([HashText(code)])];
        return true;
    }

    public void SignedIn(DateTimeOffset now)
    {
        LastSignedInAt = now;
        ForgetFailures();
    }

    public void Block() => State = StaffState.Blocked;

    private static string HashText(string code) => Convert.ToHexStringLower(SecretHash.Of(code));

    private void ForgetFailures()
    {
        FailedTries = 0;
        LockedUntil = null;
    }
}
