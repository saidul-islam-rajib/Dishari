using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Sessions;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Accounts;

public sealed record OwnAccount(Guid Id, string Name, string? Number, string? Email, bool ShowsNumber);

public sealed record ReadOwnAccount : IQuery<OwnAccount>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadOwnAccountHandler(IAccountStore accounts, IPersonalData personalData, ICurrentUser user)
    : IRequestHandler<ReadOwnAccount, OwnAccount>
{
    public async Task<Result<OwnAccount>> HandleAsync(ReadOwnAccount request, CancellationToken cancellationToken)
    {
        var account = await accounts.FindAsync(new AccountId(user.AccountId!.Value), cancellationToken);

        return account is null
            ? new Error(SessionErrorCodes.Ended, ErrorKind.Unauthenticated)
            : new OwnAccount(
                account.Id.Value,
                account.Name,
                Reveal(account.NumberContent),
                Reveal(account.EmailContent),
                account.ShowsNumber);
    }

    private string? Reveal(byte[]? content) => content is null ? null : personalData.Reveal(content);
}
