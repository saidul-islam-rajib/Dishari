using Platform.Accounts.Domain.Settings;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Settings;

public sealed class ChangeStamps(IIdentifierSource identifiers, TimeProvider clock, ICurrentUser user)
{
    public ChangeStamp Next(string? reason = null) =>
        new(identifiers.Next(), clock.GetUtcNow(), user.AccountId, reason?.Trim());
}
