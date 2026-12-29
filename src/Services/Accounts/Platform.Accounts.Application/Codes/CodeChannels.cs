using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Codes;

internal static class CodeChannels
{
    private static readonly (CodeChannel Channel, string Setting, ContactKind Reaches)[] _all =
    [
        (CodeChannel.WhatsApp, AccountSettings.CodeByWhatsApp, ContactKind.Number),
        (CodeChannel.Sms, AccountSettings.CodeBySms, ContactKind.Number),
        (CodeChannel.Email, AccountSettings.CodeByEmail, ContactKind.Email),
        (CodeChannel.Call, AccountSettings.CodeByCall, ContactKind.Number),
    ];

    public static IReadOnlyList<string> Switches { get; } = [.. _all.Select(entry => entry.Setting)];

    public static bool IsOrder(IReadOnlyList<string> names) =>
        names.Count == _all.Length
        && _all.All(entry => names.Contains(entry.Channel.ToString(), StringComparer.OrdinalIgnoreCase));

    public static IReadOnlyList<CodeChannel> FindOpen(SettingValues values, ContactKind kind)
    {
        var order = values.List(AccountSettings.CodeOrder);
        return
        [
            .. _all.Where(entry => entry.Reaches == kind && values.Switch(entry.Setting))
                .Select(entry => entry.Channel)
                .OrderBy(channel => FindPlace(order, channel)),
        ];
    }

    public static Result<CodeChannel> Choose(IReadOnlyList<CodeChannel> open, CodeChannel? wanted) => wanted switch
    {
        _ when open.Count == 0 => new Error(CodeErrorCodes.NoChannel, ErrorKind.Unavailable, "channel"),
        null => open[0],
        { } channel when open.Contains(channel) => channel,
        _ => new Error(CodeErrorCodes.ChannelOff, ErrorKind.Invalid, "channel"),
    };

    private static int FindPlace(IReadOnlyList<string> order, CodeChannel channel) =>
        order.TakeWhile(name => !name.Equals(channel.ToString(), StringComparison.OrdinalIgnoreCase)).Count();
}
