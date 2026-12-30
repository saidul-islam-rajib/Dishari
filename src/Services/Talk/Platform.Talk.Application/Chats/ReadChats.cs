using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Talk.Application.Access;
using Platform.Talk.Application.Calls;
using Platform.Talk.Domain.Calls;
using Platform.Talk.Domain.Chats;

namespace Platform.Talk.Application.Chats;

public sealed record ChatMessageView(Guid Id, int Number, Guid? RideId, Guid By, string? Text, string? Quick, DateTimeOffset SentAt, bool IsRead, CallLine? Call = null);

public sealed record CallLine(CallState State, int Seconds);

public sealed record ChatRow(
    Guid Id,
    Guid OtherId,
    bool IsCustomer,
    bool HasOtherLeft,
    Guid? RideId,
    string? WhyClosed,
    bool IsStoppedByMe,
    int Unread,
    DateTimeOffset LastAt,
    ChatMessageView? Last);

public sealed record ChatList(IReadOnlyList<ChatRow> Chats, bool StopsAll);

public sealed record ChatView(ChatRow Chat, IReadOnlyList<ChatMessageView> Messages, bool HasOlder, int MostLetters, IReadOnlyList<string> QuickMessages, string? WhyNoCall);

public sealed class ChatReader(IChatStore chats, ICallStore calls, IPersonalData personalData, ISettings settings, ICurrentUser user)
{
    public Guid Me => user.AccountId!.Value;

    public async Task<Result<Chat>> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await chats.FindAsync(new ChatId(id), cancellationToken) is { } chat && chat.Has(Me)
            ? chat
            : new Error(ChatErrorCodes.Unknown, ErrorKind.NotFound, "id");

    public async Task<bool> StopsAllAsync(Guid accountId, CancellationToken cancellationToken) =>
        await chats.FindWishAsync(accountId, cancellationToken) is { StopsAll: true };

    public async Task<Error?> WhyClosedAsync(Chat chat, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chat);
        return chat.WhyClosed(Me, await StopsAllAsync(chat.OtherOf(Me), cancellationToken));
    }

    public async Task<ChatRow> WriteAsync(Chat chat, ChatMessage? last, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chat);
        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(TalkSettings.MostWaiting);
        var why = await WhyClosedAsync(chat, cancellationToken) ?? chat.WhyWait(Me, most);
        return new ChatRow(
            chat.Id.Value,
            chat.OtherOf(Me),
            chat.CustomerId == Me,
            chat.SideOf(chat.OtherOf(Me)).LeftAt is not null,
            chat.ActiveSubjectId,
            why?.Code,
            chat.SideOf(Me).StoppedAt is not null,
            chat.LastNumber - chat.SideOf(Me).ReadUpTo,
            chat.LastAt,
            last is null ? null : (await WriteAllAsync(chat, [last], cancellationToken))[0]);
    }

    public async Task<ChatView> ShowAsync(Chat chat, int? before, string? whyNoCall, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chat);
        var values = await settings.ReadAsync(cancellationToken);
        var most = values.WholeNumber(TalkSettings.PageSize);
        var found = await chats.ListMessagesAsync(chat.Id, before ?? int.MaxValue, most + 1, cancellationToken);
        var shown = await WriteAllAsync(chat, [.. found.Take(most).Reverse()], cancellationToken);
        return new ChatView(
            await WriteAsync(chat, null, cancellationToken),
            shown,
            found.Count > most,
            values.WholeNumber(TalkSettings.MostLetters),
            values.List(chat.CustomerId == Me ? TalkSettings.QuickOfCustomer : TalkSettings.QuickOfRider),
            whyNoCall);
    }

    public async Task<IReadOnlyList<ChatMessageView>> WriteAllAsync(Chat chat, IReadOnlyList<ChatMessage> messages, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chat);
        var known = await calls.ListAsync(chat.Id, [.. messages.Where(message => message.IsCall).Select(message => message.Number)], cancellationToken);
        return [.. messages.Select(message => Write(chat, message) with
        {
            Call = known.GetValueOrDefault(message.Number) is { } call ? new CallLine(call.State, call.Seconds()) : null,
        })];
    }

    public ChatMessageView Write(Chat chat, ChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(chat);
        ArgumentNullException.ThrowIfNull(message);
        return new ChatMessageView(
            message.Id.Value,
            message.Number,
            message.SubjectId,
            message.By,
            message.TextContent is { } text ? personalData.Reveal(text) : null,
            message.Quick,
            message.SentAt,
            chat.SideOf(chat.OtherOf(message.By)).ReadUpTo >= message.Number);
    }
}

