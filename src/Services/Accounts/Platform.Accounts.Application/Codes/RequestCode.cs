using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Phones;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Codes;

public sealed record CodeRequestView(Guid RequestId, int Digits, DateTimeOffset ExpiresAt);

public sealed record RequestCode(PhoneProof? Phone, string? Number) : ICommand<CodeRequestView>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public interface ICodeStore
{
    Task<CodeRequest?> FindAsync(CodeRequestId id, CancellationToken cancellationToken);

    Task<int> CountSinceAsync(
        byte[] numberIndex,
        PhoneId phoneId,
        DateTimeOffset since,
        CancellationToken cancellationToken);

    void Add(CodeRequest request);
}

public sealed class RequestCodeHandler(
    PhoneGuard phones,
    IPhoneNumberReader numbers,
    ICodeStore codes,
    ISettings settings,
    IPersonalData personalData,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<RequestCode, CodeRequestView>
{
    private static readonly TimeSpan _countedPeriod = TimeSpan.FromHours(1);

    public async Task<Result<CodeRequestView>> HandleAsync(RequestCode request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var phone = await phones.FindAsync(request.Phone, cancellationToken);

        if (!phone.Succeeded)
        {
            return Result.Failure<CodeRequestView>(phone.Errors);
        }

        var values = await settings.ReadAsync(cancellationToken);
        var number = numbers.Read(request.Number, values.List(AccountSettings.Countries));

        if (!number.Succeeded)
        {
            return Result.Failure<CodeRequestView>(number.Errors);
        }

        var now = clock.GetUtcNow();
        var protectedNumber = personalData.Protect(number.Value);
        var recent = await codes.CountSinceAsync(
            protectedNumber.Index, phone.Value.Id, now - _countedPeriod, cancellationToken);

        if (recent >= values.WholeNumber(AccountSettings.CodesPerHour))
        {
            return new Error(CodeErrorCodes.TooManyRequests, ErrorKind.Limited);
        }

        var digits = values.WholeNumber(AccountSettings.CodeDigits);
        var code = CodeRequest.Start(
            new CodeRequestId(identifiers.Next()),
            phone.Value.Id,
            protectedNumber,
            personalData.Protect(CodeNumbers.Create(digits)),
            new CodeLimits(values.Seconds(AccountSettings.CodeSeconds), values.WholeNumber(AccountSettings.CodeTries)),
            now);
        codes.Add(code);
        return new CodeRequestView(code.Id.Value, digits, code.ExpiresAt);
    }
}
