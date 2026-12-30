using System.ComponentModel.DataAnnotations;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Platform.Dangers;
using Platform.Rides.Application.Offers;
using Platform.ServiceDefaults.Http;
using Platform.Tracking.Contracts.Nearby;

namespace Platform.Rides.Infrastructure.Offers;

public sealed class NearbyOptions
{
    public const string Section = "Nearby";

    [Required]
    public TimeSpan? AnswerWithin { get; set; }
}

public sealed partial class TrackingRiders(HttpClient client, ILogger<TrackingRiders> logger) : INearbyRiders
{
    public const string Service = "tracking";

    public async Task<IReadOnlyList<NearbyRider>> FindAsync(Place place, int reachMetres, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(place);

        try
        {
            using var answer = await client.PostAsJsonAsync(
                $"{InsideCalls.Prefix}/{NearbyPaths.Riders}",
                new AskRidersNearby(place.Latitude, place.Longitude, reachMetres),
                cancellationToken);
            answer.EnsureSuccessStatusCode();
            var found = await answer.Content.ReadFromJsonAsync<IReadOnlyList<RiderNearby>>(cancellationToken) ?? [];
            return [.. found.Select(one => new NearbyRider(one.AccountId, new Place(one.Latitude, one.Longitude), one.IsStanding))];
        }
        catch (Exception problem) when (problem is HttpRequestException or JsonException
            || (problem is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogOff(problem);
            return [];
        }
    }

    [LoggerMessage(LogLevel.Error, "Tracking doesn't say who is nearby")]
    private partial void LogOff(Exception problem);
}
