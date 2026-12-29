using Platform.Domain;

namespace Platform.Application;

public sealed class TransactionStep(IUnitOfWork unitOfWork) : IPipelineStep
{
    public Task<Result<TResponse>> InvokeAsync<TRequest, TResponse>(
        TRequest request,
        Func<CancellationToken, Task<Result<TResponse>>> next,
        CancellationToken cancellationToken)
        where TRequest : IRequest<TResponse>
    {
        ArgumentNullException.ThrowIfNull(next);

        return request is ICommand<TResponse>
            ? unitOfWork.ExecuteAsync(next, request is IKeepsChangesOnFailure, cancellationToken)
            : next(cancellationToken);
    }
}
