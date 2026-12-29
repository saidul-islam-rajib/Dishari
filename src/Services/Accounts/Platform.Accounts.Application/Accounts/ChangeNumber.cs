using Platform.Accounts.Application.Ages;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Application.Sessions;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Sessions;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Accounts;

public sealed record ChangeNumber(PhoneProof? Phone, Guid RequestId, string? Code) : ICommand<Unit>, IKeepsChangesOnFailure
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ChangeNumberHandler(
    CodeCheck codes,
    IAccountStore accounts,
    GuardianNumbers guardians,
    ISessionStore sessions,
    SessionKeeper keeper,
    ICurrentUser user,
    TimeProvider clock) : IRequestHandler<ChangeNumber, Unit>
{
    public async Task<Result<Unit>> HandleAsync(ChangeNumber request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var code = await codes.CheckAsync(request.Phone, request.RequestId, request.Code, cancellationToken);

        if (!code.Succeeded)
        {
            return Result.Failure<Unit>(code.Errors);
        }

        if (await accounts.FindByNumberAsync(code.Value.ContactIndex, cancellationToken) is not null)
        {
            return new Error(AccountErrorCodes.NumberInUse, ErrorKind.Conflict, "number");
        }

        var accountId = new AccountId(user.AccountId!.Value);
        var account = await accounts.FindAsync(accountId, cancellationToken);
        await guardians.MoveAsync(account!, code.Value.Contact, cancellationToken);
        account!.MoveTo(code.Value.Contact);
        code.Value.Use(clock.GetUtcNow());
        var open = await sessions.ListOpenAsync(accountId, cancellationToken);
        keeper.End(open.Where(session => session.Id.Value != user.SessionId), SessionEnd.AccountMoved);
        return Unit.Value;
    }
}
