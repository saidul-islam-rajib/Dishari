using FluentValidation;
using Platform.Application;

namespace Platform.Payments.Application;

internal static class TextRules
{
    public static void NeedsText<TRequest>(this IRuleBuilderInitial<TRequest, string?> rule, int longest) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(text => !string.IsNullOrWhiteSpace(text)).WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(longest).WithErrorCode(RequestErrorCodes.TooLong);
}
