using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Codes;

public sealed record ConfirmedAccount(Guid AccountId, bool IsNew);

public sealed record ConfirmCode(PhoneProof? Phone, Guid RequestId, string? Code, string? Name)
    : ICommand<ConfirmedAccount>, IKeepsChangesOnFailure
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class ConfirmCodeHandler(
    CodeRequestFinder requests,
    IAccountStore accounts,
    IPersonalData personalData,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<ConfirmCode, ConfirmedAccount>
{
    public async Task<Result<ConfirmedAccount>> HandleAsync(ConfirmCode request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await requests.FindAsync(request.Phone, request.RequestId, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<ConfirmedAccount>(found.Errors);
        }

        var code = found.Value;
        var now = clock.GetUtcNow();
        var matches = CodeNumbers.AreEqual(personalData.Reveal(code.CodeContent), request.Code);
        var check = code.Check(matches, now);

        if (!check.Succeeded)
        {
            return Result.Failure<ConfirmedAccount>(check.Errors);
        }

        if (await accounts.FindByNumberAsync(code.NumberIndex, cancellationToken) is { } known)
        {
            code.Use(now);
            return new ConfirmedAccount(known.Id.Value, IsNew: false);
        }

        var name = PersonName.Create(request.Name);

        if (!name.Succeeded)
        {
            return Result.Failure<ConfirmedAccount>(name.Errors);
        }

        var account = Account.Open(new AccountId(identifiers.Next()), name.Value, code.Number, now);
        accounts.Add(account);
        code.Use(now);
        return new ConfirmedAccount(account.Id.Value, IsNew: true);
    }
}
