using Platform.Application;
using Platform.Domain;
using Platform.Support.Domain.Contacts;

namespace Platform.Support.Application.Contacts;

public sealed record AgreeContact(Guid Id, string? Code) : ICommand<ContactView>, IKeepsChangesOnFailure
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class AgreeContactHandler(
    IContactStore contacts, IPersonalData personalData, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<AgreeContact, ContactView>
{
    public async Task<Result<ContactView>> HandleAsync(AgreeContact request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await contacts.LockAsync(user.AccountId!.Value, cancellationToken);
        var found = await contacts.FindOwnAsync(request.Id, user, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<ContactView>(found.Errors);
        }

        var now = clock.GetUtcNow();
        var isRight = found.Value.HasOpenCode(now)
            && CodeNumbers.AreEqual(personalData.Reveal(found.Value.CodeContent), request.Code);
        var agreed = found.Value.Agree(isRight, now);
        return agreed.Succeeded
            ? ContactView.Of(found.Value, personalData, now)
            : Result.Failure<ContactView>(agreed.Errors);
    }
}

public sealed record RemoveContact(Guid Id) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class RemoveContactHandler(IContactStore contacts, ICurrentUser user) : IRequestHandler<RemoveContact, Unit>
{
    public async Task<Result<Unit>> HandleAsync(RemoveContact request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await contacts.FindOwnAsync(request.Id, user, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<Unit>(found.Errors);
        }

        contacts.Remove(found.Value);
        return Unit.Value;
    }
}

public sealed record StopContact(string? Key) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class StopContactHandler(
    IContactStore contacts, IPersonalData personalData, IIdentifierSource identifiers, TimeProvider clock)
    : IRequestHandler<StopContact, Unit>
{
    public async Task<Result<Unit>> HandleAsync(StopContact request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var contact = string.IsNullOrEmpty(request.Key)
            ? null
            : await contacts.FindByStopKeyAsync(personalData.Index(request.Key), cancellationToken);

        if (contact is null)
        {
            return new Error(ContactErrorCodes.Unknown, ErrorKind.NotFound, "key");
        }

        if (contact.State != ContactState.Stopped)
        {
            var now = clock.GetUtcNow();
            contact.Stop(now);
            contacts.Add(new ContactAsk(
                new ContactAskId(identifiers.Next()), contact.AccountId, contact.NumberIndex, now, isStop: true));
        }

        return Unit.Value;
    }
}

internal static class ContactSearch
{
    public static async Task<Result<EmergencyContact>> FindOwnAsync(
        this IContactStore contacts, Guid id, ICurrentUser user, CancellationToken cancellationToken) =>
        await contacts.FindAsync(new EmergencyContactId(id), cancellationToken) is { } contact
        && contact.AccountId == user.AccountId
            ? contact
            : new Error(ContactErrorCodes.Unknown, ErrorKind.NotFound, "id");
}
