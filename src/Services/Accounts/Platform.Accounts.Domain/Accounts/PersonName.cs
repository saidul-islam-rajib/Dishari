using Platform.Domain;

namespace Platform.Accounts.Domain.Accounts;

public sealed record PersonName : SingleValue<string>
{
    public const int MaximumLength = 100;

    private PersonName(string value)
        : base(value)
    {
    }

    public static Result<PersonName> Create(string? value)
    {
        var name = string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        return name.Length is > 0 and <= MaximumLength && name.Any(char.IsLetter) && !name.Any(char.IsControl)
            ? new PersonName(name)
            : new Error(
                name.Length == 0 ? AccountErrorCodes.NameNeeded : AccountErrorCodes.WrongName,
                ErrorKind.Invalid,
                "name",
                new Dictionary<string, object> { ["maximum"] = MaximumLength });
    }

    protected override string Describe() => nameof(PersonName);
}
