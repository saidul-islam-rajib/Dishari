using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Rides.Application.Areas;
using Platform.Rides.Application.Cancelling;
using Platform.Rides.Application.Fines;
using Platform.Rides.Application.Offers;
using Platform.Rides.Application.Prices;
using Platform.Rides.Application.Ratings;
using Platform.Rides.Application.Routes;
using Platform.Rides.Application.Trips;
using Platform.Rides.Application.Work;

namespace Platform.Rides.Application;

public static class RidesApplication
{
    public static IServiceCollection AddRidesApplication(this IServiceCollection services) =>

        services
            .AddUseCases(typeof(RidesApplication).Assembly)
            .AddScoped<RideDoor>()
            .AddScoped<RouteFinder>()
            .AddScoped<QuoteMaker>()
            .AddScoped<BookingGate>()
            .AddScoped<RiderSearch>()
            .AddScoped<TripSteps>()
            .AddScoped<ApproachNews>()
            .AddScoped<FineDesk>()
            .AddScoped<RecordReader>()
            .AddScoped<ComplaintNews>()
            .AddScoped<RatingDesk>()
            .AddScoped<FineNews>()
            .AddScoped<FineWriter>()
            .AddScoped<StreetMeeting>()
            .AddScoped<CandidateFinder>()
            .AddScoped<TripWriter>()
            .AddScoped<CustomerNews>()
            .AddScoped<WorkDesk>()
            .AddScoped<RiderNews>()
            .AddScoped<SilentRiders>()
            .AddScoped<LicenceNews>();
}
