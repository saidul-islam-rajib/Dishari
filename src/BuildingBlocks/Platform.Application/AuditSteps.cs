using Microsoft.Extensions.DependencyInjection;
using Platform.Domain;

namespace Platform.Application;

public sealed class AuditSuccessStep(IServiceProvider services, AuditRecords records) : IPipelineStep
{
    public async Task<Result<TResponse>> InvokeAsync<TRequest, TResponse>(
        TRequest request,
        Func<CancellationToken, Task<Result<TResponse>>> next,
        CancellationToken cancellationToken)
        where TRequest : IRequest<TResponse>
    {
        ArgumentNullException.ThrowIfNull(next);
        var result = await next(cancellationToken);

        if (result.Succeeded && records.Create(request) is { } record)
        {
            var target = result.Value is IAuditedResult audited ? audited.AuditTarget : record.Target;
            await services.GetRequiredService<IAuditTrail>().AddAsync(record with { Target = target }, cancellationToken);
        }

        return result;
    }
}

public sealed class AuditFailureStep(IServiceProvider services, AuditRecords records) : IPipelineStep
{
    public async Task<Result<TResponse>> InvokeAsync<TRequest, TResponse>(
        TRequest request,
        Func<CancellationToken, Task<Result<TResponse>>> next,
        CancellationToken cancellationToken)
        where TRequest : IRequest<TResponse>
    {
        ArgumentNullException.ThrowIfNull(next);

        try
        {
            var result = await next(cancellationToken);

            if (!result.Succeeded)
            {
                await RecordAsync(request, [.. result.Errors.Select(error => error.Code)]);
            }

            return result;
        }
        catch
        {
            await RecordAsync(request, [RequestErrorCodes.Unexpected]);
            throw;
        }
    }

    private async Task RecordAsync(object request, IReadOnlyList<string> failures)
    {
        if (records.Create(request, failures) is { } record)
        {
            await services.GetRequiredService<IAuditTrail>().AddSeparatelyAsync(record, CancellationToken.None);
        }
    }
}

public sealed class AuditRecords(ICurrentUser user, IIdentifierSource identifiers, TimeProvider clock)
{
    private const int MaximumTargetLength = 200;

    internal AuditRecord? Create(object request, params IReadOnlyList<string> failures)
    {
        if (request is not IAudited { Audit: var subject } || user.AccountId is not { } account)
        {
            return null;
        }

        return new AuditRecord(
            identifiers.Next(),
            clock.GetUtcNow(),
            account,
            subject.Action,
            Shorten(subject.Target, MaximumTargetLength) ?? string.Empty,
            Shorten(subject.Reason?.Trim(), AuditSubject.MaximumReasonLength),
            failures);
    }

    private static string? Shorten(string? text, int length) => text?.Length > length ? text[..length] : text;
}
