using System.Text.Json;
using Platform.Tracking.Application.Meetings;
using Platform.Tracking.Domain.Meetings;
using Platform.Tracking.Infrastructure.Places;
using StackExchange.Redis;

namespace Platform.Tracking.Infrastructure.Meetings;

internal sealed class RedisMeetingNotes(PlaceDatabase places) : IMeetingNotes
{
    private const string OneMeeting = "places:meeting";
    private const string Plan = "plan";
    private const string Step = "step";
    private const string Wander = "wander";
    private const string Watch = "watch";
    private const string Arrival = "arrival";
    private const string Asked = "asked";

    public Task<MeetingNote?> ReadAsync(Guid tripId, CancellationToken cancellationToken) =>
        places.TryAsync<MeetingNote?>(async database =>
        {
            var texts = await database.StringGetAsync([KeyOf(tripId, Plan), KeyOf(tripId, Step), KeyOf(tripId, Wander), KeyOf(tripId, Watch), KeyOf(tripId, Arrival)]);
            return new MeetingNote(Read<RoadPlan>(texts[0]), Read<Approach>(texts[1]), Read<Wandering>(texts[2]), Read<RideWatch>(texts[3]), Read<ToldArrival>(texts[4]));
        });

    public Task KeepAsync(Guid tripId, RoadPlan plan, TimeSpan keptFor, CancellationToken cancellationToken) => KeepAsync(tripId, Plan, plan, keptFor);

    public Task KeepAsync(Guid tripId, Approach approach, TimeSpan keptFor, CancellationToken cancellationToken) =>
        KeepAsync(tripId, Step, approach, keptFor);

    public Task KeepAsync(Guid tripId, Wandering wandering, TimeSpan keptFor, CancellationToken cancellationToken) =>
        KeepAsync(tripId, Wander, wandering, keptFor);

    public Task KeepAsync(Guid tripId, RideWatch watch, TimeSpan keptFor, CancellationToken cancellationToken) =>
        KeepAsync(tripId, Watch, watch, keptFor);

    public Task KeepAsync(Guid tripId, ToldArrival arrival, TimeSpan keptFor, CancellationToken cancellationToken) =>
        KeepAsync(tripId, Arrival, arrival, keptFor);

    public Task<bool> MayAskAsync(Guid tripId, TimeSpan again, CancellationToken cancellationToken) =>
        places.TryAsync(database => database.StringSetAsync(KeyOf(tripId, Asked), Asked, again, When.NotExists));

    public Task ForgetAsync(Guid tripId, CancellationToken cancellationToken) =>
        places.TryAsync(database =>
            database.KeyDeleteAsync([KeyOf(tripId, Plan), KeyOf(tripId, Step), KeyOf(tripId, Wander), KeyOf(tripId, Watch), KeyOf(tripId, Arrival), KeyOf(tripId, Asked)]));

    private static RedisKey KeyOf(Guid tripId, string part) => $"{OneMeeting}:{tripId}:{part}";

    private static T? Read<T>(RedisValue text)
        where T : class => text.IsNull ? null : JsonSerializer.Deserialize<T>(text.ToString());

    private Task<bool> KeepAsync<T>(Guid tripId, string part, T note, TimeSpan keptFor) =>
        places.TryAsync(database => database.StringSetAsync(KeyOf(tripId, part), JsonSerializer.Serialize(note), keptFor));
}
