namespace Platform.Accounts.Domain.Settings;

public enum SettingKind
{
    Switch,
    WholeNumber,
    Number,
    Text,
    Choice,
}

public enum SettingAudience
{
    Private,
    Services,
    Everyone,
}
