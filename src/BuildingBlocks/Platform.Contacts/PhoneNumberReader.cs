using PhoneNumbers;
using Platform.Domain;

namespace Platform.Contacts;

public interface IPhoneNumberReader
{
    Result<PhoneNumber> Read(string? text, IReadOnlyList<string> countries);
}

public sealed class PhoneNumberReader : IPhoneNumberReader
{
    private static readonly PhoneNumberUtil _numbers = PhoneNumberUtil.GetInstance();

    public Result<PhoneNumber> Read(string? text, IReadOnlyList<string> countries)
    {
        ArgumentNullException.ThrowIfNull(countries);

        try
        {
            var number = _numbers.Parse(text, countries.Count > 0 ? countries[0] : null);

            if (!_numbers.IsValidNumber(number)
                || _numbers.GetNumberType(number) is not (PhoneNumberType.MOBILE or PhoneNumberType.FIXED_LINE_OR_MOBILE))
            {
                return Refuse(PhoneNumberErrorCodes.Wrong);
            }

            return countries.Contains(_numbers.GetRegionCodeForNumber(number))
                ? PhoneNumber.Create(_numbers.Format(number, PhoneNumberFormat.E164))
                : Refuse(PhoneNumberErrorCodes.CountryNotServed);
        }
        catch (NumberParseException)
        {
            return Refuse(PhoneNumberErrorCodes.Wrong);
        }
    }

    private static Error Refuse(string code) => new(code, ErrorKind.Invalid, "number");
}
