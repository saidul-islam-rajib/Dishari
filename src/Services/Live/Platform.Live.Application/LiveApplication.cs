using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Live.Application.Corrections;
using Platform.Live.Application.Dangers;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Application.HoleMap;
using Platform.Live.Application.Rides;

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
            .AddScoped<DangerDoubts>()
            .AddScoped<JudgedHoles>()
            .AddScoped<VisitedHoles>()
            .AddScoped<HoleMapBuilder>()
            .AddScoped<CorrectedPlaces>()
            .AddSingleton<RideMeter>()
            .AddSingleton<HoleMapReader>();
}
