using Microsoft.Extensions.DependencyInjection;
using Platform.Application;

namespace Platform.Live.Application;

public static class LiveApplication
{
    public static IServiceCollection AddLiveApplication(this IServiceCollection services) =>
        services.AddUseCases(typeof(LiveApplication).Assembly);
}
