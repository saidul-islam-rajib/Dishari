using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Platform.Rides.Contracts.Trips;
using Platform.ServiceDefaults.Http;
using Platform.Support.Application.Tickets;
using Platform.Support.Domain.Tickets;

namespace Platform.Support.Infrastructure.Tickets;

public sealed class RideFactOptions
{
    public const string Section = "RideFacts";

    [Required]
    [MinLength(InsideOptions.ShortestKey)]
    public string? Key { get; set; }

    [Required]
    public TimeSpan? AnswerWithin { get; set; }
}

internal sealed class ComplaintFile : IComplaintChoices
{
    private const string Resource = "ride-complaints.json";

    private static readonly JsonSerializerOptions _format = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public IReadOnlyList<ComplaintChoice> All { get; } = Read();

    private static ComplaintChoice[] Read()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource)!;
        return JsonSerializer.Deserialize<ComplaintChoice[]>(stream, _format)!;
    }
}

public sealed partial class RidesTellFacts(HttpClient client, ILogger<RidesTellFacts> logger) : IRideFacts
{
    public const string Service = "rides";

    public async Task<AskedFacts> AskAsync(Guid tripId, Guid accountId, CancellationToken cancellationToken)
    {
        try
        {
            using var answer = await client.PostAsJsonAsync(
                $"{InsideCalls.Prefix}/{TripFactPaths.OfTrip}", new AskTripFacts(tripId, accountId), cancellationToken);

            if (answer.StatusCode == HttpStatusCode.NotFound)
            {
                return new AskedFacts(false, null);
            }

            answer.EnsureSuccessStatusCode();
            return new AskedFacts(true, Read((await answer.Content.ReadFromJsonAsync<TripFacts>(cancellationToken))!));
        }
        catch (Exception problem) when (problem is HttpRequestException or JsonException
            || (problem is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogOff(problem);
            return new AskedFacts(true, null);
        }
    }

    private static RideFacts Read(TripFacts facts) => new(
        facts.IsRider,
        facts.OtherId,
        facts.State,
        facts.Kind,
        facts.BookedAt,
        facts.AcceptedAt,
        facts.ArrivedAt,
        facts.StartedAt,
        facts.EndedAt,
        [.. facts.Booked.Select(Read)],
        facts.Left is { } left ? Read(left) : null,
        facts.LeftMetresAway,
        facts.EndReason,
        facts.BookedMetres,
        facts.DrivenMetres,
        [.. facts.Price.Select(part => new RidePrice(part.Kind, part.Paisa))],
        facts.TotalPaisa,
        facts.ToPayPaisa,
        facts.PayWay,
        facts.CustomerSaysPaid,
        facts.RiderSaysPaid);

    private static RidePlace Read(FactPlace place) => new(place.Latitude, place.Longitude, place.Name);

    [LoggerMessage(LogLevel.Error, "Rides doesn't tell the facts of a trip")]
    private partial void LogOff(Exception problem);
}
