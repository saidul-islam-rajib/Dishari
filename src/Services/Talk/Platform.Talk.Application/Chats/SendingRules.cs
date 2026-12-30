using Platform.Application;
using Platform.Domain;
using Platform.Talk.Application.Calls;
using Platform.Talk.Domain.Calls;
using Platform.Talk.Domain.Chats;

namespace Platform.Talk.Application.Chats;

public sealed class SendingRules(IChatStore chats, ChatReader reader, ICallCompany company, ISettings settings, TimeProvider clock)
{
    private static readonly TimeSpan _counted = TimeSpan.FromMinutes(1);

    public async Task<Error?> WhyNotAsync(Chat chat, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chat);
        var values = await settings.ReadAsync(cancellationToken);
        var error = await reader.WhyClosedAsync(chat, cancellationToken) ?? chat.WhyWait(reader.Me, values.WholeNumber(TalkSettings.MostWaiting));

        if (error is not null)
        {
            return error;
        }

        return await chats.CountAsync(reader.Me, clock.GetUtcNow() - _counted, cancellationToken) >= values.WholeNumber(TalkSettings.MessagesAMinute)
            ? new Error(ChatErrorCodes.TooMany, ErrorKind.Limited)
            : null;
    }

    public async Task<Error?> WhyNoCallAsync(Chat chat, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chat);
        var values = await settings.ReadAsync(cancellationToken);

        if (!company.IsReady || !values.Switch(TalkSettings.CallsAreOn))
        {
            return new Error(CallErrorCodes.Off, ErrorKind.Unavailable);
        }

        return chat.IsLate(clock.GetUtcNow() - TimeSpan.FromHours(values.WholeNumber(TalkSettings.CallHoursAfterRide)))
            ? new Error(CallErrorCodes.TooLate, ErrorKind.Conflict)
            : null;
    }
}
