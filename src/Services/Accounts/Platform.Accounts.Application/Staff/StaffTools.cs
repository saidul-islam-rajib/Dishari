using System.Buffers.Text;
using System.Security.Cryptography;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Staff;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Staff;

public interface IPasswords
{
    string Hash(string password);

    bool Matches(string? hash, string password);
}

public interface ISecondStep
{
    string CreateSecret();

    long? FindStep(string secret, string code);

    string CreateAddress(string secret, string person);
}

public interface IStaffStore
{
    Task<StaffMember?> FindAsync(AccountId accountId, CancellationToken cancellationToken);

    Task<StaffMember?> FindByInvitationAsync(byte[] invitationHash, CancellationToken cancellationToken);

    Task<IReadOnlyList<StaffRow>> ListAsync(Guid? after, int size, CancellationToken cancellationToken);

    void Add(StaffMember member);
}

public sealed record StaffRow(StaffMember Member, Account Account, IReadOnlyList<Guid> Roles);

public static class PasswordRules
{
    public const int MinimumLength = 12;
    public const int MaximumLength = 128;
    private const int FewestDifferent = 5;

    public static bool Accepts(string? password) =>
        password is { Length: >= MinimumLength and <= MaximumLength } && password.Distinct().Count() >= FewestDifferent;
}

public static class StaffSecrets
{
    private const int InvitationBytes = 32;
    private const int SpareCodeLength = 10;
    private const int SpareCodes = 10;
    private const string SpareCodeLetters = "abcdefghjkmnpqrstuvwxyz23456789";

    public static string CreateInvitation() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(InvitationBytes));

    public static IReadOnlyList<string> CreateSpareCodes() =>
        [.. Enumerable.Range(0, SpareCodes).Select(_ => RandomNumberGenerator.GetString(SpareCodeLetters, SpareCodeLength))];
}

public sealed record Invitation(Guid AccountId, string Token, DateTimeOffset EndsAt) : IAuditedResult
{
    string IAuditedResult.AuditTarget => AccountId.ToString();
}

public sealed class StaffInviter(
    IStaffStore staff,
    ISecondStep secondStep,
    IPersonalData personalData,
    ISettings settings,
    IIdentifierSource identifiers,
    TimeProvider clock)
{
    public async Task<Invitation> InviteAsync(AccountId accountId, StaffMember? known, CancellationToken cancellationToken)
    {
        var hours = (await settings.ReadAsync(cancellationToken)).WholeNumber(AccountSettings.StaffInvitationHours);
        var token = StaffSecrets.CreateInvitation();
        var secret = personalData.Protect(secondStep.CreateSecret());
        var now = clock.GetUtcNow();
        var endsAt = now.AddHours(hours);

        if (known is null)
        {
            staff.Add(StaffMember.Invite(new StaffId(identifiers.Next()), accountId, token, secret, endsAt, now));
        }
        else
        {
            known.InviteAgain(token, secret, endsAt);
        }

        return new Invitation(accountId.Value, token, endsAt);
    }
}
