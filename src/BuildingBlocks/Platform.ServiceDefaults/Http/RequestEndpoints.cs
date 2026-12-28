using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Platform.Application;

namespace Platform.ServiceDefaults.Http;

public static class RequestEndpoints
{
    public static RouteHandlerBuilder MapQuery<TRequest, TResponse>(this IEndpointRouteBuilder endpoints, string pattern)
        where TRequest : class, IQuery<TResponse> =>
        endpoints.MapGet(pattern, SendParametersAsync<TRequest, TResponse>);

    public static RouteHandlerBuilder MapCommand<TRequest, TResponse>(
        this IEndpointRouteBuilder endpoints,
        HttpMethod method,
        string pattern)
        where TRequest : class, ICommand<TResponse>
    {
        ArgumentNullException.ThrowIfNull(method);
        return endpoints.MapMethods(pattern, [method.Method], SendBodyAsync<TRequest, TResponse>);
    }

    private static async Task<IResult> SendParametersAsync<TRequest, TResponse>(
        [AsParameters] TRequest request,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
        where TRequest : class, IRequest<TResponse> =>
        (await dispatcher.SendAsync<TRequest, TResponse>(request, cancellationToken)).ToResponse();

    private static async Task<IResult> SendBodyAsync<TRequest, TResponse>(
        [FromBody] TRequest request,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
        where TRequest : class, IRequest<TResponse> =>
        (await dispatcher.SendAsync<TRequest, TResponse>(request, cancellationToken)).ToResponse();
}
