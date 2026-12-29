using Platform.Domain;

namespace Platform.Application;

public sealed class AccessStep(ICurrentUser user, IPermissionChecker permissions) : IPipelineStep
{
    public async Task<Result<TResponse>> InvokeAsync<TRequest, TResponse>(
        TRequest request,
        Func<CancellationToken, Task<Result<TResponse>>> next,
        CancellationToken cancellationToken)
        where TRequest : IRequest<TResponse>
    {
        var rule = TRequest.Access;

        if (!rule.RequiresAccount)
        {
            return await next(cancellationToken);
        }

        if (user.AccountId is not { } accountId)
        {
            return new Error(RequestErrorCodes.SignInRequired, ErrorKind.Unauthenticated);
        }

        if (rule.Permission is not null && !user.HasTwoSteps)
        {
            return new Error(RequestErrorCodes.TwoStepsRequired, ErrorKind.Forbidden);
        }

        if (rule.Permission is { } permission
            && !await permissions.IsAllowedAsync(accountId, permission, cancellationToken))
        {
            return new Error(RequestErrorCodes.NotAllowed, ErrorKind.Forbidden);
        }

        return await next(cancellationToken);
    }
}
