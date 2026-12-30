using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Rides.Application.Areas;

namespace Platform.Rides.Application;

public static class RidesApplication
{
    public static IServiceCollection AddRidesApplication(this IServiceCollection services) =>

        services
            .AddUseCases(typeof(RidesApplication).Assembly)
            .AddScoped<RideDoor>()
            .AddScoped<LicenceNews>();
}
