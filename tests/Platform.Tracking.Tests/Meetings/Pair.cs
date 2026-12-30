using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Contracts.Events;
using Platform.Tracking.Application.Meetings;
using Platform.Tracking.Infrastructure.Meetings;
using Platform.Tracking.Tests.Running;

namespace Platform.Tracking.Tests.Meetings;

internal sealed class Pair : IDisposable
{
    private const double Accuracy = 5;
    private readonly TrackingApp _app;
    private readonly DateTimeOffset _start;

    private Pair(TrackingApp app)
    {
        _app = app;
        _start = app.Clock.GetUtcNow();
        (Customer, Rider) = (app.CreateClient(), app.CreateClient());
        (CustomerId, RiderId) = (app.SignedIn.Add(Customer), app.SignedIn.Add(Rider));
    }

    public Guid TripId { get; } = Guid.CreateVersion7();

    public HttpClient Customer { get; }

    public HttpClient Rider { get; }

    public Guid CustomerId { get; }

    public Guid RiderId { get; }

    public static async Task<Pair> MeetAsync(TrackingApp app, bool isAccepted = true)
    {
        var pair = new Pair(app);

        if (isAccepted)
        {
            await pair.AcceptAsync(0);
        }

        return pair;
    }

    public SendTripPlace At(Place place, bool isStanding = false, int secondsAgo = 0) =>
        new(TripId, place, Accuracy, isStanding, _app.Clock.GetUtcNow().AddSeconds(-secondsAgo));

    public Task LoseAsync(int minute) =>
        HearAsync<TripRiderLeftConsumer, TripRiderLeft>(new TripRiderLeft(TripId, CustomerId, RiderId, _start.AddMinutes(minute)));

    public Task AcceptAsync(int minute, Guid? riderId = null) =>
        HearAsync<TripAcceptedConsumer, TripAccepted>(new TripAccepted(TripId, CustomerId, riderId ?? RiderId, _start.AddMinutes(minute)));

    public Task StartAsync(int minute) =>
        HearAsync<TripStartedConsumer, TripStarted>(new TripStarted(TripId, CustomerId, RiderId, _start.AddMinutes(minute)));

    public Task FinishAsync(int minute) =>
        HearAsync<TripFinishedConsumer, TripFinished>(new TripFinished(TripId, CustomerId, RiderId, 1000, false, _start.AddMinutes(minute)));

    public Task CancelAsync(int minute) =>
        HearAsync<TripCancelledConsumer, TripCancelled>(new TripCancelled(TripId, CustomerId, RiderId, _start.AddMinutes(minute)));

    public Task HearAsync<TConsumer, TEvent>(TEvent message)
        where TConsumer : IEventConsumer<TEvent>
        where TEvent : class =>
        _app.UseAsync(services => services.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async token =>
            {
                await ActivatorUtilities.CreateInstance<TConsumer>(services).HandleAsync(message, token);
                return Result.Success(true);
            },
            keepChangesOnFailure: false,
            TestContext.Current.CancellationToken));

    public void Dispose()
    {
        Customer.Dispose();
        Rider.Dispose();
    }
}
