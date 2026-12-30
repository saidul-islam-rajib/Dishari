using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Tracking.Application.Meetings;

namespace Platform.Tracking.Application;

public static class TrackingApplication
{
    public static IServiceCollection AddTrackingApplication(this IServiceCollection services) =>
        services.AddUseCases(typeof(TrackingApplication).Assembly)
            .AddScoped<LiveTripReader>()
            .AddScoped<MeetingFollower>()
            .AddScoped<MeetingNews>();
}
