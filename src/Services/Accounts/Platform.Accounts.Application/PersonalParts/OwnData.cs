using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Application.Roles;
using Platform.Accounts.Contracts.Events;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Sessions;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.PersonalParts;

public interface IPersonalPart
{
    string Name { get; }

    Type Entity { get; }

    Task<object?> ReadAsync(AccountId accountId, CancellationToken cancellationToken);

    Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken);
}

public sealed record OwnData(DateTimeOffset MadeAt, IReadOnlyDictionary<string, object> Parts);

public sealed record ReadOwnData : IQuery<OwnData>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadOwnDataHandler(IEnumerable<IPersonalPart> parts, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<ReadOwnData, OwnData>
{
    public async Task<Result<OwnData>> HandleAsync(ReadOwnData request, CancellationToken cancellationToken)
    {
        var accountId = new AccountId(user.AccountId!.Value);
        var found = new Dictionary<string, object>();

        foreach (var part in parts)
        {
            if (await part.ReadAsync(accountId, cancellationToken) is not { } content)
            {
                return new Error(SessionErrorCodes.Ended, ErrorKind.Unauthenticated);
            }

            found[part.Name] = content;
        }

        return new OwnData(clock.GetUtcNow(), found);
    }
}

public sealed record DeleteOwnData(PhoneProof? Phone, Guid RequestId, string? Code) : ICommand<Unit>, IKeepsChangesOnFailure
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class DeleteOwnDataHandler(
    CodeCheck codes,
    IAccountStore accounts,
    IRoleStore roles,
    IEnumerable<IPersonalPart> parts,
    IEventPublisher publisher,
    ICurrentUser user,
    TimeProvider clock) : IRequestHandler<DeleteOwnData, Unit>
{
    public async Task<Result<Unit>> HandleAsync(DeleteOwnData request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var code = await codes.CheckAnyContactAsync(request.Phone, request.RequestId, request.Code, cancellationToken);

        if (!code.Succeeded)
        {
            return Result.Failure<Unit>(code.Errors);
        }

        var accountId = new AccountId(user.AccountId!.Value);

        if (await accounts.FindLockedAsync(accountId, cancellationToken) is not { } account
            || !account.IsReachedBy(code.Value.Kind, code.Value.ContactIndex))
        {
            return new Error(CodeErrorCodes.UnknownRequest, ErrorKind.NotFound, "requestId");
        }

        var heldRoles = await roles.ListOfAsync(accountId, cancellationToken);

        foreach (var held in heldRoles.OrderByDescending(role => role.IsOwner))
        {
            var role = await roles.FindAsync(held.Id, cancellationToken);
            var taken = role!.Take();

            if (!taken.Succeeded)
            {
                return taken;
            }
        }

        foreach (var part in parts)
        {
            await part.DeleteAsync(accountId, cancellationToken);
        }

        accounts.Remove(account);
        await publisher.PublishAsync(
            new AccountDeleted(accountId.Value, clock.GetUtcNow()), accountId.Value.ToString());
        return Unit.Value;
    }
}
