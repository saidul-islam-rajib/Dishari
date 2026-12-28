using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Application.Sessions;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Codes;

public sealed record ConfirmCode(PhoneProof? Phone, Guid RequestId, string? Code, string? Name)
    : ICommand<OpenSession>, IKeepsChangesOnFailure
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class ConfirmCodeHandler(
    CodeRequestFinder requests,
    IAccountStore accounts,
    SessionKeeper sessions,
    IPersonalData personalData,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<ConfirmCode, OpenSession>
{
    public async Task<Result<OpenSession>> HandleAsync(ConfirmCode request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await requests.FindAsync(request.Phone, request.RequestId, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<OpenSession>(found.Errors);
        }

        var code = found.Value;
        var now = clock.GetUtcNow();
        var matches = CodeNumbers.AreEqual(personalData.Reveal(code.CodeContent), request.Code);
        var check = code.Check(matches, now);

        if (!check.Succeeded)
        {
            return Result.Failure<OpenSession>(check.Errors);
        }

        if (await accounts.FindByNumberAsync(code.NumberIndex, cancellationToken) is { } known)
        {
            code.Use(now);
            return await sessions.StartAsync(known.Id, code.PhoneId, cancellationToken);
        }

        var name = PersonName.Create(request.Name);

        if (!name.Succeeded)
        {
            return Result.Failure<OpenSession>(name.Errors);
        }

        var account = Account.Open(new AccountId(identifiers.Next()), name.Value, code.Number, now);
        accounts.Add(account);
        code.Use(now);
        return await sessions.StartAsync(account.Id, code.PhoneId, cancellationToken);
    }
}
