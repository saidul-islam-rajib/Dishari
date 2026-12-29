using PhoneNumbers;
using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Domain.Accounts;
using Platform.Domain;
using PhoneNumber = Platform.Accounts.Domain.Accounts.PhoneNumber;

namespace Platform.Accounts.Infrastructure.Accounts;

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
                return Refuse(AccountErrorCodes.WrongNumber);
            }

            return countries.Contains(_numbers.GetRegionCodeForNumber(number))
                ? PhoneNumber.Create(_numbers.Format(number, PhoneNumberFormat.E164))
                : Refuse(AccountErrorCodes.CountryNotServed);
        }
        catch (NumberParseException)
        {
            return Refuse(AccountErrorCodes.WrongNumber);
        }
    }

    private static Error Refuse(string code) => new(code, ErrorKind.Invalid, "number");
}
