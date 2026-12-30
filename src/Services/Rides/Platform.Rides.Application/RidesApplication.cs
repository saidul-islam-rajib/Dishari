using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Rides.Application.Areas;
using Platform.Rides.Application.Prices;
using Platform.Rides.Application.Routes;

namespace Platform.Rides.Application;

public static class RidesApplication
{
    public static IServiceCollection AddRidesApplication(this IServiceCollection services) =>

        services
            .AddUseCases(typeof(RidesApplication).Assembly)
            .AddScoped<RideDoor>()
            .AddScoped<RouteFinder>()
            .AddScoped<QuoteMaker>()
            .AddScoped<LicenceNews>();
}
