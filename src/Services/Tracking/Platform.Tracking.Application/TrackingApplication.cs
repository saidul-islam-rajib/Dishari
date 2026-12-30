using Microsoft.Extensions.DependencyInjection;
using Platform.Application;

namespace Platform.Tracking.Application;

public static class TrackingApplication
{
    public static IServiceCollection AddTrackingApplication(this IServiceCollection services) =>
        services.AddUseCases(typeof(TrackingApplication).Assembly);
}
