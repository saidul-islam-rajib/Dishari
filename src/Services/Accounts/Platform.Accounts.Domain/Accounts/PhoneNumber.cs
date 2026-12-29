using System.Text.RegularExpressions;
using Platform.Domain;

namespace Platform.Accounts.Domain.Accounts;

public sealed partial record PhoneNumber : SingleValue<string>
{
    private const int ShownDigits = 2;

    private PhoneNumber(string value)
        : base(value)
    {
    }

    public static Result<PhoneNumber> Create(string? international) =>
        international is not null && InternationalPattern().IsMatch(international)
            ? new PhoneNumber(international)
            : new Error(AccountErrorCodes.WrongNumber, ErrorKind.Invalid, "number");

    protected override string Describe() => $"…{Value[^ShownDigits..]}";

    [GeneratedRegex(@"\A\+[1-9][0-9]{6,14}\z")]
    private static partial Regex InternationalPattern();
}

public sealed record ProtectedContact(byte[] Content, byte[] Index);
