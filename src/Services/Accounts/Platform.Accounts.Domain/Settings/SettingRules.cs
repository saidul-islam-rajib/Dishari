using System.Globalization;
using Platform.Domain;

namespace Platform.Accounts.Domain.Settings;

public sealed record SettingRules(
    SettingKind Kind,
    decimal? Minimum = null,
    decimal? Maximum = null,
    int? MaximumLength = null,
    IReadOnlyList<string>? Choices = null,
    bool MayBeEmpty = false)
{
    private const string ValueField = "value";
    private const NumberStyles NumberFormat = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

    private static readonly CultureInfo _culture = CultureInfo.InvariantCulture;

    public Result<string> Check(string? value) => (Kind, value) switch
    {
        (SettingKind.Text, null or "") when MayBeEmpty => string.Empty,
        (_, null or "") => Refuse(SettingErrorCodes.Empty),
        (SettingKind.Switch, _) => CheckSwitch(value),
        (SettingKind.WholeNumber or SettingKind.Number, _) => CheckNumber(value),
        (SettingKind.Choice, _) => Choices!.Contains(value) ? value : Refuse(SettingErrorCodes.NotChoice),
        _ => CheckText(value),
    };

    public bool Equals(SettingRules? other) =>
        other is not null
        && (Kind, Minimum, Maximum, MaximumLength, MayBeEmpty)
            == (other.Kind, other.Minimum, other.Maximum, other.MaximumLength, other.MayBeEmpty)
        && (Choices ?? []).SequenceEqual(other.Choices ?? []);

    public override int GetHashCode() => HashCode.Combine(Kind, Minimum, Maximum, MaximumLength, MayBeEmpty, Choices?.Count);

    internal bool AreComplete() => Kind switch
    {
        SettingKind.WholeNumber or SettingKind.Number => Minimum <= Maximum,
        SettingKind.Text => MaximumLength > 0,
        SettingKind.Choice => Choices is { Count: > 0 } && Choices.Distinct().Count() == Choices.Count,
        _ => true,
    };

    private static Result<string> CheckSwitch(string value) =>
        bool.TryParse(value, out var state) ? (state ? "true" : "false") : Refuse(SettingErrorCodes.NotSwitch);

    private static Error Refuse(string code, string? detail = null, object? limit = null) => new(
        code,
        ErrorKind.Invalid,
        ValueField,
        detail is null ? null : new Dictionary<string, object> { [detail] = limit! });

    private Result<string> CheckNumber(string value)
    {
        if (!decimal.TryParse(value, NumberFormat, _culture, out var number))
        {
            return Refuse(SettingErrorCodes.NotNumber);
        }

        if (Kind == SettingKind.WholeNumber && number != decimal.Truncate(number))
        {
            return Refuse(SettingErrorCodes.NotWholeNumber);
        }

        if (number < Minimum)
        {
            return Refuse(SettingErrorCodes.TooSmall, "minimum", Minimum);
        }

        return number > Maximum
            ? Refuse(SettingErrorCodes.TooLarge, "maximum", Maximum)
            : number.ToString("0.############################", _culture);
    }

    private Result<string> CheckText(string value) => value switch
    {
        _ when string.IsNullOrWhiteSpace(value) => Refuse(SettingErrorCodes.Empty),
        _ when value.Length > MaximumLength => Refuse(SettingErrorCodes.TooLong, "maximum", MaximumLength),
        _ => value,
    };
}
