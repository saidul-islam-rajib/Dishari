using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Domain.Accounts;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Sessions;

public sealed record SessionNumber(string? Number);

public sealed record ReadSessionNumber(Guid AccountId) : IQuery<SessionNumber>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class ReadSessionNumberHandler(IAccountStore accounts, IPersonalData personalData)
    : IRequestHandler<ReadSessionNumber, SessionNumber>
{
    public async Task<Result<SessionNumber>> HandleAsync(ReadSessionNumber request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = await accounts.FindAsync(new AccountId(request.AccountId), cancellationToken);
        return new SessionNumber(account?.NumberContent is { } content ? personalData.Reveal(content) : null);
    }
}
