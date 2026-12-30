using Platform.Rides.Application.Ratings;
using Platform.ServiceDefaults.Http;

namespace Platform.Rides.Api.Ratings;

internal static class RatingEndpoints
{
    private const string Trips = "/trips";
    private const string Team = "/admin/ratings";

    public static void MapRatings(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadOwnRecords, OwnRecords>("/records");
        endpoints.MapQuery<ReadRiderRecord, PersonRecord>("/records/riders/{id}");
        endpoints.MapQuery<ReadOtherPerson, PersonRecord>($"{Trips}/{{id}}/person");
        endpoints.MapQuery<ReadTripRating, TripRating>($"{Trips}/{{id}}/rating");
        endpoints.MapCommand<RateTrip, TripRating>(HttpMethod.Post, $"{Trips}/rate");
        endpoints.MapQuery<ListRatings, IReadOnlyList<TeamRating>>(Team);
        endpoints.MapCommand<DecideRating, TeamRating>(HttpMethod.Post, $"{Team}/decide");
    }
}
