namespace Platform.Accounts.Domain.Codes;

public static class CodeErrorCodes
{
    public const string UnknownRequest = "codes.unknown_request";
    public const string Wrong = "codes.wrong";
    public const string Expired = "codes.expired";
    public const string Used = "codes.used";
    public const string TooManyTries = "codes.too_many_tries";
    public const string TooManyRequests = "codes.too_many_requests";
    public const string TooSoon = "codes.too_soon";
    public const string ChannelOff = "codes.channel_off";
    public const string NoChannel = "codes.no_channel";
}
