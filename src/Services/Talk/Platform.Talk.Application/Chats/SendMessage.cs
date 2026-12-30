using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Talk.Domain.Chats;

namespace Platform.Talk.Application.Chats;

public sealed record SendMessage(Guid Id, Guid ChatId, string? Text, string? Quick, DateTimeOffset SentAt) : ICommand<ChatMessageView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class SendMessageValidator : AbstractValidator<SendMessage>
{
    public SendMessageValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Text).NotEmpty().When(request => request.Quick is null).WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Text).Null().When(request => request.Quick is not null).WithErrorCode(RequestErrorCodes.WrongFormat);
    }
}

public sealed class SendMessageHandler(
    IChatStore chats, ChatReader reader, IPersonalData personalData, IChangeSignals changes, ISettings settings, TimeProvider clock)
    : IRequestHandler<SendMessage, ChatMessageView>
{
    private static readonly TimeSpan _counted = TimeSpan.FromMinutes(1);

    public async Task<Result<ChatMessageView>> HandleAsync(SendMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await chats.LockAsync(request.ChatId, cancellationToken);
        var found = await reader.FindAsync(request.ChatId, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<ChatMessageView>(found.Errors);
        }

        var chat = found.Value;
        var id = new ChatMessageId(request.Id);

        if (await chats.FindMessageAsync(id, cancellationToken) is { } known)
        {
            return known.By == reader.Me && known.ChatId == chat.Id
                ? reader.Write(chat, known)
                : new Error(ChatErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();

        if (await WhyNotAsync(request, chat, values, now, cancellationToken) is { } error)
        {
            return error;
        }

        var sentAt = new DateTimeOffset(request.SentAt.UtcTicks - (request.SentAt.UtcTicks % TimeSpan.TicksPerMicrosecond), TimeSpan.Zero);
        var received = new DateTimeOffset(now.UtcTicks - (now.UtcTicks % TimeSpan.TicksPerMicrosecond), TimeSpan.Zero);
        var message = new ChatMessage(id, chat.Id, chat.Take(reader.Me, now), chat.ActiveSubjectId, reader.Me, sentAt < received ? sentAt : received, received)
            .Write(request.Text is null ? null : personalData.Protect(request.Text.Trim()), request.Quick);
        chats.Add(message);
        await changes.TellAsync(chat.OtherOf(reader.Me), cancellationToken);
        return reader.Write(chat, message);
    }

    private async Task<Error?> WhyNotAsync(
        SendMessage request, Chat chat, SettingValues values, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var longest = values.WholeNumber(TalkSettings.MostLetters);

        if (request.Text?.Trim().Length > longest)
        {
            return new Error(RequestErrorCodes.TooLong, ErrorKind.Invalid, "text", new Dictionary<string, object> { ["most"] = longest });
        }

        if (request.Quick is { } quick
            && !values.List(chat.CustomerId == reader.Me ? TalkSettings.QuickOfCustomer : TalkSettings.QuickOfRider).Contains(quick))
        {
            return new Error(ChatErrorCodes.UnknownQuick, ErrorKind.Invalid, "quick");
        }

        if (await reader.WhyClosedAsync(chat, cancellationToken) is { } closed)
        {
            return closed;
        }

        if (chat.WhyWait(reader.Me, values.WholeNumber(TalkSettings.MostWaiting)) is { } wait)
        {
            return wait;
        }

        return await chats.CountAsync(reader.Me, now - _counted, cancellationToken) >= values.WholeNumber(TalkSettings.MessagesAMinute)
            ? new Error(ChatErrorCodes.TooMany, ErrorKind.Limited)
            : null;
    }
}

public sealed record MarkRead(Guid ChatId, int Number) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class MarkReadHandler(IChatStore chats, ChatReader reader, IChangeSignals changes) : IRequestHandler<MarkRead, Unit>
{
    public async Task<Result<Unit>> HandleAsync(MarkRead request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await chats.LockAsync(request.ChatId, cancellationToken);
        var found = await reader.FindAsync(request.ChatId, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<Unit>(found.Errors);
        }

        if (request.Number > found.Value.SideOf(reader.Me).ReadUpTo)
        {
            found.Value.Read(reader.Me, request.Number);
            await changes.TellAsync(found.Value.OtherOf(reader.Me), cancellationToken);
        }

        return Unit.Value;
    }
}

public sealed record StopMessages(Guid? ChatId, bool IsStopped) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class StopMessagesHandler(IChatStore chats, ChatReader reader, TimeProvider clock) : IRequestHandler<StopMessages, Unit>
{
    public async Task<Result<Unit>> HandleAsync(StopMessages request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.ChatId is not { } id)
        {
            await chats.LockAsync(reader.Me, cancellationToken);

            if (await chats.FindWishAsync(reader.Me, cancellationToken) is not { } wish)
            {
                wish = new ChatWish(new ChatWishId(reader.Me));
                chats.Add(wish);
            }

            wish.Choose(request.IsStopped);
            return Unit.Value;
        }

        await chats.LockAsync(id, cancellationToken);
        var found = await reader.FindAsync(id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<Unit>(found.Errors);
        }

        found.Value.Stop(reader.Me, request.IsStopped, clock.GetUtcNow());
        return Unit.Value;
    }
}
