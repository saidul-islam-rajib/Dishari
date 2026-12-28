using FluentValidation;
using FluentValidation.Results;
using Microsoft.Extensions.DependencyInjection;
using Platform.Domain;

namespace Platform.Application;

public sealed class ValidationStep(IServiceProvider services) : IPipelineStep
{
    private static readonly HashSet<string> _publicDetails =
        ["MinLength", "MaxLength", "From", "To", "ComparisonValue"];

    public async Task<Result<TResponse>> InvokeAsync<TRequest, TResponse>(
        TRequest request,
        Func<CancellationToken, Task<Result<TResponse>>> next,
        CancellationToken cancellationToken)
        where TRequest : IRequest<TResponse>
    {
        var errors = new List<Error>();

        foreach (var validator in services.GetServices<IValidator<TRequest>>())
        {
            var validation = await validator.ValidateAsync(request, cancellationToken);
            errors.AddRange(validation.Errors.Select(ToError));
        }

        return errors.Count > 0 ? Result.Failure<TResponse>(errors) : await next(cancellationToken);
    }

    private static Error ToError(ValidationFailure failure) => new(
        failure.ErrorCode,
        ErrorKind.Invalid,
        FieldName.ToPublic(failure.PropertyName),
        (failure.FormattedMessagePlaceholderValues ?? [])
            .Where(detail => _publicDetails.Contains(detail.Key))
            .ToDictionary(detail => FieldName.ToPublic(detail.Key), detail => detail.Value));
}
