using Platform.Gateway.Limits;
using Platform.ServiceDefaults.SignIn;
using Yarp.ReverseProxy.Configuration;
using Yarp.ReverseProxy.Forwarder;
using Yarp.ReverseProxy.Transforms;

namespace Platform.Gateway.Routing;

internal static class ProxyRoutes
{
    public const string Prefix = "/api";

    public static void AddProxyRoutes(this IServiceCollection services, GatewayOptions options, IConfiguration configuration)
    {
        var routes = options.Services.Select(service => new RouteConfig
        {
            RouteId = service,
            ClusterId = service,
            Match = new RouteMatch { Path = $"{Prefix}/{service}/{{**rest}}" },
        }.WithTransformPathRemovePrefix($"{Prefix}/{service}")).Append(new RouteConfig
        {
            RouteId = options.PagesService,
            ClusterId = options.PagesService,
            Match = new RouteMatch { Path = "/{**rest}" },
        });

        var clusters = options.Services.Select(service => new ClusterConfig
        {
            ClusterId = service,
            Destinations = CreateDestinations(service, configuration),
            HttpRequest = new ForwarderRequestConfig { ActivityTimeout = options.AnswerWithin },
        }).Append(new ClusterConfig
        {
            ClusterId = options.PagesService,
            Destinations = CreateDestinations(options.PagesService, configuration),
        });

        services.AddReverseProxy().LoadFromMemory([.. routes], [.. clusters])
            .AddTransforms(transforms => transforms.AddResponseTransform(PeopleStep.CountAnswerAsync));
    }

    private static Dictionary<string, DestinationConfig> CreateDestinations(string service, IConfiguration configuration) =>
        new() { [service] = new() { Address = configuration.FindService(service).ToString() } };
}
