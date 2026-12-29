using System.Net.Mail;
using Platform.Domain;

namespace Platform.Accounts.Domain.Accounts;

public sealed record EmailAddress : SingleValue<string>
{
    public const int MaximumLength = 254;

    private EmailAddress(string value)
        : base(value)
    {
    }

    public static Result<EmailAddress> Create(string? text) =>
        text?.Trim() is { Length: > 0 and <= MaximumLength } trimmed
        && trimmed.All(letter => char.IsAscii(letter) && !char.IsControl(letter) && letter != ' ')
        && MailAddress.TryCreate(trimmed, out var address)
        && address.Address == trimmed
        && Uri.CheckHostName(address.Host) == UriHostNameType.Dns
        && address.Host.Contains('.', StringComparison.Ordinal)
            ? new EmailAddress(trimmed.ToLowerInvariant())
            : new Error(AccountErrorCodes.WrongEmail, ErrorKind.Invalid, "email");

    protected override string Describe() => $"{Value[0]}…{Value[Value.LastIndexOf('@')..]}";
}
