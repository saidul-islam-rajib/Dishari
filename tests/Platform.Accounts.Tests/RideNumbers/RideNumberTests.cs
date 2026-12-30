using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.RideNumbers;
using Platform.Accounts.Domain.RideNumbers;
using Platform.Accounts.Infrastructure.RideNumbers;
using Platform.Accounts.Tests.Running;
using Platform.Application;
using Platform.Domain;
using Platform.Persistence;
using Platform.Rides.Contracts.Events;
using Platform.Testing;

namespace Platform.Accounts.Tests.RideNumbers;

public sealed class RideNumberTests(Containers containers)
{
    private const string Choice = "/account/number-for-riders";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_rider_sees_the_number_only_when_the_customer_wants_it()
    {
        await using var app = new AccountsApp(containers);
        var (customer, rider, trip) = (await app.SignUpAsync(), await app.SignUpAsync(), Guid.CreateVersion7());
        await HearAsync<TripAcceptedConsumer, TripAccepted>(app, new TripAccepted(trip, customer.Account, rider.Account, app.Clock.GetUtcNow()));

        (await ReadAsync(rider, trip)).ShouldBe([RideNumberErrorCodes.Hidden]);
        (await customer.Client.SeeAsync<OwnAccount>("/account")).ShowsNumber.ShouldBeFalse();
        (await customer.Client.DoAsync<NumberChoice>(Choice, new ShowNumber(true))).IsShown.ShouldBeTrue();
        (await customer.Client.SeeAsync<OwnAccount>("/account")).ShowsNumber.ShouldBeTrue();
        (await rider.Client.SeeAsync<RideNumber>($"/rides/{trip}/number")).Number.ShouldBe(customer.Number);
        await customer.Client.DoAsync<NumberChoice>(Choice, new ShowNumber(false));
        (await ReadAsync(rider, trip)).ShouldBe([RideNumberErrorCodes.Hidden]);
    }

    [Fact]
    public async Task The_number_is_never_shown_to_anybody_else()
    {
        await using var app = new AccountsApp(containers);
        var (customer, rider, stranger) = (await app.SignUpAsync(), await app.SignUpAsync(), await app.SignUpAsync());
        var trip = Guid.CreateVersion7();
        await customer.Client.DoAsync<NumberChoice>(Choice, new ShowNumber(true));
        await rider.Client.DoAsync<NumberChoice>(Choice, new ShowNumber(true));
        await HearAsync<TripAcceptedConsumer, TripAccepted>(app, new TripAccepted(trip, customer.Account, rider.Account, app.Clock.GetUtcNow()));

        (await ReadAsync(stranger, trip)).ShouldBe([RideNumberErrorCodes.Hidden]);
        (await ReadAsync(customer, trip)).ShouldBe([RideNumberErrorCodes.Hidden]);
        (await ReadAsync(rider, Guid.CreateVersion7())).ShouldBe([RideNumberErrorCodes.Hidden]);
        using var guest = app.CreateClient();
        (await guest.TryAsync(Choice, new ShowNumber(true))).ShouldBe([RequestErrorCodes.SignInRequired]);
    }

    [Theory]
    [InlineData("finished")]
    [InlineData("cancelled")]
    [InlineData("left")]
    public async Task The_number_hides_again_when_the_ride_ends(string how)
    {
        await using var app = new AccountsApp(containers);
        var (customer, rider, trip) = (await app.SignUpAsync(), await app.SignUpAsync(), Guid.CreateVersion7());
        await customer.Client.DoAsync<NumberChoice>(Choice, new ShowNumber(true));
        var (began, ended) = (app.Clock.GetUtcNow(), app.Clock.GetUtcNow().AddMinutes(9));
        var accepted = new TripAccepted(trip, customer.Account, rider.Account, began);
        await HearAsync<TripAcceptedConsumer, TripAccepted>(app, accepted);

        await (how switch
        {
            "finished" => HearAsync<TripFinishedConsumer, TripFinished>(app, new TripFinished(trip, customer.Account, rider.Account, 900, false, ended)),
            "cancelled" => HearAsync<TripCancelledConsumer, TripCancelled>(app, new TripCancelled(trip, customer.Account, rider.Account, ended)),
            _ => HearAsync<TripRiderLeftConsumer, TripRiderLeft>(app, new TripRiderLeft(trip, customer.Account, rider.Account, ended)),
        });
        await HearAsync<TripAcceptedConsumer, TripAccepted>(app, accepted);

        (await ReadAsync(rider, trip)).ShouldBe([RideNumberErrorCodes.Hidden]);
        await HearAsync<TripAcceptedConsumer, TripAccepted>(app, accepted with { At = ended.AddMinutes(1) });
        (await ReadAsync(rider, trip)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Without_a_number_there_is_nothing_to_show()
    {
        await using var app = new AccountsApp(containers);
        var customer = await app.SignUpByEmailAsync();

        (await customer.Client.TryAsync(Choice, new ShowNumber(true))).ShouldBe([RideNumberErrorCodes.NoNumber]);
        (await customer.Client.TryAsync(Choice, new ShowNumber(false))).ShouldBeEmpty();
    }

    [Fact]
    public async Task Ended_rides_are_forgotten_and_running_ones_stay()
    {
        await using var app = new AccountsApp(containers);
        var (customer, rider) = (await app.SignUpAsync(), await app.SignUpAsync());
        var (ended, running, now) = (Guid.CreateVersion7(), Guid.CreateVersion7(), app.Clock.GetUtcNow());
        await HearAsync<TripFinishedConsumer, TripFinished>(app, new TripFinished(ended, customer.Account, rider.Account, 900, false, now));
        await HearAsync<TripAcceptedConsumer, TripAccepted>(app, new TripAccepted(running, customer.Account, rider.Account, now));
        app.Clock.Move(TimeSpan.FromHours(25));

        await app.UseAsync(async services =>
        {
            foreach (var cleaner in services.GetServices<ICleaner>())
            {
                await cleaner.CleanAsync(Token);
            }

            return true;
        });

        (await app.ReadAsync(context => context.RideMeetings.Where(meeting => meeting.RiderId == rider.Account).Select(meeting => meeting.TripId).ToListAsync(Token)))
            .ShouldBe([running]);
    }

    private static Task<string[]> ReadAsync(Person person, Guid trip) => person.Client.TrySeeAsync($"/rides/{trip}/number");

    private static Task HearAsync<TConsumer, TEvent>(AccountsApp app, TEvent message)
        where TConsumer : IEventConsumer<TEvent>
        where TEvent : class =>
        app.UseAsync(services => services.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async token =>
            {
                await ActivatorUtilities.CreateInstance<TConsumer>(services).HandleAsync(message, token);
                return Result.Success(true);
            },
            keepChangesOnFailure: false,
            Token));
}
