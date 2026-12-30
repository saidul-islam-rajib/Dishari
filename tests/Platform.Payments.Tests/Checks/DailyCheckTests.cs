using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Application;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Application;
using Platform.Payments.Application.Access;
using Platform.Payments.Application.Bank;
using Platform.Payments.Application.Checks;
using Platform.Payments.Contracts.Events;
using Platform.Payments.Domain.Bank;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Checks;
using Platform.Payments.Infrastructure.Checks;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Payments.Infrastructure.Pretend;
using Platform.Payments.Tests.Running;
using Platform.Testing;

namespace Platform.Payments.Tests.Checks;

public sealed class DailyCheckTests(Containers containers)
{
    private const string Path = "/admin/daily-check";
    private const string Reason = "The payment company confirmed its mistake";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_day_without_errors_is_checked_once_and_shows_nothing()
    {
        await using var app = await StartAsync();
        await app.PayAsync(Guid.NewGuid(), Guid.NewGuid(), 20_000);
        using var team = Team(app);

        await NextDayAsync(app);
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => CheckAsync(app)));

        var room = await team.SeeAsync<CheckRoom>(Path);
        var day = room.Days.ShouldHaveSingleItem();
        (day.Payments, day.Differences).ShouldBe((2, 0));
        room.Open.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public async Task An_error_of_one_paisa_is_found(int error)
    {
        await using var app = await StartAsync();
        await app.PayAsync(Guid.NewGuid(), Guid.NewGuid(), 20_000);
        await ChangeAsync(app, payments => payments.Where(payment => payment.IsIn)
            .ExecuteUpdateAsync(change => change.SetProperty(payment => payment.Paisa, payment => payment.Paisa + error), Token));
        using var team = Team(app);

        await NextDayAsync(app);

        var found = (await team.SeeAsync<CheckRoom>(Path)).Open.ShouldHaveSingleItem();
        (found.Kind, found.BookPaisa, found.OtherPaisa).ShouldBe((DifferenceKind.OtherAmount, 20_000, 20_000 + error));
    }

    [Fact]
    public async Task A_payment_that_the_company_does_not_know_is_found()
    {
        await using var app = await StartAsync();
        await app.PayAsync(Guid.NewGuid(), Guid.NewGuid(), 20_000);
        await ChangeAsync(app, payments => payments.Where(payment => payment.IsIn).ExecuteDeleteAsync(Token));
        using var team = Team(app);

        await NextDayAsync(app);

        var found = (await team.SeeAsync<CheckRoom>(Path)).Open.ShouldHaveSingleItem();
        (found.Kind, found.BookPaisa, found.OtherPaisa).ShouldBe((DifferenceKind.MissingAtCompany, 20_000, 0));
    }

    [Fact]
    public async Task A_payment_that_the_book_does_not_know_is_found_and_closed_once()
    {
        await using var app = await StartAsync();
        await PlantAsync(app, 700);
        using var team = Team(app);
        await NextDayAsync(app);
        var found = (await team.SeeAsync<CheckRoom>(Path)).Open.ShouldHaveSingleItem();
        (found.Kind, found.BookPaisa, found.OtherPaisa).ShouldBe((DifferenceKind.MissingInBook, 0, 700));

        (await team.TryAsync($"{Path}/close", new CloseDifference(found.Id, " "))).ShouldBe([RequestErrorCodes.Required]);
        (await team.TryAsync($"{Path}/close", new CloseDifference(Guid.NewGuid(), Reason))).ShouldBe([CheckErrorCodes.Unknown]);
        (await team.DoAsync<CheckRoom>($"{Path}/close", new CloseDifference(found.Id, Reason))).Open.ShouldBeEmpty();
        (await team.TryAsync($"{Path}/close", new CloseDifference(found.Id, Reason))).ShouldBe([CheckErrorCodes.AlreadyClosed]);
        (await team.SeeAsync<CheckRoom>(Path)).Open.ShouldBeEmpty();
    }

    [Fact]
    public async Task Days_that_were_missed_are_checked_later_and_empty_days_too()
    {
        await using var app = await StartAsync();
        await NextDayAsync(app);
        await PlantAsync(app, 700);
        app.Clock.Move(TimeSpan.FromDays(2));

        await NextDayAsync(app);

        using var team = Team(app);
        var room = await team.SeeAsync<CheckRoom>(Path);
        room.Days.Select(day => (day.Payments, day.Differences)).ShouldBe([(0, 1), (0, 0), (1, 1), (1, 0)]);
        room.Days.Zip(room.Days.Skip(1)).ShouldAllBe(pair => pair.First.Day == pair.Second.Day.AddDays(1));
    }

    [Fact]
    public async Task Yesterday_waits_for_the_hour_of_the_check()
    {
        await using var app = await StartAsync();
        await app.SetAsync(PaymentsSettings.CheckHour, "23");
        await PlantAsync(app, 700);
        await MoveToAsync(app, TimeSpan.FromDays(1) + TimeSpan.FromHours(22));
        await CheckAsync(app);
        using var team = Team(app);
        (await team.SeeAsync<CheckRoom>(Path)).Open.ShouldBeEmpty();

        app.Clock.Move(TimeSpan.FromMinutes(90));
        await CheckAsync(app);

        (await team.SeeAsync<CheckRoom>(Path)).Open.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task The_line_of_the_bank_settles_a_day_and_books_the_charge()
    {
        await using var app = await StartAsync();
        var number = NumberOf(app);
        await app.PayAsync(Guid.NewGuid(), Guid.NewGuid(), 20_000);
        await NextDayAsync(app);
        var before = await app.SumAsync(Purpose.Company);
        var way = await app.SumAsync(Purpose.OnTheWay);
        using var team = Team(app);
        var net = way - 300;

        await AddAsync(team, "S-1", $"SETTLEMENT {number}", net);
        await AddAsync(team, "S-2", $"SETTLEMENT {number}", net);
        await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => CheckAsync(app)));

        (await app.SumAsync(Purpose.OnTheWay)).ShouldBe(0);
        (await app.SumAsync(Purpose.CompanyCharges)).ShouldBe(300);
        (await app.SumAsync(Purpose.Company)).ShouldBe(before + net);
        (await team.SeeAsync<Page<BankLineRow>>("/admin/bank-lines?state=Open")).Items.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Money_that_never_reaches_the_bank_is_found_after_some_days()
    {
        await using var app = await StartAsync();
        var number = NumberOf(app);
        await app.PayAsync(Guid.NewGuid(), Guid.NewGuid(), 20_000);
        using var team = Team(app);
        await AddAsync(team, "S-1", $"SETTLEMENT {number}", 1);
        await NextDayAsync(app);
        (await team.SeeAsync<CheckRoom>(Path)).Open.ShouldBeEmpty();

        app.Clock.Move(TimeSpan.FromDays(3));
        await CheckAsync(app);
        await CheckAsync(app);

        var found = (await team.SeeAsync<CheckRoom>(Path)).Open.ShouldHaveSingleItem();
        (found.Kind, found.Reference).ShouldBe((DifferenceKind.MissingAtBank, number));
    }

    [Fact]
    public async Task The_team_hears_once_that_money_runs_low_and_once_that_it_is_fine_again()
    {
        await using var app = await StartAsync();
        await app.FinishAsync(app.Trip(new OrderParts(20_000, 20_000, 0, 0, 0)));
        await CheckAsync(app);
        await CheckAsync(app);
        app.Heard!.Of<CompanyMoneyLow>().ShouldHaveSingleItem().IsLow.ShouldBeTrue();
        using var team = Team(app);
        (await team.SeeAsync<CheckRoom>(Path)).IsLow.ShouldBeTrue();
        await AddAsync(team, "O-1", "OWN MONEY", 50_000);
        await AddAsync(team, "O-2", "YEARLY FEE", -1_000);
        var lines = (await team.SeeAsync<Page<BankLineRow>>("/admin/bank-lines?state=Open")).Items;
        var (own, fee) = (lines.Single(line => line.Paisa > 0), lines.Single(line => line.Paisa < 0));

        (await BookAsync(team, own.Id, BankLineUse.OwnMoney, null)).ShouldBe([RequestErrorCodes.Required]);
        (await BookAsync(team, Guid.NewGuid(), BankLineUse.OwnMoney, Reason)).ShouldBe([BankErrorCodes.UnknownLine]);
        (await BookAsync(team, own.Id, BankLineUse.OwnMoney, Reason)).ShouldBeEmpty();
        (await BookAsync(team, own.Id, BankLineUse.OwnMoney, Reason)).ShouldBe([BankErrorCodes.AlreadyUsed]);
        (await BookAsync(team, fee.Id, BankLineUse.BankCharge, Reason)).ShouldBeEmpty();
        await CheckAsync(app);

        app.Heard!.Of<CompanyMoneyLow>().Select(heard => heard.IsLow).ShouldBe([true, false]);
        (await app.SumAsync(Purpose.OwnMoney)).ShouldBe(-50_000);
        (await app.SumAsync(Purpose.CompanyCharges)).ShouldBe(1_000);
    }

    [Fact]
    public async Task Nothing_is_checked_without_an_account_and_nobody_looks_without_the_right()
    {
        await using var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        await NextDayAsync(app);
        using var team = Team(app);
        var room = await team.SeeAsync<CheckRoom>(Path);
        (room.Days.Count, room.IsLow).ShouldBe((0, false));

        using var customer = app.SignIn();
        (await customer.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var viewer = app.SignIn(Permissions.ViewMoney);
        (await viewer.TryAsync($"{Path}/close", new CloseDifference(Guid.NewGuid(), Reason))).ShouldBe([RequestErrorCodes.NotAllowed]);
    }

    private static HttpClient Team(PaymentsApp app) =>
        app.SignIn(Permissions.ViewMoney, Permissions.CloseDifferences, Permissions.ManageBankList);

    private static Task<string[]> BookAsync(HttpClient team, Guid line, BankLineUse use, string? reason) =>
        team.TryAsync("/admin/bank-lines/book", new BookBankLine(line, use, reason));

    private static Task CheckAsync(PaymentsApp app) =>
        app.Services.GetServices<IHostedService>().OfType<CheckWatch>().Single().RunOnceAsync(Token);

    private static string NumberOf(PaymentsApp app) =>
        $"PRETEND-{app.Services.GetRequiredService<LocalCalendar>().DayOf(app.Clock.GetUtcNow()).ToString("yyyyMMdd", CultureInfo.InvariantCulture)}";

    private static async Task NextDayAsync(PaymentsApp app)
    {
        await MoveToAsync(app, TimeSpan.FromDays(1) + TimeSpan.FromHours(12));
        await CheckAsync(app);
    }

    private static Task MoveToAsync(PaymentsApp app, TimeSpan afterMidnight)
    {
        var calendar = app.Services.GetRequiredService<LocalCalendar>();
        var now = app.Clock.GetUtcNow();
        app.Clock.Move(calendar.StartOf(calendar.DayOf(now)) + afterMidnight - now);
        return Task.CompletedTask;
    }

    private static Task AddAsync(HttpClient team, string number, string text, long paisa)
    {
        var taka = (Math.Abs(paisa) / 100m).ToString("0.00", CultureInfo.InvariantCulture);
        return team.DoAsync<BankListAnswer>(
            "/admin/bank-lines",
            new AddBankList("list.csv", $"Date,Reference,Details,Credit,Debit\n2026-12-30,{number},{text},{(paisa > 0 ? taka : "")},{(paisa < 0 ? taka : "")}"));
    }

    private static Task PlantAsync(PaymentsApp app, long paisa) => app.UseAsync(async services =>
    {
        var context = services.GetRequiredService<PaymentsContext>();
        var now = app.Clock.GetUtcNow();
        context.Set<PretendPayment>().Add(new PretendPayment
        {
            Number = Guid.NewGuid(),
            IsIn = true,
            Asked = paisa,
            Paisa = paisa,
            Way = "bkash",
            Answer = Application.Transfers.CompanyAnswer.Paid,
            CompanyNumber = $"PLANTED{Guid.NewGuid():N}",
            MadeAt = now,
            AnsweredAt = now,
        });
        return await context.SaveChangesAsync(Token);
    });

    private static Task ChangeAsync(PaymentsApp app, Func<DbSet<PretendPayment>, Task<int>> change) =>
        app.UseAsync(services => change(services.GetRequiredService<PaymentsContext>().Set<PretendPayment>()));

    private async Task<PaymentsApp> StartAsync()
    {
        var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        var calendar = app.Services.GetRequiredService<LocalCalendar>();
        var now = app.Clock.GetUtcNow();
        app.Clock.Move(calendar.StartOf(calendar.DayOf(now)).AddHours(12) - now);
        await app.OpenCompanyAsync();
        return app;
    }
}
