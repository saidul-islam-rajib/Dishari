using Microsoft.Extensions.DependencyInjection;
using Platform.Domain;

namespace Platform.Application;

public sealed class Dispatcher(IServiceProvider services) : IDispatcher
{
    public Task<Result<TResponse>> SendAsync<TRequest, TResponse>(TRequest request, CancellationToken cancellationToken)
        where TRequest : IRequest<TResponse>
    {
        ArgumentNullException.ThrowIfNull(request);
        var handler = services.GetRequiredService<IRequestHandler<TRequest, TResponse>>();

        return services.GetServices<IPipelineStep>()
            .Reverse()
            .Aggregate<IPipelineStep, Func<CancellationToken, Task<Result<TResponse>>>>(
                token => handler.HandleAsync(request, token),
                (next, step) => token =>
                {
                    token.ThrowIfCancellationRequested();
                    return step.InvokeAsync(request, next, token);
                })(cancellationToken);
    }
}
