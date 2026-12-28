namespace Platform.Accounts.Domain.Settings;

public static class SettingErrorCodes
{
    public const string Unknown = "settings.unknown";
    public const string WrongKey = "settings.wrong_key";
    public const string WrongLimits = "settings.wrong_limits";
    public const string NotSwitch = "settings.not_a_switch";
    public const string NotNumber = "settings.not_a_number";
    public const string NotWholeNumber = "settings.not_a_whole_number";
    public const string NotChoice = "settings.not_a_choice";
    public const string Empty = "settings.empty";
    public const string TooSmall = "settings.too_small";
    public const string TooLarge = "settings.too_large";
    public const string TooLong = "settings.too_long";
    public const string Unchanged = "settings.unchanged";
    public const string NothingToUndo = "settings.nothing_to_undo";
    public const string OwnedByAnotherService = "settings.owned_by_another_service";
}
