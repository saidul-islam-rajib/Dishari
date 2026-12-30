using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Messages;
using Platform.Accounts.Domain.Sessions;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Messages;

public sealed record SentMessageView(Guid Id, MessageKind Kind, CodeChannel Channel, DateTimeOffset SentAt);

public sealed record ListOwnMessages : IQuery<IReadOnlyList<SentMessageView>>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ListOwnMessagesHandler(
    IAccountStore accounts, ISentMessages messages, ISettings settings, ICurrentUser user)
    : IRequestHandler<ListOwnMessages, IReadOnlyList<SentMessageView>>
{
    public async Task<Result<IReadOnlyList<SentMessageView>>> HandleAsync(
        ListOwnMessages request, CancellationToken cancellationToken)
    {
        if (await accounts.FindAsync(new AccountId(user.AccountId!.Value), cancellationToken) is not { } account)
        {
            return new Error(SessionErrorCodes.Ended, ErrorKind.Unauthenticated);
        }

        byte[][] contacts = [.. new[] { account.NumberIndex, account.EmailIndex }.OfType<byte[]>()];
        var count = (await settings.ReadAsync(cancellationToken)).WholeNumber(AccountSettings.MessagesShown);
        var found = await messages.ListLatestAsync(contacts, count, cancellationToken);
        return Result.Success<IReadOnlyList<SentMessageView>>(
            [.. found.Select(message => new SentMessageView(message.Id.Value, message.Kind, message.Channel, message.SentAt))]);
    }
}
