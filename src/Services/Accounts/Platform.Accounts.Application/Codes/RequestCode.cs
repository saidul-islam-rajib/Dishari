using FluentValidation;
using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Phones;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Codes;

public sealed record CodeRequestView(
    Guid RequestId,
    int Digits,
    CodeChannel Channel,
    IReadOnlyList<CodeChannel> Channels,
    DateTimeOffset ExpiresAt,
    DateTimeOffset ResendAt)
{
    internal static CodeRequestView From(CodeRequest request, SettingValues values, IReadOnlyList<CodeChannel> open) => new(
        request.Id.Value,
        values.WholeNumber(AccountSettings.CodeDigits),
        request.Channel,
        open,
        request.ExpiresAt,
        request.SentAt + values.Seconds(AccountSettings.CodeResendSeconds));
}

public sealed record RequestCode(PhoneProof? Phone, string? Number, CodeChannel? Channel, string? Language, CodePurpose Purpose = CodePurpose.OwnNumber)
    : ICommand<CodeRequestView>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class RequestCodeValidator : AbstractValidator<RequestCode>
{
    private const string LanguagePattern = @"\A[a-z]{2,3}\z";

    public RequestCodeValidator()
    {
        RuleFor(request => request.Language)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .Matches(LanguagePattern).WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Purpose).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
    }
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
        var open = CodeChannels.FindOpen(values, ContactKind.Number);
        var channel = CodeChannels.Choose(open, request.Channel);
        var number = numbers.Read(request.Number, values.List(AccountSettings.Countries));

        if (!number.Succeeded || !channel.Succeeded)
        {
            return Result.Failure<CodeRequestView>([.. number.Errors, .. channel.Errors]);
        }

        var now = clock.GetUtcNow();
        var protectedNumber = personalData.Protect(number.Value);
        var recent = await codes.CountSinceAsync(
            protectedNumber.Index, phone.Value.Id, now - _countedPeriod, cancellationToken);

        if (recent >= values.WholeNumber(AccountSettings.CodesPerHour))
        {
            return new Error(CodeErrorCodes.TooManyRequests, ErrorKind.Limited);
        }

        var code = CodeRequest.Start(
            new CodeRequestId(identifiers.Next()),
            phone.Value.Id,
            protectedNumber,
            personalData.Protect(CodeNumbers.Create(values.WholeNumber(AccountSettings.CodeDigits))),
            new CodeLimits(values.Seconds(AccountSettings.CodeSeconds), values.WholeNumber(AccountSettings.CodeTries)),
            request.Purpose,
            channel.Value,
            request.Language!,
            now);
        codes.Add(code);
        return CodeRequestView.From(code, values, open);
    }
}
