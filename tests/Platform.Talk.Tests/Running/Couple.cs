using Platform.Rides.Contracts.Events;
using Platform.Talk.Application.Chats;
using Platform.Talk.Infrastructure.Chats;
using Platform.Testing;

namespace Platform.Talk.Tests.Running;

internal sealed class Couple : IDisposable
{
    private readonly TalkApp _app;

    public Couple(TalkApp app)
    {
        _app = app;
        (Customer, Rider) = (app.CreateClient(), app.CreateClient());
        (CustomerId, RiderId) = (app.SignedIn.Add(Customer), app.SignedIn.Add(Rider));
    }

    public HttpClient Customer { get; }

    public HttpClient Rider { get; }

    public Guid CustomerId { get; }

    public Guid RiderId { get; }

    public Guid RideId { get; private set; } = Guid.CreateVersion7();

    public static async Task<Couple> RideAsync(TalkApp app)
    {
        var couple = new Couple(app);
        await couple.MeetAsync();
        return couple;
    }

    public Task MeetAsync(bool isNewRide = false)
    {
        RideId = isNewRide ? Guid.CreateVersion7() : RideId;
        _app.Clock.Move(TimeSpan.FromSeconds(1));
        return AcceptAsync(_app.Clock.GetUtcNow());
    }

    public Task AcceptAsync(DateTimeOffset at) =>
        _app.HearAsync<TripAcceptedConsumer, TripAccepted>(new TripAccepted(RideId, CustomerId, RiderId, at));

    public Task FinishAsync(DateTimeOffset? at = null)
    {
        _app.Clock.Move(TimeSpan.FromSeconds(1));
        return _app.HearAsync<TripFinishedConsumer, TripFinished>(
            new TripFinished(RideId, CustomerId, RiderId, 1000, false, at ?? _app.Clock.GetUtcNow()));
    }

    public async Task<Guid> ChatIdAsync() => (await Customer.SeeAsync<ChatRow[]>($"/rides/{RideId}/chats")).ShouldHaveSingleItem().Id;

    public async Task<SendMessage> WriteAsync(string? text, string? quick = null, int secondsAgo = 0) =>
        new(Guid.CreateVersion7(), await ChatIdAsync(), text, quick, _app.Clock.GetUtcNow().AddSeconds(-secondsAgo));

    public void Dispose()
    {
        Customer.Dispose();
        Rider.Dispose();
    }
}
