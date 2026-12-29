namespace Platform.Accounts.Domain.Accounts;

public static class AccountErrorCodes
{
    public const string Unknown = "accounts.unknown";
    public const string WrongNumber = "accounts.wrong_number";
    public const string WrongEmail = "accounts.wrong_email";
    public const string CountryNotServed = "accounts.country_not_served";
    public const string NameNeeded = "accounts.name_needed";
    public const string WrongName = "accounts.wrong_name";
    public const string NumberInUse = "accounts.number_in_use";
    public const string NumberOnly = "accounts.number_only";
    public const string EmailOnly = "accounts.email_only";
    public const string ConfirmOwner = "accounts.confirm_owner";
}
