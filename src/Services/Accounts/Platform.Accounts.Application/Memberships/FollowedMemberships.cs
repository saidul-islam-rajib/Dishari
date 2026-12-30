using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Memberships;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Memberships;

public sealed class FollowedMemberships(
    IMembershipStore memberships, IAccountStore accounts, IIdentifierSource identifiers, TimeProvider clock)
{
    public async Task<Result<Unit>> FollowAsync(Guid account, string type, bool isAllowed, CancellationToken cancellationToken)
    {
        var accountId = new AccountId(account);
        var now = clock.GetUtcNow();
        var membership = await memberships.FindAsync(accountId, type, cancellationToken);

        if ((membership?.State == MembershipState.Approved) == isAllowed)
        {
            return Unit.Value;
        }

        if (!isAllowed)
        {
            return membership!.Remove(null, identifiers.Next(), now);
        }

        if (membership is null)
        {
            if (await accounts.FindAsync(accountId, cancellationToken) is null)
            {
                return Unit.Value;
            }

            membership = Membership.Ask(new MembershipId(identifiers.Next()), accountId, type, now);
            memberships.Add(membership);
        }
        else if (membership.State != MembershipState.Asked)
        {
            membership.AskAgain(now);
        }

        return membership.Decide(approve: true, null, identifiers.Next(), now);
    }
}
