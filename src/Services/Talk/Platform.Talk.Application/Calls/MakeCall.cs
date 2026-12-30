using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Talk.Application.Chats;
using Platform.Talk.Application.Notices;
using Platform.Talk.Domain.Calls;
using Platform.Talk.Domain.Chats;

namespace Platform.Talk.Application.Calls;

public sealed record CallView(
    Guid Id,
    Guid ChatId,
    Guid OtherId,
    bool IsMine,
    CallState State,
    DateTimeOffset StartedAt,
    DateTimeOffset? AnsweredAt,
    DateTimeOffset RingsUntil,
    int Seconds,
    int KeepEverySeconds,
    CallPass? Pass);

public sealed class CallDesk(
    ICallStore calls, IChatStore chats, ChatReader reader, ICallCompany company, IChangeSignals changes, NoticeDesk notices, ISettings settings, TimeProvider clock)
{
    private const int SignsBeforeQuiet = 3;

    public async Task<CallLimits> ReadLimitsAsync(CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);
        return new CallLimits(
            values.Seconds(TalkSettings.RingSeconds),
            values.Seconds(TalkSettings.QuietSeconds),
            TimeSpan.FromMinutes(values.WholeNumber(TalkSettings.LongestCallMinutes)));
    }

    public async Task<Result<Call>> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var call = await calls.FindAsync(new CallId(id), cancellationToken);

        if (call is null || !call.Has(reader.Me))
        {
            return new Error(CallErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        await chats.LockAsync(call.ChatId.Value, cancellationToken);
        call = (await calls.FindAsync(call.Id, cancellationToken))!;
        await SettleAsync(call, cancellationToken);
        return call;
    }

    public async Task<bool> SettleAsync(Call call, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(call);

        if (!call.Settle(clock.GetUtcNow(), await ReadLimitsAsync(cancellationToken)))
        {
            return false;
        }

        await CloseAsync(call, cancellationToken);

        if (call.State == CallState.Missed)
        {
            await notices.TellAsync(call.To, NoticeKeys.Missed, call.Id.Value, clock.GetUtcNow(), cancellationToken);
        }

        return true;
    }

    public async Task CloseAsync(Call call, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(call);
        await company.CloseAsync(call.Id.Value, cancellationToken);
        await TellAsync(call, cancellationToken);
    }

    public async Task RingAsync(Call call, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(call);
        await notices.TellAsync(call.To, NoticeKeys.Ringing, call.Id.Value, call.StartedAt, cancellationToken);
        await TellAsync(call, cancellationToken);
    }

    public async Task TellAsync(Call call, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(call);
        await changes.TellAsync(call.By, cancellationToken);
        await changes.TellAsync(call.To, cancellationToken);
    }

    public async Task<CallView> WriteAsync(Call call, bool withPass, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(call);
        var limits = await ReadLimitsAsync(cancellationToken);
        return new CallView(
            call.Id.Value,
            call.ChatId.Value,
            call.By == reader.Me ? call.To : call.By,
            call.By == reader.Me,
            call.State,
            call.StartedAt,
            call.AnsweredAt,
            call.StartedAt + limits.RingFor,
            call.Seconds(),
            (int)limits.QuietFor.TotalSeconds / SignsBeforeQuiet,
            withPass && call.IsOpen() ? await company.LetInAsync(call.Id.Value, reader.Me, cancellationToken) : null);
    }
}

public sealed record StartCall(Guid Id, Guid ChatId) : ICommand<CallView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class StartCallValidator : AbstractValidator<StartCall>
{
    public StartCallValidator() => RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
}

