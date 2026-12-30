using Platform.ServiceDefaults.Http;
using Platform.Talk.Application.Calls;

namespace Platform.Talk.Api.Calls;

internal static class CallEndpoints
{
    private const string Path = "/calls";

    public static void MapCalls(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadOpenCalls, IReadOnlyList<CallView>>($"{Path}/open");
        endpoints.MapCommand<StartCall, CallView>(HttpMethod.Post, Path);
        endpoints.MapCommand<JoinCall, CallView>(HttpMethod.Post, $"{Path}/join");
        endpoints.MapCommand<KeepCall, CallView>(HttpMethod.Post, $"{Path}/keep");
        endpoints.MapCommand<EndCall, CallView>(HttpMethod.Post, $"{Path}/end");
    }
}
