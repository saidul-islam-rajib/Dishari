using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Dangers;
using Platform.Persistence;
using Platform.Rides.Application;
using Platform.Rides.Application.Access;
using Platform.Rides.Application.Areas;
using Platform.Rides.Application.Prices;
using Platform.Rides.Domain.Areas;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Domain.Routes;
using Platform.Rides.Infrastructure.OwnParts;
using Platform.Rides.Infrastructure.Persistence;
using Platform.Rides.Tests.Running;
using Platform.Testing;

namespace Platform.Rides.Tests.Prices;

public sealed class PriceTests(Containers containers)
{
    private const string Path = "/prices";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_customer_sees_every_choice_with_all_its_parts()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        using var customer = app.SignIn();

        var quote = await customer.DoAsync<QuoteView>(Path, Ask());

        quote.Choices.Select(choice => choice.Key).ShouldBe(["Bike.Normal", "Bike.Quick", "Bike.Saver"]);
        quote.Choices.ShouldAllBe(choice => choice.TotalPaisa == choice.Parts.Sum(part => part.Paisa) && choice.TotalPaisa % 100 == 0);
        quote.Choices[1].TotalPaisa.ShouldBeGreaterThan(quote.Choices[0].TotalPaisa);
        quote.Choices[2].TotalPaisa.ShouldBeLessThan(quote.Choices[0].TotalPaisa);
        quote.Choices.Select(choice => choice.WaitMinutes).ShouldBe([0, 0, 8]);
        quote.Routes.ShouldHaveSingleItem().User.ShouldBe(RoadUser.Bike);
        quote.Routes[0].Ways.Count.ShouldBe(2);
        quote.Closed.Select(kind => (kind.Kind, kind.State)).ShouldBe([("Cng", nameof(DoorState.NotHere)), (Town.Car, nameof(DoorState.NotHere))]);
        (quote.ValidUntil - app.Clock.GetUtcNow()).ShouldBe(TimeSpan.FromMinutes(5), TimeSpan.FromSeconds(20));
    }

    [Fact]
    public async Task A_shown_price_is_frozen_and_the_same_question_gets_it_again()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        var area = await Town.OpenAsync(app, team);
        using var customer = app.SignIn();
        var ask = Ask();
        var first = await customer.DoAsync<QuoteView>(Path, ask);
        await team.DoAsync<PriceForTeam>($"{Town.Prices}/busy", new SetBusy(area, Town.Bike, 50, BusyReason.Rain, 30, 1, "Rain"));

        (await customer.DoAsync<QuoteView>(Path, ask)).Choices[0].TotalPaisa.ShouldBe(first.Choices[0].TotalPaisa);
        var later = (await customer.DoAsync<QuoteView>(Path, Ask())).Choices[0];
        (later.BusyPercent, later.BusyReason).ShouldBe((50, BusyReason.Rain));
        later.TotalPaisa.ShouldBeGreaterThan(first.Choices[0].TotalPaisa);

        app.Clock.Move(TimeSpan.FromMinutes(31));
        (await customer.DoAsync<QuoteView>(Path, Ask())).Choices[0].TotalPaisa.ShouldBe(first.Choices[0].TotalPaisa);
        using var other = app.SignIn();
        (await other.TryAsync(Path, ask)).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
    }

    [Fact]
    public async Task A_closed_town_answers_with_the_reason_and_no_price()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        var area = await Town.OpenAsync(app, team);
        await team.DoAsync<AreaForTeam>("/admin/ride-areas/pause", new PauseArea(area, "Flood", null, 1, "Rain"));
        using var customer = app.SignIn();

        var quote = await customer.DoAsync<QuoteView>(Path, Ask());
        quote.Choices.ShouldBeEmpty();
        quote.Routes.ShouldBeEmpty();
        quote.Closed.Single(kind => kind.Kind == Town.Bike).ShouldBe(new ClosedKind(Town.Bike, nameof(DoorState.Paused), null, "Flood"));
    }

    [Fact]
    public async Task The_airport_price_stands_beside_the_normal_one()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        var expensive = Fixed() with { Id = Guid.CreateVersion7(), Paisa = 90_000 };
        await team.DoAsync<FixedPriceForTeam>($"{Town.Prices}/fixed", expensive);
        var saved = await team.DoAsync<FixedPriceForTeam>($"{Town.Prices}/fixed", Fixed());
        using var customer = app.SignIn();

        var choice = (await customer.DoAsync<QuoteView>(Path, Ask())).Choices.Single(choice => choice.Key == "Bike.Fixed");
        choice.Parts.ShouldBe([new PricePart(PricePartKind.Fixed, 20_000, "Airport")]);
        (await customer.DoAsync<QuoteView>(Path, new AskPrices(Guid.NewGuid(), [Town.Pickup, new Place(10.01, 10.01)])))
            .Choices.ShouldNotContain(one => one.Key == "Bike.Fixed");
        (await customer.DoAsync<QuoteView>(Path, new AskPrices(Guid.NewGuid(), [Town.Pickup, new Place(10.01, 10.01), Town.Goal])))
            .Choices.ShouldNotContain(one => one.Key == "Bike.Fixed");

        var changed = await team.DoAsync<FixedPriceForTeam>($"{Town.Prices}/fixed", Fixed() with { Id = saved.Id, Paisa = 30_000, Version = 1 });
        (changed.Paisa, changed.Version).ShouldBe((30_000, 2));
        (await team.TryAsync($"{Town.Prices}/fixed", Fixed() with { Id = saved.Id })).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await team.TryAsync($"{Town.Prices}/fixed/remove", new RemoveFixedPrice(saved.Id, "Old"))).ShouldBeEmpty();
        (await team.TryAsync($"{Town.Prices}/fixed/remove", new RemoveFixedPrice(saved.Id, "Old"))).ShouldBe([PriceErrorCodes.UnknownRule]);
        (await team.SeeAsync<PricesForTeam>(Town.Prices)).Fixed.ShouldHaveSingleItem().Id.ShouldBe(expensive.Id);
    }

    [Fact]
    public async Task Wrong_places_and_too_many_questions_are_refused()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        await Town.SetAsync(app, RideSettings.AsksAnHour, "2");
        await Town.SetAsync(app, RideSettings.MostStops, "3");
        using var customer = app.SignIn();
        using var guest = app.CreateClient();
        (await guest.TryAsync(Path, Ask())).ShouldBe([RequestErrorCodes.SignInRequired]);
        (await TryAsync()).ShouldBe([RequestErrorCodes.Required]);
        (await TryAsync(Town.Pickup)).ShouldBe([RequestErrorCodes.Required]);
        (await TryAsync(Town.Pickup, new Place(91, 0))).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await TryAsync([.. Enumerable.Repeat(Town.Pickup, 26)])).ShouldBe([RequestErrorCodes.TooLong]);
        (await TryAsync([.. Enumerable.Repeat(Town.Pickup, 4)])).ShouldBe([RequestErrorCodes.TooLong]);
        (await TryAsync(Town.Pickup, new Place(-60, 100))).ShouldBe([RouteErrorCodes.NoWay]);
        (await TryAsync(Town.Pickup, Town.Goal)).ShouldBeEmpty();
        (await TryAsync(Town.Pickup, Town.Goal)).ShouldBeEmpty();
        (await TryAsync(Town.Pickup, Town.Goal)).ShouldBe([PriceErrorCodes.TooManyAsks]);
        app.Clock.Move(TimeSpan.FromMinutes(61));
        (await TryAsync(Town.Pickup, Town.Goal)).ShouldBeEmpty();

        Task<string[]> TryAsync(params Place[] stops) => customer.TryAsync(Path, new AskPrices(Guid.CreateVersion7(), stops));
    }

    [Fact]
    public async Task The_team_changes_prices_one_after_the_other_and_within_the_limits()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        var area = await Town.OpenAsync(app, team);
        var right = new SavePrice(area, Town.Bike, Town.Details, 1, "New fuel price");
        (await team.TryAsync(Town.Prices, right with { Version = 0 })).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await team.TryAsync(Town.Prices, right with { AreaId = Guid.NewGuid(), Version = 0 })).ShouldBe([AreaErrorCodes.Unknown]);
        (await team.TryAsync(Town.Prices, right with { Kind = "Rocket" })).ShouldBe([RequestErrorCodes.WrongFormat]);
        (await team.TryAsync(Town.Prices, right with { Details = null })).ShouldBe([RequestErrorCodes.Required]);
        await RefusedAsync(new PriceDetails(), RequestErrorCodes.Required);
        await RefusedAsync(Town.Details with { StartPaisa = -1 }, RequestErrorCodes.OutOfRange);
        await RefusedAsync(Town.Details with { QuickPercent = 101 }, RequestErrorCodes.OutOfRange);
        await RefusedAsync(Town.Details with { SaverPercent = 100 }, RequestErrorCodes.OutOfRange);
        await RefusedAsync(Town.Details with { SaverWaitMinutes = 0 }, RequestErrorCodes.Required);
        await RefusedAsync(Town.Details with { BusyHours = [new BusyHours(new OpeningHours(DayOfWeek.Friday, default, default), 0)] }, RequestErrorCodes.OutOfRange);
        await RefusedAsync(Town.Details with { Extras = [new KnownExtra("", Town.Goal, 100)] }, RequestErrorCodes.OutOfRange);
        await RefusedAsync(Town.Details with { Extras = [.. Enumerable.Repeat(new KnownExtra("Bridge", Town.Goal, 100), 101)] }, RequestErrorCodes.TooLong);
        (await team.DoAsync<PriceForTeam>(Town.Prices, right)).Version.ShouldBe(2);

        var busy = new SetBusy(area, Town.Bike, 50, BusyReason.Event, 60, 2, "Fair");
        (await TryBusyAsync(busy with { Percent = 51 })).ShouldBe([PriceErrorCodes.BusyTooHigh]);
        (await TryBusyAsync(busy with { Minutes = 0 })).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await TryBusyAsync(busy with { Kind = Town.Car })).ShouldBe([PriceErrorCodes.UnknownRule]);
        (await TryBusyAsync(busy with { Version = 1 })).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await TryBusyAsync(busy)).ShouldBeEmpty();
        (await team.DoAsync<PriceForTeam>($"{Town.Prices}/busy", busy with { Percent = 0, Minutes = 0, Version = 3 })).Busy.ShouldBeNull();

        var fixedPrice = Fixed();
        (await TryFixedAsync(fixedPrice with { Name = " " })).ShouldBe([RequestErrorCodes.Required]);
        (await TryFixedAsync(fixedPrice with { Kind = null })).ShouldBe([RequestErrorCodes.WrongFormat]);
        (await TryFixedAsync(fixedPrice with { Special = null })).ShouldBe([RequestErrorCodes.Required]);
        (await TryFixedAsync(fixedPrice with { Paisa = 150 })).ShouldBe([RequestErrorCodes.OutOfRange]);
        var list = await team.SeeAsync<PricesForTeam>(Town.Prices);
        (list.Prices.ShouldHaveSingleItem().Version, list.HighestBusyPercent).ShouldBe((4, 50));

        async Task RefusedAsync(PriceDetails details, string code) =>
            (await team.TryAsync(Town.Prices, right with { Details = details })).ShouldBe([code]);
        Task<string[]> TryBusyAsync(SetBusy command) => team.TryAsync($"{Town.Prices}/busy", command);
        Task<string[]> TryFixedAsync(SaveFixedPrice command) => team.TryAsync($"{Town.Prices}/fixed", command);
    }

    [Fact]
    public async Task Each_right_opens_only_its_own_part()
    {
        await using var app = new RidesApp(containers);
        using var customer = app.SignIn();
        using var viewer = app.SignIn(Permissions.ViewPrices);
        using var raiser = app.SignIn(Permissions.RaisePrices);
        (await customer.TrySeeAsync(Town.Prices)).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await viewer.TrySeeAsync(Town.Prices)).ShouldBeEmpty();
        var busy = new SetBusy(Guid.NewGuid(), Town.Bike, 10, BusyReason.Rain, 10, 1, "Rain");
        (await viewer.TryAsync($"{Town.Prices}/busy", busy)).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await raiser.TryAsync($"{Town.Prices}/busy", busy)).ShouldBe([PriceErrorCodes.UnknownRule]);
        (await raiser.TryAsync(Town.Prices, new SavePrice(Guid.NewGuid(), Town.Bike, Town.Details, 0, "Try"))).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await raiser.TryAsync($"{Town.Prices}/fixed", Fixed())).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await raiser.TryAsync($"{Town.Prices}/fixed/remove", new RemoveFixedPrice(Guid.NewGuid(), "Try"))).ShouldBe([RequestErrorCodes.NotAllowed]);
    }

    [Fact]
    public async Task Asked_places_belong_to_the_person_and_leave_with_them()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        using var customer = app.SignIn();
        using var other = app.SignIn();
        await customer.DoAsync<QuoteView>(Path, Ask());
        await other.DoAsync<QuoteView>(Path, Ask());
        var account = await app.UseAsync(services => services.GetRequiredService<RidesContext>().Set<Quote>()
            .OrderBy(quote => quote.MadeAt).Select(quote => quote.AccountId).FirstAsync(Token));

        await app.UseAsync(async services =>
        {
            var parts = await services.GetRequiredService<IOwnParts>().ReadAsync(account, Token);
            ((IEnumerable<object>)parts["askedPrices"]).Count().ShouldBe(1);
            await ActivatorUtilities.CreateInstance<LeavingConsumer>(services).HandleAsync(new AccountDeleted(account, app.Clock.GetUtcNow()), Token);
            return true;
        });

        (await CountAsync(app)).ShouldBe(1);
        app.Clock.Move(TimeSpan.FromHours(24));
        await CleanAsync(app);
        (await CountAsync(app)).ShouldBe(1);
        app.Clock.Move(TimeSpan.FromMinutes(6));
        await CleanAsync(app);
        (await CountAsync(app)).ShouldBe(0);
    }

    private static Task<int> CountAsync(RidesApp app) =>
        app.UseAsync(services => services.GetRequiredService<RidesContext>().Set<Quote>().CountAsync(Token));

    private static Task CleanAsync(RidesApp app) => app.UseAsync(async services =>
    {
        foreach (var cleaner in services.GetServices<ICleaner>())
        {
            await cleaner.CleanAsync(Token);
        }

        return true;
    });

    private static AskPrices Ask() => new(Guid.CreateVersion7(), [Town.Pickup, Town.Goal]);

    private static SaveFixedPrice Fixed() => new(
        Guid.CreateVersion7(), " Airport ", Town.Bike, Town.Square(10.04, 0.015), Town.Square(10.065, 0.02), 20_000, 0, "Start");
}
