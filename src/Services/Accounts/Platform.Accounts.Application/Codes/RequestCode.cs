using FluentValidation;
using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Phones;
using Platform.Application;
using Platform.Contacts;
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

public sealed record RequestCode(
    PhoneProof? Phone,
    string? Number,
    CodeChannel? Channel,
    string? Language,
    CodePurpose Purpose = CodePurpose.OwnNumber,
    string? Email = null)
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
        RuleFor(request => request.Email)
            .Null().When(request => request.Number is not null || request.Purpose != CodePurpose.OwnNumber)
            .WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Purpose).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
    }
}

public interface ICodeStore
{
    Task<CodeRequest?> FindAsync(CodeRequestId id, CancellationToken cancellationToken);

    Task<int> CountSinceAsync(
        byte[] contactIndex,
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
        var kind = request.Email is null ? ContactKind.Number : ContactKind.Email;
        var open = CodeChannels.FindOpen(values, kind);
        var channel = CodeChannels.Choose(open, request.Channel);
        var contact = ReadContact(request, values);

        if (!contact.Succeeded || !channel.Succeeded)
        {
            return Result.Failure<CodeRequestView>([.. contact.Errors, .. channel.Errors]);
        }

        var now = clock.GetUtcNow();
        var recent = await codes.CountSinceAsync(
            contact.Value.Index, phone.Value.Id, now - _countedPeriod, cancellationToken);

        if (recent >= values.WholeNumber(AccountSettings.CodesPerHour))
        {
            return new Error(CodeErrorCodes.TooManyRequests, ErrorKind.Limited);
        }

        var code = CodeRequest.Start(
            new CodeRequestId(identifiers.Next()),
            phone.Value.Id,
            kind,
            contact.Value,
            personalData.Protect(CodeNumbers.Create(values.WholeNumber(AccountSettings.CodeDigits))),
            new CodeLimits(values.Seconds(AccountSettings.CodeSeconds), values.WholeNumber(AccountSettings.CodeTries)),
            request.Purpose,
            channel.Value,
            request.Language!,
            now);
        codes.Add(code);
        return CodeRequestView.From(code, values, open);
    }

    private Result<ProtectedContact> ReadContact(RequestCode request, SettingValues values)
    {
        if (request.Email is null)
        {
            var number = numbers.Read(request.Number, values.List(AccountSettings.Countries));
            return number.Succeeded ? personalData.Protect(number.Value) : Result.Failure<ProtectedContact>(number.Errors);
        }

        var email = EmailAddress.Create(request.Email);
        return email.Succeeded ? personalData.Protect(email.Value) : Result.Failure<ProtectedContact>(email.Errors);
    }
}
