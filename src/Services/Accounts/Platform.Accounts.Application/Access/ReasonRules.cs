using FluentValidation;
using Platform.Accounts.Domain.Settings;
using Platform.Application;

namespace Platform.Accounts.Application.Access;

internal static class ReasonRules
{
    public static void IsReason<TRequest>(this IRuleBuilder<TRequest, string?> rule) => rule
        .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
        .MaximumLength(ChangeStamp.MaximumReasonLength).WithErrorCode(RequestErrorCodes.TooLong);
}