public sealed record ListChats(DateTimeOffset? Before) : IQuery<ChatList>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ListChatsHandler(IChatStore chats, ChatReader reader, ISettings settings) : IRequestHandler<ListChats, ChatList>
{
    public async Task<Result<ChatList>> HandleAsync(ListChats request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(TalkSettings.PageSize);
        var found = await chats.ListAsync(reader.Me, request.Before?.ToUniversalTime(), most, cancellationToken);
        var last = await chats.ListLastAsync([.. found.Select(chat => chat.Id)], cancellationToken);
        var rows = new List<ChatRow>();

        foreach (var chat in found)
        {
            rows.Add(await reader.WriteAsync(chat, last.GetValueOrDefault(chat.Id), cancellationToken));
        }

        return new ChatList(rows, await reader.StopsAllAsync(reader.Me, cancellationToken));
    }
}

public sealed record ReadChat(Guid Id, int? Before) : IQuery<ChatView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadChatHandler(ChatReader reader, SendingRules rules) : IRequestHandler<ReadChat, ChatView>
{
    public async Task<Result<ChatView>> HandleAsync(ReadChat request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await reader.FindAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<ChatView>(found.Errors);
        }

        var whyNoCall = await rules.WhyNoCallAsync(found.Value, cancellationToken);
        return await reader.ShowAsync(found.Value, request.Before, whyNoCall?.Code, cancellationToken);
    }
}

public sealed record ReadRideChats(Guid Id) : IQuery<IReadOnlyList<ChatRow>>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadRideChatsHandler(IChatStore chats, ChatReader reader) : IRequestHandler<ReadRideChats, IReadOnlyList<ChatRow>>
{
    public async Task<Result<IReadOnlyList<ChatRow>>> HandleAsync(ReadRideChats request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var rows = new List<ChatRow>();

        foreach (var id in await chats.ListOfSubjectAsync(request.Id, cancellationToken))
        {
            if (await reader.FindAsync(id.Value, cancellationToken) is { Succeeded: true } found)
            {
                rows.Add(await reader.WriteAsync(found.Value, null, cancellationToken));
            }
        }

        return rows;
    }
}

public sealed record TeamChat(Guid Id, Guid CustomerId, Guid RiderId, IReadOnlyList<ChatMessageView> Messages);

public sealed record OpenRideChats(Guid RideId, int CaseNumber, string? Reason) : ICommand<IReadOnlyList<TeamChat>>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ReadChats);

    public AuditSubject Audit => new("chats.open", $"{RideId} #{CaseNumber}", Reason);
}

public sealed class OpenRideChatsValidator : AbstractValidator<OpenRideChats>
{
    public OpenRideChatsValidator() => RuleFor(request => request.CaseNumber).GreaterThan(0).WithErrorCode(RequestErrorCodes.Required);
}

public sealed class OpenRideChatsHandler(IChatStore chats, ChatReader reader) : IRequestHandler<OpenRideChats, IReadOnlyList<TeamChat>>
{
    public async Task<Result<IReadOnlyList<TeamChat>>> HandleAsync(OpenRideChats request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var shown = new List<TeamChat>();

        foreach (var id in await chats.ListOfSubjectAsync(request.RideId, cancellationToken))
        {
            var chat = (await chats.FindAsync(id, cancellationToken))!;
            var messages = await chats.ListMessagesAsync(id, int.MaxValue, int.MaxValue, cancellationToken);
            shown.Add(new TeamChat(id.Value, chat.CustomerId, chat.RiderId, await reader.WriteAllAsync(chat, [.. messages.Reverse()], cancellationToken)));
        }

        return shown.Count == 0 ? new Error(ChatErrorCodes.Unknown, ErrorKind.NotFound, "rideId") : shown;
    }
}
