using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Platform.AppHost;

internal static partial class LatestCodeExtensions
{
    private const string ReadyPath = "/health/ready";
    private const string HttpEndpoint = "http";

    public static IResourceBuilder<TResource> RequireLatestCode<TResource>(this IResourceBuilder<TResource> service)
        where TResource : IResourceWithEndpoints
    {
        service.WithHttpHealthCheck(ReadyPath);
        service.OnResourceReady(async (resource, ready, cancellationToken) =>
        {
            using var client = new HttpClient();
            var address = new Uri(service.GetEndpoint(HttpEndpoint).Url);
            var problem = await new SourceCheck(client, SourceCheck.ReadOwnSource())
                .FindProblemAsync(resource.Name, address, cancellationToken);

            if (problem is not null)
            {
                LogOldCode(ready.Services.GetRequiredService<ILogger<SourceCheck>>(), problem);
                Environment.ExitCode = 1;
                ready.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
            }
        });
        return service;
    }

    [LoggerMessage(LogLevel.Critical, "{Problem}")]
    private static partial void LogOldCode(ILogger logger, string problem);
}
