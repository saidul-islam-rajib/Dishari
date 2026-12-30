using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Memberships;
using Platform.Accounts.Domain.Sessions;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Memberships;

public sealed record UserType(string Key, bool NeedsApproval, string? DecidedBy = null);

public interface IUserTypes
{
    IReadOnlyList<UserType> All { get; }
}

public interface IMembershipStore
{
    Task<Membership?> FindAsync(MembershipId id, CancellationToken cancellationToken);

    Task<Membership?> FindAsync(AccountId accountId, string type, CancellationToken cancellationToken);

    Task<IReadOnlyList<Membership>> ListAsync(AccountId accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Membership>> ListWaitingAsync(Guid? after, int size, CancellationToken cancellationToken);

    void Add(Membership membership);
}

public sealed class OpenTypes(IUserTypes types, ISettings settings)
{
    public string Default => types.All.First(type => !type.NeedsApproval).Key;

    public async Task<IReadOnlyList<UserType>> ListAsync(CancellationToken cancellationToken)
    {
        var open = (await settings.ReadAsync(cancellationToken)).List(AccountSettings.OpenTypes);
        return [.. types.All.Where(type => type.Key == Default || open.Contains(type.Key))];
    }

    public async Task<Result<UserType>> FindAsync(string? key, CancellationToken cancellationToken) =>
        (await ListAsync(cancellationToken)).SingleOrDefault(type => type.Key == key) is { } type
            ? type
            : new Error(MembershipErrorCodes.UnknownType, ErrorKind.NotFound, "type");

    public string Read(Session? session, IReadOnlyList<UserType> open, IReadOnlyList<Membership> memberships) =>
        open.Any(type => type.Key == session?.ActingAs && IsAllowed(type, memberships)) ? session!.ActingAs! : Default;

    public Result CheckDecision(string? key) =>
        types.All.Any(type => type.Key == key && type.DecidedBy is not null)
            ? new Error(MembershipErrorCodes.DecidedElsewhere, ErrorKind.Conflict, "type")
            : Result.Success();

    public static bool IsAllowed(UserType type, IReadOnlyList<Membership> memberships)
    {
        ArgumentNullException.ThrowIfNull(type);
        return !type.NeedsApproval
            || memberships.Any(membership => membership.Type == type.Key && membership.State == MembershipState.Approved);
    }
}
