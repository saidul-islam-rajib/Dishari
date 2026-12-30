using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Tracking.Application.Meetings;
using Platform.Tracking.Application.Paths;
using Platform.Tracking.Application.Shares;

namespace Platform.Tracking.Application;

public static class TrackingApplication
{
    public static IServiceCollection AddTrackingApplication(this IServiceCollection services) =>
        services.AddUseCases(typeof(TrackingApplication).Assembly)
            .AddScoped<LiveTripReader>()
            .AddScoped<MeetingFollower>()
            .AddScoped<ArrivalTeller>()
            .AddScoped<RideWatcher>()
            .AddScoped<MeetingNews>()
            .AddScoped<PathSaver>()
            .AddScoped<PathKeeper>()
            .AddScoped<ShareNews>();
}
