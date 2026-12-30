using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Domain;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Application.Earnings;
using Platform.Payments.Contracts.Events;
using Platform.Payments.Domain.Book;
using Platform.Payments.Infrastructure.Orders;
using Platform.Payments.Tests.Running;
using Platform.Testing;

namespace Platform.Payments.Tests.Earnings;

public sealed class FineTests(Containers containers)
{
    private static readonly OrderParts _hundred = new(10_000, 0, 0, 0, 0);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_fine_paid_through_the_company_reaches_the_first_rider()
    {
        await using var app = await StartAsync();
        var first = Guid.NewGuid();
        var trip = app.Trip(_hundred, isCash: false, new CollectedFine(Guid.NewGuid(), 2_000, first, 2_000));
        await app.PayAsync(trip.PayerId, trip.OrderId, 12_000);

        await app.FinishAsync(trip);

        (await app.StandOfAsync(trip.EarnerId)).ShouldBe((10_000, 0));
        (await app.StandOfAsync(first)).ShouldBe((2_000, 0));
        (await app.SumAsync(Purpose.Orders)).ShouldBe(0);
        (await app.SumAsync(Purpose.Fines)).ShouldBe(0);
    }

    [Fact]
    public async Task A_fine_paid_in_cash_is_owed_by_the_rider_who_holds_it()
    {
        await using var app = await StartAsync();
        var first = Guid.NewGuid();
        var trip = app.Trip(_hundred, isCash: true, new CollectedFine(Guid.NewGuid(), 2_000, first, 1_500));

        await app.FinishAsync(trip);

        (await app.StandOfAsync(trip.EarnerId)).ShouldBe((0, 2_000));
        (await app.StandOfAsync(first)).ShouldBe((1_500, 0));
        (await app.SumAsync(Purpose.Fines)).ShouldBe(-500);
        (await app.SumAsync(Purpose.Cuts)).ShouldBe(0);
    }

    [Fact]
    public async Task Without_somebody_who_lost_time_the_company_keeps_the_fine()
    {
        await using var app = await StartAsync();

        await app.FinishAsync(app.Trip(_hundred, isCash: true, new CollectedFine(Guid.NewGuid(), 2_000, null, 2_000)));

        (await app.SumAsync(Purpose.Fines)).ShouldBe(-2_000);
    }

    [Fact]
    public async Task The_same_fine_on_two_trips_is_taken_once()
    {
        await using var app = await StartAsync();
        var first = Guid.NewGuid();
        var fine = new CollectedFine(Guid.NewGuid(), 2_000, first, 2_000);
        var cash = app.Trip(_hundred, isCash: true, fine);
        await app.FinishAsync(cash);
        var again = app.Trip(_hundred, isCash: true, fine) with { PayerId = cash.PayerId };
        await app.FinishAsync(again);
        var digital = app.Trip(_hundred, isCash: false, fine) with { PayerId = cash.PayerId };
        await app.PayAsync(digital.PayerId, digital.OrderId, 12_000);
        await app.FinishAsync(digital);
        await app.SendMoneyAsync();

        (await app.StandOfAsync(first)).ShouldBe((2_000, 0));
        (await app.StandOfAsync(cash.PayerId)).ShouldBe((2_000, 0));
        (await app.StandOfAsync(again.EarnerId)).ShouldBe((0, 2_000));
        (await app.StandOfAsync(digital.EarnerId)).ShouldBe((10_000, 0));
        (await app.SumAsync(Purpose.Orders)).ShouldBe(0);
    }

    [Fact]
    public async Task Money_off_for_a_passenger_never_costs_the_rider()
    {
        await using var app = await StartAsync();
        var trip = app.Trip(new OrderParts(10_000, 0, 1_000, 0, FineCredit: 2_000));

        await app.FinishAsync(trip);

        (await app.StandOfAsync(trip.EarnerId)).ShouldBe((2_000, 1_000));
        (await app.SumAsync(Purpose.Fines)).ShouldBe(2_000);
    }

