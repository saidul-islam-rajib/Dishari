using Platform.Domain;

namespace Platform.Application;

public interface IUnitOfWork
{
    Task<Result<TResponse>> ExecuteAsync<TResponse>(
        Func<CancellationToken, Task<Result<TResponse>>> work,
        bool keepChangesOnFailure,
        CancellationToken cancellationToken);
}
