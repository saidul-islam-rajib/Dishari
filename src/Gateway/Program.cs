using Microsoft.AspNetCore.HttpOverrides;
using Platform.Application;
using Platform.Domain;
using Platform.Gateway;
using Platform.Gateway.Limits;
using Platform.Gateway.Routing;
using Platform.ServiceDefaults;
using Platform.ServiceDefaults.Configuration;
using Platform.ServiceDefaults.SignIn;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults(typeof(Program).Assembly);

var options = builder.Services.AddValidated<GatewayOptions>(builder.Configuration, GatewayOptions.Section);
var redis = ConfigurationOptions.Parse(builder.Configuration.ReadConnection("redis"));
redis.AbortOnConnectFail = false;
redis.BacklogPolicy = BacklogPolicy.FailFast;
redis.AsyncTimeout = (int)options.CountWithin!.Value.TotalMilliseconds;

builder.WebHost.ConfigureKestrel(server =>
{
    server.AddServerHeader = false;
    server.Limits.MaxRequestBodySize = options.LargestBody;
});
builder.Services.AddHsts(secure => secure.MaxAge = options.OnlySecureFor!.Value);
builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redis));
builder.Services.AddSingleton<MemoryCounter>();
builder.Services.AddSingleton<IRequestCounter, SharedCounter>();
builder.Services.AddSingleton<RequestLimit>();
builder.Services.AddSingleton<PeopleLimit>();
builder.Services.AddHttpClient(nameof(GatewaySettings));
builder.Services.AddSingleton(services => ActivatorUtilities.CreateInstance<GatewaySettings>(
    services, services.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(GatewaySettings))));
builder.Services.AddSingleton<ISettings>(services => services.GetRequiredService<GatewaySettings>());
builder.Services.AddHostedService(services => services.GetRequiredService<GatewaySettings>());
builder.AddTokenReading();
builder.Services.AddProxyRoutes(options, builder.Configuration);
builder.Services.Configure<ForwardedHeadersOptions>(forwarded =>
{
    forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    forwarded.KnownProxies.Clear();
    forwarded.KnownIPNetworks.Clear();

    foreach (var network in options.TrustedProxies)
    {
        forwarded.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
    }

    foreach (var network in options.BehindProxy ? OwnNetworks.Find() : [])
    {
        forwarded.KnownIPNetworks.Add(network);
    }
});

var app = builder.Build();

if (options.BehindProxy || options.TrustedProxies.Count > 0)
{
    app.UseForwardedHeaders();
}

app.UseHsts();
app.UseMiddleware<SafeHeadersStep>();
app.UseServiceDefaults();
app.UseAuthentication();
app.MapReverseProxy(proxy =>
{
    proxy.UseWhen(context => context.Request.Path.StartsWithSegments(ProxyRoutes.Prefix), requests =>
    {
        requests.UseMiddleware<BodySizeStep>();
        requests.UseMiddleware<LimitStep>();
        requests.UseMiddleware<AddressLimitStep>();
        requests.UseMiddleware<HiddenPathStep>();
        requests.UseMiddleware<AppVersionStep>();
        requests.UseMiddleware<PauseStep>();
        requests.UseMiddleware<PeopleStep>();
    });
    proxy.UseMiddleware<ServiceOffStep>();
});
app.Map($"{ProxyRoutes.Prefix}/{{**rest}}", (HttpContext context) =>
    context.RefuseAsync(new Error(RequestErrorCodes.Unknown, ErrorKind.NotFound)));

app.Services.GetRequiredService<PeopleLimit>();
await app.RunAsync();