    [Fact]
    public async Task A_fine_of_a_rider_is_taken_whole_from_earnings_and_oldest_first()
    {
        await using var app = await StartAsync();
        var rider = Guid.NewGuid();
        var (old, young) = (await FineAsync(app, rider), await FineAsync(app, rider));
        await TakeAsync(app, rider);
        app.Heard!.Of<EarnerFineTaken>().ShouldBeEmpty();
        (await app.StandOfAsync(rider)).ShouldBe((0, 0));

        await app.FinishAsync(app.Trip(new OrderParts(10_000, 3_999, 0, 0, 0)) with { EarnerId = rider });
        await TakeAsync(app, rider);
        await TakeAsync(app, rider);

        app.Heard.Of<EarnerFineTaken>().ShouldHaveSingleItem().FineId.ShouldBe(old);
        (await app.StandOfAsync(rider)).ShouldBe((1_999, 0));
        await app.FinishAsync(app.Trip(new OrderParts(10_000, 1, 0, 0, 0)) with { EarnerId = rider });
        await TakeAsync(app, rider);
        app.Heard.Of<EarnerFineTaken>()[^1].FineId.ShouldBe(young);
        (await app.StandOfAsync(rider)).ShouldBe((0, 0));
        (await app.SumAsync(Purpose.Fines)).ShouldBe(-4_000);
    }

    [Fact]
    public async Task Fees_owed_come_before_a_fine()
    {
        await using var app = await StartAsync();
        var rider = Guid.NewGuid();
        await FineAsync(app, rider);
        await app.FinishAsync(app.Trip(new OrderParts(10_000, 3_000, 1_001, 0, 0)) with { EarnerId = rider });

        await TakeAsync(app, rider);

        app.Heard!.Of<EarnerFineTaken>().ShouldBeEmpty();
    }

    [Fact]
    public async Task A_fine_removed_before_it_was_taken_is_never_taken()
    {
        await using var app = await StartAsync();
        var rider = Guid.NewGuid();
        var fine = await FineAsync(app, rider);
        await RemoveAsync(app, fine, rider);
        await app.FinishAsync(app.Trip(new OrderParts(10_000, 10_000, 0, 0, 0), isCash: false) with { EarnerId = rider });

        await TakeAsync(app, rider);

        (await app.StandOfAsync(rider)).ShouldBe((10_000, 0));
    }

    [Fact]
    public async Task A_wrong_fine_that_was_taken_is_paid_back_once()
    {
        await using var app = await StartAsync();
        var rider = Guid.NewGuid();
        var fine = await FineAsync(app, rider);
        await app.FinishAsync(app.Trip(new OrderParts(10_000, 10_000, 0, 0, 0), isCash: false) with { EarnerId = rider });
        await TakeAsync(app, rider);
        (await app.StandOfAsync(rider)).OwedTo.ShouldBe(8_000);

        await RemoveAsync(app, fine, rider);
        await RemoveAsync(app, fine, rider);
        await TakeAsync(app, rider);

        (await app.StandOfAsync(rider)).OwedTo.ShouldBe(10_000);
        (await app.SumAsync(Purpose.Fines)).ShouldBe(0);
    }

    [Fact]
    public async Task A_fine_that_is_removed_but_was_never_given_is_not_swallowed()
    {
        await using var app = await StartAsync();
        var fine = await FineAsync(app, Guid.NewGuid());

        await Should.ThrowAsync<InvalidOperationException>(() => RemoveAsync(app, Guid.NewGuid(), Guid.NewGuid()));
        await Should.ThrowAsync<InvalidOperationException>(() => RemoveAsync(app, fine, Guid.NewGuid()));
    }

    [Fact]
    public async Task A_share_larger_than_the_fine_is_refused()
    {
        await using var app = await StartAsync();

        await Should.ThrowAsync<ArgumentException>(() =>
            app.FinishAsync(app.Trip(_hundred, isCash: true, new CollectedFine(Guid.NewGuid(), 2_000, Guid.NewGuid(), 2_001))));
    }

    private static async Task<Guid> FineAsync(PaymentsApp app, Guid rider)
    {
        var fined = new EarnerFined(Guid.NewGuid(), rider, 2_000, app.Clock.GetUtcNow());
        await app.HearAsync<EarnerFinedConsumer, EarnerFined>(fined);
        await app.HearAsync<EarnerFinedConsumer, EarnerFined>(fined);
        app.Clock.Move(TimeSpan.FromMinutes(1));
        return fined.FineId;
    }

    private static Task RemoveAsync(PaymentsApp app, Guid fine, Guid rider) =>
        app.HearAsync<EarnerFineRemovedConsumer, EarnerFineRemoved>(new EarnerFineRemoved(fine, rider));

    private static Task TakeAsync(PaymentsApp app, Guid rider) => app.UseAsync(services =>
        services.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async token =>
            {
                await services.GetRequiredService<FineDesk>().TakeAsync(rider, token);
                return Result.Success(Unit.Value);
            },
            keepChangesOnFailure: false,
            Token));

    private async Task<PaymentsApp> StartAsync()
    {
        var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        await app.OpenCompanyAsync();
        return app;
    }
}
