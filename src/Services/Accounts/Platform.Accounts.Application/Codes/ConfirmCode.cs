using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Ages;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Application.Sessions;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Sessions;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Codes;

public sealed record ConfirmCode(PhoneProof? Phone, Guid RequestId, string? Code, string? Name, bool NotMyAccount)
    : ICommand<OpenSession>, IKeepsChangesOnFailure
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class ConfirmCodeHandler(
    CodeCheck codes,
    IAccountStore accounts,
    GuardianNumbers guardians,
    ISessionStore sessions,
    SessionKeeper keeper,
    ISettings settings,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<ConfirmCode, OpenSession>
{
    public async Task<Result<OpenSession>> HandleAsync(ConfirmCode request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var checkedCode = await codes.CheckAsync(request.Phone, request.RequestId, request.Code, cancellationToken);

        if (!checkedCode.Succeeded)
        {
            return Result.Failure<OpenSession>(checkedCode.Errors);
        }

        var code = checkedCode.Value;
        var known = await accounts.FindByNumberAsync(code.ContactIndex, cancellationToken);
        var account = known is null || request.NotMyAccount
            ? await OpenAsync(known, code, request.Name, cancellationToken)
            : await RecogniseAsync(known, code, request.Name, cancellationToken);

        if (!account.Succeeded)
        {
            return Result.Failure<OpenSession>(account.Errors);
        }

        code.Use(clock.GetUtcNow());

        if ((await settings.ReadAsync(cancellationToken)).Switch(AccountSettings.OnePhone) || request.NotMyAccount)
        {
            var left = known?.Id ?? account.Value.Id;
            keeper.End(await sessions.ListOpenAsync(left, cancellationToken), SessionEnd.AccountMoved);
        }

        return await keeper.StartAsync(account.Value.Id, code.PhoneId, twoSteps: false, cancellationToken);
    }

    private async Task<Result<Account>> OpenAsync(
        Account? previous,
        CodeRequest code,
        string? givenName,
        CancellationToken cancellationToken)
    {
        var name = PersonName.Create(givenName);

        if (!name.Succeeded)
        {
            return Result.Failure<Account>(name.Errors);
        }

        if (previous is not null)
        {
            await guardians.ReleaseAsync(previous, cancellationToken);
            previous.LoseNumber();
        }

        var account = Account.Open(new AccountId(identifiers.Next()), name.Value, code.Contact, clock.GetUtcNow());
        accounts.Add(account);
        return account;
    }

    private async Task<Result<Account>> RecogniseAsync(
        Account account,
        CodeRequest code,
        string? givenName,
        CancellationToken cancellationToken)
    {
        if (await sessions.WasUsedAsync(account.Id, code.PhoneId, cancellationToken) || account.IsNamed(givenName))
        {
            return account;
        }

        if (!string.IsNullOrWhiteSpace(givenName))
        {
            code.CountWrongName();
        }

        return new Error(AccountErrorCodes.ConfirmOwner, ErrorKind.Conflict, "name");
    }
}
