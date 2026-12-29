using Platform.Accounts.Application.Settings;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Codes;

public enum SignUpContact
{
    Number,
    Email,
    Either,
}

public sealed class SignUpRule : ISettingRule
{
    private const string Field = "value";

    public IReadOnlyList<string> Keys { get; } =
        [.. CodeChannels.Switches, AccountSettings.CodeOrder, AccountSettings.SignUpWith];

    public Result<Unit> Check(SettingValues values)
    {
        ArgumentNullException.ThrowIfNull(values);

        if (!CodeChannels.IsOrder(values.List(AccountSettings.CodeOrder)))
        {
            return Refuse(CodeErrorCodes.WrongOrder);
        }

        if (CodeChannels.FindOpen(values, ContactKind.Number).Count == 0)
        {
            return Refuse(CodeErrorCodes.LastChannel);
        }

        return values.Choice<SignUpContact>(AccountSettings.SignUpWith) == SignUpContact.Email
            && CodeChannels.FindOpen(values, ContactKind.Email).Count == 0
                ? Refuse(CodeErrorCodes.EmailNeeded)
                : Unit.Value;
    }

    private static Error Refuse(string code) => new(code, ErrorKind.Invalid, Field);
}
