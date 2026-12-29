using FluentValidation;
using FluentValidation.Results;
using Microsoft.Extensions.DependencyInjection;
using Platform.Domain;

namespace Platform.Application;

public sealed class ValidationStep(IServiceProvider services) : IPipelineStep
{
    private const string ReasonField = "reason";

    private static readonly HashSet<string> _publicDetails =
        ["MinLength", "MaxLength", "From", "To", "ComparisonValue"];

    public async Task<Result<TResponse>> InvokeAsync<TRequest, TResponse>(
        TRequest request,
        Func<CancellationToken, Task<Result<TResponse>>> next,
        CancellationToken cancellationToken)
        where TRequest : IRequest<TResponse>
    {
        List<Error> errors = [.. CheckReason(request as IAudited)];

        foreach (var validator in services.GetServices<IValidator<TRequest>>())
        {
            var validation = await validator.ValidateAsync(request, cancellationToken);
            errors.AddRange(validation.Errors.Select(ToError));
        }

        return errors.Count > 0 ? Result.Failure<TResponse>(errors) : await next(cancellationToken);
    }

    private static IEnumerable<Error> CheckReason(IAudited? audited)
    {
        if (audited is not { Audit.NeedsReason: true })
        {
            yield break;
        }

        if (string.IsNullOrWhiteSpace(audited.Audit.Reason))
        {
            yield return new Error(RequestErrorCodes.Required, ErrorKind.Invalid, ReasonField);
        }
        else if (audited.Audit.Reason.Length > AuditSubject.MaximumReasonLength)
        {
            yield return new Error(
                RequestErrorCodes.TooLong,
                ErrorKind.Invalid,
                ReasonField,
                new Dictionary<string, object> { ["maxLength"] = AuditSubject.MaximumReasonLength });
        }
    }

    private static Error ToError(ValidationFailure failure) => new(
        failure.ErrorCode,
        ErrorKind.Invalid,
        FieldName.ToPublic(failure.PropertyName),
        (failure.FormattedMessagePlaceholderValues ?? [])
            .Where(detail => _publicDetails.Contains(detail.Key))
            .ToDictionary(detail => FieldName.ToPublic(detail.Key), detail => detail.Value));
}
