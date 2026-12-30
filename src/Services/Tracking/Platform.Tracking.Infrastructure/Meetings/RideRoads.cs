using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Platform.Dangers;
using Platform.Rides.Contracts.Roads;
using Platform.ServiceDefaults.Http;
using Platform.Tracking.Application.Meetings;

namespace Platform.Tracking.Infrastructure.Meetings;

public sealed class RoadOptions
{
    public const string Section = "Roads";

    [Required]
    public TimeSpan? AnswerWithin { get; set; }
}

public sealed partial class RideRoads(HttpClient client, ILogger<RideRoads> logger) : IRoads
{
    public const string Service = "rides";

    public async Task<AskedRoad?> AskAsync(Guid tripId, Guid riderId, Place from, Place? to, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(from);

        try
        {
            using var answer = await client.PostAsJsonAsync(
                $"{InsideCalls.Prefix}/{RoadPaths.ToCustomer}", new AskTripRoad(tripId, riderId, Write(from), to is null ? null : Write(to)), cancellationToken);

            if (answer.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            answer.EnsureSuccessStatusCode();
            return await answer.Content.ReadFromJsonAsync<TripRoad>(cancellationToken) is { } found
                ? new AskedRoad(Read(found.Pickup), [.. (found.Road?.Line ?? []).Select(Read)], found.Road?.Metres, found.Road?.Seconds)
                : null;
        }
        catch (Exception problem) when (problem is HttpRequestException or JsonException
            || (problem is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogOff(problem);
            return null;
        }
    }

    private static RoadPoint Write(Place place) => new(place.Latitude, place.Longitude);

    private static Place Read(RoadPoint point) => new(point.Latitude, point.Longitude);

    [LoggerMessage(LogLevel.Error, "Rides doesn't tell the road to the pickup")]
    private partial void LogOff(Exception problem);
}
