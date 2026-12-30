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
        return await SendAsync<AskTripRoad, TripRoad>(
            RoadPaths.ToCustomer, new AskTripRoad(tripId, riderId, Write(from), to is null ? null : Write(to)), cancellationToken) is { } found
            ? new AskedRoad(Read(found.Pickup), [.. (found.Road?.Line ?? []).Select(Read)], found.Road?.Metres, found.Road?.Seconds)
            : null;
    }

    public async Task<AskedRide?> AskRideAsync(Guid tripId, Guid riderId, CancellationToken cancellationToken) =>
        await SendAsync<AskTripRoute, TripRoute>(RoadPaths.OfRide, new AskTripRoute(tripId, riderId), cancellationToken) is { } found
            ? new AskedRide([.. found.Stops.Select(Read)], [.. found.Road.Line.Select(Read)], found.Road.Metres, found.Road.Seconds)
            : null;

    private async Task<TAnswer?> SendAsync<TAsk, TAnswer>(string path, TAsk ask, CancellationToken cancellationToken)
        where TAnswer : class
    {
        try
        {
            using var answer = await client.PostAsJsonAsync($"{InsideCalls.Prefix}/{path}", ask, cancellationToken);

            if (answer.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            answer.EnsureSuccessStatusCode();
            return await answer.Content.ReadFromJsonAsync<TAnswer>(cancellationToken);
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

    [LoggerMessage(LogLevel.Error, "Rides doesn't tell the road of a trip")]
    private partial void LogOff(Exception problem);
}
