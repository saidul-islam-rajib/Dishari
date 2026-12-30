using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Domain;
using Platform.Identity.Contracts.Events;
using Platform.Rides.Infrastructure.Work;

namespace Platform.Rides.Tests.Running;

internal static class Riders
{
    private static int _version;

    public static HttpClient SignInWithAccount(this RidesApp app, out Guid account, params string[] permissions)
    {
        var client = app.CreateClient();
        account = app.SignedIn.Add(client, permissions);
        return client;
    }

    public static Task LearnRiderAsync(
        this RidesApp app, Guid account, bool mayRide = true, bool? isWoman = null, string vehicle = "Motorbike", DateOnly? goodUntil = null) =>
        app.HearAsync<RiderConsumer, RiderProfileChanged>(new RiderProfileChanged(
            account, mayRide, mayRide ? vehicle : null, mayRide ? 1 : 0, goodUntil, isWoman, Interlocked.Increment(ref _version)));

    public static Task HearAsync<TConsumer, TEvent>(this RidesApp app, TEvent message)
        where TConsumer : IEventConsumer<TEvent>
        where TEvent : class =>
        app.UseAsync(services => services.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async token =>
            {
                await ActivatorUtilities.CreateInstance<TConsumer>(services).HandleAsync(message, token);
                return Result.Success(true);
            },
            keepChangesOnFailure: false,
            TestContext.Current.CancellationToken));
}