public sealed class StartCallHandler(ICallStore calls, IChatStore chats, ChatReader reader, CallDesk desk, SendingRules rules, TimeProvider clock)
    : IRequestHandler<StartCall, CallView>
{
    public async Task<Result<CallView>> HandleAsync(StartCall request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await reader.FindAsync(request.ChatId, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<CallView>(found.Errors);
        }

        foreach (var person in new[] { found.Value.CustomerId, found.Value.RiderId }.Order())
        {
            await chats.LockAsync(person, cancellationToken);
        }

        await chats.LockAsync(request.ChatId, cancellationToken);
        var chat = (await chats.FindAsync(found.Value.Id, cancellationToken))!;

        if (await calls.FindAsync(new CallId(request.Id), cancellationToken) is { } known)
        {
            return known.By == reader.Me && known.ChatId == chat.Id
                ? await desk.WriteAsync(known, withPass: true, cancellationToken)
                : new Error(CallErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        var error = await rules.WhyNoCallAsync(chat, cancellationToken)
            ?? await rules.WhyNotAsync(chat, cancellationToken)
            ?? await WhyBusyAsync(reader.Me, CallErrorCodes.AlreadyTalking, cancellationToken)
            ?? await WhyBusyAsync(chat.OtherOf(reader.Me), CallErrorCodes.Busy, cancellationToken);

        if (error is not null)
        {
            return error;
        }

        var now = clock.GetUtcNow();
        var number = chat.Take(reader.Me, now);
        var call = new Call(new CallId(request.Id), chat.Id, number, reader.Me, chat.OtherOf(reader.Me), now);
        calls.Add(call);
        chats.Add(new ChatMessage(new ChatMessageId(request.Id), chat.Id, number, chat.ActiveSubjectId, reader.Me, now, now).MarkCall());
        await desk.RingAsync(call, cancellationToken);
        return await desk.WriteAsync(call, withPass: true, cancellationToken);
    }

    private async Task<Error?> WhyBusyAsync(Guid accountId, string code, CancellationToken cancellationToken) =>
        await calls.FindOpenAsync(accountId, cancellationToken) is { } open && !await desk.SettleAsync(open, cancellationToken)
            ? new Error(code, ErrorKind.Conflict)
            : null;
}

public sealed record JoinCall(Guid Id) : ICommand<CallView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class JoinCallHandler(IChatStore chats, ChatReader reader, CallDesk desk, TimeProvider clock) : IRequestHandler<JoinCall, CallView>
{
    public async Task<Result<CallView>> HandleAsync(JoinCall request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await desk.FindAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<CallView>(found.Errors);
        }

        var call = found.Value;

        if (call.Answer(reader.Me, clock.GetUtcNow()))
        {
            var chat = (await chats.FindAsync(call.ChatId, cancellationToken))!;
            chat.Answer(reader.Me, call.Number);
            await desk.TellAsync(call, cancellationToken);
        }

        call.Keep(reader.Me, clock.GetUtcNow());
        return await desk.WriteAsync(call, withPass: true, cancellationToken);
    }
}

public sealed record KeepCall(Guid Id) : ICommand<CallView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class KeepCallHandler(ChatReader reader, CallDesk desk, TimeProvider clock) : IRequestHandler<KeepCall, CallView>
{
    public async Task<Result<CallView>> HandleAsync(KeepCall request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await desk.FindAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<CallView>(found.Errors);
        }

        found.Value.Keep(reader.Me, clock.GetUtcNow());
        return await desk.WriteAsync(found.Value, withPass: false, cancellationToken);
    }
}

public sealed record EndCall(Guid Id) : ICommand<CallView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class EndCallHandler(ChatReader reader, CallDesk desk, TimeProvider clock) : IRequestHandler<EndCall, CallView>
{
    public async Task<Result<CallView>> HandleAsync(EndCall request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await desk.FindAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<CallView>(found.Errors);
        }

        if (found.Value.IsOpen())
        {
            found.Value.End(reader.Me, clock.GetUtcNow());
            await desk.CloseAsync(found.Value, cancellationToken);
        }

        return await desk.WriteAsync(found.Value, withPass: false, cancellationToken);
    }
}

public sealed record ReadOpenCalls : IQuery<IReadOnlyList<CallView>>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadOpenCallsHandler(ICallStore calls, ChatReader reader, CallDesk desk, TimeProvider clock)
    : IRequestHandler<ReadOpenCalls, IReadOnlyList<CallView>>
{
    public async Task<Result<IReadOnlyList<CallView>>> HandleAsync(ReadOpenCalls request, CancellationToken cancellationToken)
    {
        var limits = await desk.ReadLimitsAsync(cancellationToken);
        return await calls.FindOpenAsync(reader.Me, cancellationToken) is { } call && !call.Settle(clock.GetUtcNow(), limits)
            ? new[] { await desk.WriteAsync(call, withPass: false, cancellationToken) }
            : Array.Empty<CallView>();
    }
}

public sealed class CallKeeper(ICallStore calls, IChatStore chats, CallDesk desk, IUnitOfWork work)
{
    public async Task SettleAsync(CancellationToken cancellationToken)
    {
        foreach (var open in await calls.ListOpenAsync(cancellationToken))
        {
            await work.ExecuteAsync(
                async token =>
                {
                    await chats.LockAsync(open.ChatId.Value, token);
                    return Result.Success(await calls.FindAsync(open.Id, token) is { } call && await desk.SettleAsync(call, token));
                },
                keepChangesOnFailure: false,
                cancellationToken);
        }
    }
}
