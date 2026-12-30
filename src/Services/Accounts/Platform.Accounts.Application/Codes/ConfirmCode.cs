using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Ages;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Application.QuickKeys;
using Platform.Accounts.Application.SecondLocks;
using Platform.Accounts.Application.Sessions;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Sessions;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Codes;

public sealed record ConfirmCode(
    PhoneProof? Phone,
    Guid RequestId,
    string? Code,
    string? Name,
    bool NotMyAccount,
    SecondCode Second)
    : ICommand<OpenSession>, IKeepsChangesOnFailure
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class ConfirmCodeHandler(
    CodeCheck codes,
    SecondLockCheck secondLocks,
    IAccountStore accounts,
    GuardianNumbers guardians,
    ISessionStore sessions,
    SessionKeeper keeper,
    IQuickKeyStore quickKeys,
    ISettings settings,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<ConfirmCode, OpenSession>
{
    public async Task<Result<OpenSession>> HandleAsync(ConfirmCode request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var checkedCode = await codes.CheckAnyContactAsync(request.Phone, request.RequestId, request.Code, cancellationToken);

        if (!checkedCode.Succeeded)
        {
            return Result.Failure<OpenSession>(checkedCode.Errors);
        }

        var code = checkedCode.Value;
        var known = await accounts.FindByContactAsync(code.Kind, code.ContactIndex, cancellationToken);
        var account = known is null || request.NotMyAccount
            ? await OpenAsync(known, code, request.Name, cancellationToken)
            : await RecogniseAsync(known, code, request.Name, cancellationToken);

        if (!account.Succeeded)
        {
            return Result.Failure<OpenSession>(account.Errors);
        }

        var opened = await secondLocks.CheckAsync(account.Value.Id, request.Phone, request.Second, cancellationToken);

        if (!opened.Succeeded)
        {
            return Result.Failure<OpenSession>(opened.Errors);
        }

        code.Use(clock.GetUtcNow());

        if ((await settings.ReadAsync(cancellationToken)).Switch(AccountSettings.OnePhone) || request.NotMyAccount)
        {
            var left = known?.Id ?? account.Value.Id;
            keeper.End(await sessions.ListOpenAsync(left, cancellationToken), SessionEnd.AccountMoved);
            await quickKeys.RemoveAsync(left, code.PhoneId, cancellationToken);
        }

        return await keeper.StartAsync(account.Value.Id, code.PhoneId, twoSteps: false, cancellationToken);
    }

    private async Task<Result<Account>> OpenAsync(
        Account? previous,
        CodeRequest code,
        string? givenName,
        CancellationToken cancellationToken)
    {
        if (FindClosed(code.Kind, (await settings.ReadAsync(cancellationToken)).Choice<SignUpContact>(AccountSettings.SignUpWith)) is { } closed)
        {
            return closed;
        }

        var name = PersonName.Create(givenName);

        if (!name.Succeeded)
        {
            return Result.Failure<Account>(name.Errors);
        }

        if (previous is not null)
        {
            if (code.Kind == ContactKind.Number)
            {
                await guardians.LoseAsync(previous, cancellationToken);
            }

            previous.Lose(code.Kind);
        }

        var account = Account.Open(new AccountId(identifiers.Next()), name.Value, code.Kind, code.Contact, clock.GetUtcNow());
        accounts.Add(account);
        return account;
    }

    private static Error? FindClosed(ContactKind kind, SignUpContact open) => (kind, open) switch
    {
        (ContactKind.Email, SignUpContact.Number) => new Error(AccountErrorCodes.NumberOnly, ErrorKind.Conflict, "email"),
        (ContactKind.Number, SignUpContact.Email) => new Error(AccountErrorCodes.EmailOnly, ErrorKind.Conflict, "number"),
        _ => null,
    };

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
