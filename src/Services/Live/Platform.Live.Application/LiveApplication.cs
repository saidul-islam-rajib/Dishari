using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Live.Application.Dangers;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Application.HoleMap;

namespace Platform.Live.Application;

public static class LiveApplication
{
    public static IServiceCollection AddLiveApplication(this IServiceCollection services) =>
        services
            .AddUseCases(typeof(LiveApplication).Assembly)
            .AddScoped<DangerTypeReader>()
            .AddScoped<DangerWork>()
            .AddScoped<DangerLife>()
            .AddScoped<DangerViewers>()
            .AddScoped<HoleMapBuilder>()
            .AddSingleton<HoleMapReader>();
}
