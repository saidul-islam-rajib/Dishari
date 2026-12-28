using Platform.Accounts.Domain.Codes;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Codes;

internal static class CodeChannels
{
    private static readonly (CodeChannel Channel, string Setting)[] _all =
    [
        (CodeChannel.Sms, AccountSettings.CodeBySms),
        (CodeChannel.Call, AccountSettings.CodeByCall),
        (CodeChannel.Chat, AccountSettings.CodeByChat),
    ];

    public static IReadOnlyList<CodeChannel> FindOpen(SettingValues values) =>
        [.. _all.Where(entry => values.Switch(entry.Setting)).Select(entry => entry.Channel)];

    public static Result<CodeChannel> Choose(IReadOnlyList<CodeChannel> open, CodeChannel? wanted) => wanted switch
    {
        _ when open.Count == 0 => new Error(CodeErrorCodes.NoChannel, ErrorKind.Unavailable, "channel"),
        null => open[0],
        { } channel when open.Contains(channel) => channel,
        _ => new Error(CodeErrorCodes.ChannelOff, ErrorKind.Invalid, "channel"),
    };
}
