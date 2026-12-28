using Yarp.ReverseProxy.Configuration;
using Yarp.ReverseProxy.Forwarder;
using Yarp.ReverseProxy.Transforms;

namespace Platform.Gateway.Routing;

internal static class ProxyRoutes
{
    public const string Prefix = "/api";

    public static void AddProxyRoutes(this IServiceCollection services, GatewayOptions options, ServiceAddresses addresses)
    {
        var routes = options.Services.Select(service => new RouteConfig
        {
            RouteId = service,
            ClusterId = service,
            Match = new RouteMatch { Path = $"{Prefix}/{service}/{{**rest}}" },
        }.WithTransformPathRemovePrefix($"{Prefix}/{service}"));

        var clusters = options.Services.Select(service => new ClusterConfig
        {
            ClusterId = service,
            Destinations = new Dictionary<string, DestinationConfig>
            {
                [service] = new() { Address = addresses.Find(service).ToString() },
            },
            HttpRequest = new ForwarderRequestConfig { ActivityTimeout = options.AnswerWithin },
        });

        services.AddReverseProxy().LoadFromMemory([.. routes], [.. clusters]);
    }
}
