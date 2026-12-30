using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Platform.Application;

namespace Platform.ServiceDefaults.Http;

public static class ChangeEndpoints
{
    private const string Path = "/changes";

    public static void MapChanges(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(Path, async (HttpContext context, IDispatcher dispatcher) =>
        {
            var opened = await dispatcher.SendAsync<FollowChanges, ChangeStream>(new FollowChanges(), context.RequestAborted);
            return opened.Succeeded ? TypedResults.ServerSentEvents(opened.Value.Changes) : opened.ToResponse();
        });
}
