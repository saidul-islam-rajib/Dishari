using Microsoft.AspNetCore.Routing;
using Platform.Application;

namespace Platform.ServiceDefaults.Http;

public static class OwnPartEndpoints
{
    public const string Path = "/own-data";

    public static void MapOwnParts(this IEndpointRouteBuilder endpoints) => endpoints.MapQuery<ReadOwnParts, OwnParts>(Path);
}
