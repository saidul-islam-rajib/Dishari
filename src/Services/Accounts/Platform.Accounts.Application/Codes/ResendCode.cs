using Platform.Accounts.Application.Phones;
using Platform.Accounts.Domain.Codes;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Codes;

public sealed record ResendCode(PhoneProof? Phone, Guid RequestId, CodeChannel? Channel) : ICommand<CodeRequestView>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class ResendCodeHandler(
    CodeRequestFinder requests,
    CodeAllowance allowance,
    ISettings settings,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<ResendCode, CodeRequestView>
{
    public async Task<Result<CodeRequestView>> HandleAsync(ResendCode request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await requests.FindAsync(request.Phone, request.RequestId, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<CodeRequestView>(found.Errors);
        }

        var values = await settings.ReadAsync(cancellationToken);
        var open = CodeChannels.FindOpen(values, found.Value.Kind);
        var channel = CodeChannels.Choose(open, request.Channel);

        if (!channel.Succeeded)
        {
            return Result.Failure<CodeRequestView>(channel.Errors);
        }

        var limits = new ResendLimits(
            values.Seconds(AccountSettings.CodeResendSeconds),
            values.WholeNumber(AccountSettings.CodesPerHour),
            values.Seconds(AccountSettings.CodeSeconds));
        var sent = found.Value.SendAgain(channel.Value, limits, identifiers.Next(), clock.GetUtcNow());

        if (sent.Succeeded)
        {
            sent = await allowance.CheckAsync(found.Value.ContactIndex, found.Value.PhoneId, values, cancellationToken);
        }

        return sent.Succeeded
            ? CodeRequestView.From(found.Value, values, open)
            : Result.Failure<CodeRequestView>(sent.Errors);
    }
}

public sealed class CodeRequestFinder(PhoneGuard phones, ICodeStore codes)
{
    public async Task<Result<CodeRequest>> FindAsync(
        PhoneProof? proof,
        Guid requestId,
        CancellationToken cancellationToken)
    {
        var phone = await phones.FindAsync(proof, cancellationToken);

        if (!phone.Succeeded)
        {
            return Result.Failure<CodeRequest>(phone.Errors);
        }

        var request = await codes.FindAsync(new CodeRequestId(requestId), cancellationToken);

        return request is not null && request.PhoneId == phone.Value.Id
            ? request
            : new Error(CodeErrorCodes.UnknownRequest, ErrorKind.NotFound, "requestId");
    }
}
