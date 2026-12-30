using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Application.Access;
using Platform.Payments.Application.Bank;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Charges;
using Platform.Payments.Contracts.Events;
using Platform.Payments.Domain.Bank;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Domain.Refunds;
using Platform.Payments.Infrastructure.Orders;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Payments.Infrastructure.Pretend;
using Platform.Payments.Tests.Running;
using Platform.Testing;

namespace Platform.Payments.Tests.Bank;

public sealed class BankListTests(Containers containers)
{
    private const string Lines = "/admin/bank-lines";
    private const string Headings = "Date,Reference,Details,Credit,Debit";
    private const long Price = 50_000;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_package_is_paid_through_the_bank()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        using var team = Team(app);

        (await customer.SeeAsync<ChargeView>(Path(order))).Ways.Select(way => way.Key).ShouldBe(["bkash", "nagad", "card", "bank"]);
        var chosen = await ChooseBankAsync(customer, order);
        (chosen.Page, chosen.IsWaiting, chosen.Bank!.Number).ShouldBe((null, false, "1234567891"));
        chosen.Bank.Until.ShouldBe(app.Clock.GetUtcNow().AddDays(5), TimeSpan.FromMinutes(1));
        (await ChooseBankAsync(customer, order)).Bank!.Reference.ShouldBe(chosen.Bank.Reference);
        (await customer.SeeAsync<ChargeView>(Path(order))).Bank!.Reference.ShouldBe(chosen.Bank.Reference);

        app.Clock.Move(TimeSpan.FromDays(2));
        await app.AskCompanyAsync();
        var answer = await AddAsync(team, $"2026-12-30,B-1,NPSB {chosen.Bank.Reference} RAHIM,500.00,");

        answer.ShouldBe(new BankListAnswer(1, 0, 1, 0));
        var paid = await customer.SeeAsync<ChargeView>(Path(order));
        (paid.State, paid.Way, paid.Bank).ShouldBe((ChargeState.Paid, "bank", null));
        app.Heard!.Of<ChargeSettled>().ShouldHaveSingleItem().Way.ShouldBe("bank");
        (await SumAsync(app, Purpose.Sales)).ShouldBe(-Price);
        (await SumAsync(app, Purpose.Company)).ShouldBe(Price + 100);
    }

    [Fact]
    public async Task The_same_list_twice_or_at_once_pays_once()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        using var team = Team(app);
        var reference = (await ChooseBankAsync(customer, order)).Bank!.Reference;
        var row = $"2026-12-30,B-1,{reference},500,";

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => AddAsync(team, row, row)));

        answers.Sum(answer => answer.Added).ShouldBe(1);
        answers.Sum(answer => answer.Known).ShouldBe(3);
        app.Heard!.Of<ChargeSettled>().Count.ShouldBe(1);
        (await SumAsync(app, Purpose.Sales)).ShouldBe(-Price);
        (await team.TryAsync(Lines, List(row.Replace(",500,", ",600,", StringComparison.Ordinal)))).ShouldBe([BankErrorCodes.ChangedRow]);
    }

    [Fact]
    public async Task Too_little_money_pays_nothing_and_waits_for_a_person_to_send_it_back()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        using var team = Team(app);
        var reference = (await ChooseBankAsync(customer, order)).Bank!.Reference;

        await AddAsync(team, $"2026-12-30,B-1,{reference},499.99,");
        await app.SendMoneyAsync();

        (await customer.SeeAsync<ChargeView>(Path(order))).State.ShouldBe(ChargeState.Open);
        (await RefundsAsync(app)).ShouldBe([(RefundCause.WrongAmount, RefundState.Sending, 49_999, true)]);
    }

    [Fact]
    public async Task A_second_transfer_with_the_same_reference_goes_back()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        using var team = Team(app);
        var reference = (await ChooseBankAsync(customer, order)).Bank!.Reference;

        await AddAsync(team, $"2026-12-30,B-1,{reference},500,", $"2026-12-30,B-2,{reference},500,");

        app.Heard!.Of<ChargeSettled>().Count.ShouldBe(1);
        (await RefundsAsync(app)).ShouldBe([(RefundCause.PaidTwice, RefundState.Sending, Price, true)]);
        (await SumAsync(app, Purpose.Company)).ShouldBe((2 * Price) + 100);
    }

    [Fact]
    public async Task Another_way_stays_open_and_a_transfer_after_it_goes_back()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        using var team = Team(app);
        var reference = (await ChooseBankAsync(customer, order)).Bank!.Reference;
        var started = await customer.DoAsync<ChargeView>("/charges/pay", new PayCharge("pass", order, "bkash"));
        await app.PlayAsync(started, PretendDeed.Pay);
        app.Clock.Move(TimeSpan.FromSeconds(5));
        (await customer.DoAsync<ChargeView>($"{Path(order)}/look", new { })).Way.ShouldBe("bkash");

        await AddAsync(team, $"2026-12-30,B-1,{reference},500,");

        (await RefundsAsync(app)).ShouldBe([(RefundCause.PaidTwice, RefundState.Sending, Price, true)]);
    }

    [Fact]
    public async Task After_the_last_day_the_order_ends_and_late_money_goes_back()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        using var team = Team(app);
        var reference = (await ChooseBankAsync(customer, order)).Bank!.Reference;

        app.Clock.Move(TimeSpan.FromDays(5));
        await app.AskCompanyAsync();
        await app.AskCompanyAsync();
        app.Heard!.Of<ChargeRefused>().Count.ShouldBe(1);
        (await customer.SeeAsync<ChargeView>(Path(order))).State.ShouldBe(ChargeState.Expired);

        await AddAsync(team, $"2026-12-30,B-1,{reference},500,");
        (await RefundsAsync(app)).ShouldBe([(RefundCause.PaidLate, RefundState.Sending, Price, true)]);
    }

    [Fact]
    public async Task A_person_matches_what_the_list_did_not_say_clearly()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        using var team = Team(app);
        var reference = (await ChooseBankAsync(customer, order)).Bank!.Reference;
        var answer = await AddAsync(
            team, "2026-12-30,B-1,no code,500,", "2026-12-29,B-2,rent,,300", "2026-12-28,B-3,somebody,20,");
        answer.ShouldBe(new BankListAnswer(3, 0, 0, 3));

        var open = await team.SeeAsync<Page<BankLineRow>>($"{Lines}?state=Open");
        open.Items.Select(line => line.BankNumber).ShouldBe(["B-1", "B-2", "B-3"]);
        var (missing, rent, other) = (open.Items[0], open.Items[1], open.Items[2]);

        (await team.TryAsync($"{Lines}/match", new MatchBankLine(missing.Id, "DSHAAAAAAA", "asked by phone"))).ShouldBe([BankErrorCodes.UnknownReference]);
        (await team.TryAsync($"{Lines}/match", new MatchBankLine(rent.Id, reference, "asked by phone"))).ShouldBe([BankErrorCodes.NotMoneyIn]);
        (await team.TryAsync($"{Lines}/match", new MatchBankLine(Guid.NewGuid(), reference, "asked by phone"))).ShouldBe([BankErrorCodes.UnknownLine]);
        var used = await team.DoAsync<BankLineRow>($"{Lines}/match", new MatchBankLine(missing.Id, reference, "asked by phone"));
        used.State.ShouldBe(BankLineState.Used);
        (await team.TryAsync($"{Lines}/match", new MatchBankLine(missing.Id, reference, "asked by phone"))).ShouldBe([BankErrorCodes.AlreadyUsed]);
        (await team.TryAsync($"{Lines}/set-aside", new SetBankLineAside(missing.Id, "asked by phone"))).ShouldBe([BankErrorCodes.AlreadyUsed]);
        (await team.DoAsync<BankLineRow>($"{Lines}/set-aside", new SetBankLineAside(other.Id, "a gift"))).State.ShouldBe(BankLineState.SetAside);

        (await customer.SeeAsync<ChargeView>(Path(order))).State.ShouldBe(ChargeState.Paid);
        (await RefundsAsync(app)).ShouldBeEmpty();
        var first = await team.SeeAsync<Page<BankLineRow>>($"{Lines}?size=2");
        first.HasMore.ShouldBeTrue();
        (await team.SeeAsync<Page<BankLineRow>>($"{Lines}?size=2&after={first.Items[1].Id}")).Items
            .ShouldHaveSingleItem().BankNumber.ShouldBe("B-3");
    }

    [Theory]
    [InlineData("Day,Amount\n2026-12-30,5", BankErrorCodes.UnknownFormat)]
    [InlineData("2026-12-30,B-1,text,5,", BankErrorCodes.UnknownFormat)]
    [InlineData(Headings + "\n2026-13-30,B-1,text,5,", BankErrorCodes.BrokenRow)]
    [InlineData(Headings + "\n2026-12-30,,text,5,", BankErrorCodes.BrokenRow)]
    [InlineData(Headings + "\n2026-12-30,B-1,text,5,5", BankErrorCodes.BrokenRow)]
    [InlineData(Headings + "\n2026-12-30,B-1,text,,", BankErrorCodes.BrokenRow)]
    [InlineData(Headings + "\n2026-12-30,B-1,text,-5,", BankErrorCodes.BrokenRow)]
    [InlineData(Headings + "\n2026-12-30,B-1,text,5.001,", BankErrorCodes.BrokenRow)]
    [InlineData(Headings + "\n2026-12-30,B-1,text,99999999999999999999999999999999,", BankErrorCodes.BrokenRow)]
    [InlineData(Headings + "\n2026-12-30,B-1", BankErrorCodes.BrokenRow)]
    [InlineData(Headings + "\n2026-12-30,B-1,\"te\"xt\",5,", BankErrorCodes.BrokenRow)]
    [InlineData(Headings + "\n2026-12-30,B-1,text,5,\n2026-12-30,B-1,text,6,", BankErrorCodes.ChangedRow)]
    public async Task A_broken_file_saves_nothing(string content, string code)
    {
        await using var app = new PaymentsApp(containers);
        using var team = Team(app);
        var lines = content.Replace("\n2026-12-30,B-1", "\n2026-12-01,B-0,good,1,\n2026-12-30,B-1", StringComparison.Ordinal);

        (await team.TryAsync(Lines, new AddBankList("december.csv", lines))).ShouldBe([code]);

        (await team.SeeAsync<Page<BankLineRow>>(Lines)).Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Other_ways_to_write_a_row_are_understood()
    {
        await using var app = new PaymentsApp(containers);
        using var team = Team(app);

        var answer = await team.DoAsync<BankListAnswer>(Lines, new AddBankList(
            "december.csv", "\uFEFFDEBIT,Credit,details,Reference,date,Balance\r\n,\"1,250.50\",\"a, b\",B-1,30/12/2026,7\r\n10,,x,B-2,30 Dec 2026,\r\n"));

        answer.Added.ShouldBe(2);
        var lines = await team.SeeAsync<Page<BankLineRow>>(Lines);
        lines.Items.Select(line => (line.Paisa, line.Text, line.Day)).ShouldBe(
            [(125_050, "a, b", new DateOnly(2026, 12, 30)), (-1_000, "x", new DateOnly(2026, 12, 30))]);
    }

    [Fact]
    public async Task A_file_that_is_too_long_or_empty_is_refused()
    {
        await using var app = new PaymentsApp(containers);
        using var team = Team(app);
        var rows = Enumerable.Range(0, BankListReader.MostRows + 1)
            .Select(row => string.Create(CultureInfo.InvariantCulture, $"2026-12-30,B-{row},x,1,"));

        (await team.TryAsync(Lines, List([.. rows]))).ShouldBe([BankErrorCodes.TooManyRows]);
        (await team.TryAsync(Lines, new AddBankList("x", " "))).ShouldBe([RequestErrorCodes.Required]);
        (await AddAsync(team)).ShouldBe(new BankListAnswer(0, 0, 0, 0));
    }

    [Fact]
    public async Task Only_people_with_the_right_see_and_change_bank_lines()
    {
        await using var app = new PaymentsApp(containers);
        using var viewer = app.SignIn(Permissions.ViewMoney);
        using var customer = app.SignIn();

        (await viewer.TrySeeAsync(Lines)).ShouldBeEmpty();
        (await viewer.TryAsync(Lines, List())).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await viewer.TryAsync($"{Lines}/match", new MatchBankLine(Guid.NewGuid(), "DSH", "why not"))).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await customer.GetAsync(Lines, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_trip_can_not_wait_for_the_bank()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app, "trip");
        using var _ = customer;

        (await customer.TryAsync("/charges/pay", new PayCharge("trip", order, "bank"))).ShouldBe([ChargeErrorCodes.WayOff]);
    }

    private static string Path(Guid order) => $"/charges/pass/{order}";

    private static HttpClient Team(PaymentsApp app) => app.SignIn(Permissions.ViewMoney, Permissions.ManageBankList);

    private static AddBankList List(params string[] rows) => new("december.csv", string.Join('\n', [Headings, .. rows]));

    private static Task<BankListAnswer> AddAsync(HttpClient team, params string[] rows) =>
        team.DoAsync<BankListAnswer>(Lines, List(rows));

    private static Task<ChargeView> ChooseBankAsync(HttpClient customer, Guid order) =>
        customer.DoAsync<ChargeView>("/charges/pay", new PayCharge("pass", order, "bank"));

    private static Task<long> SumAsync(PaymentsApp app, Purpose purpose) => app.UseAsync(services =>
        services.GetRequiredService<IBookStore>().SumAsync(new Pot(purpose), Token));

    private static Task<(RefundCause, RefundState, long, bool)[]> RefundsAsync(PaymentsApp app) => app.UseAsync(async services =>
        (await services.GetRequiredService<PaymentsContext>().Set<Refund>().AsNoTracking().ToListAsync(Token))
            .Select(refund => (refund.Cause, refund.State, refund.Paisa, refund.Route == RefundRoute.ByHand)).ToArray());

    private static async Task<(HttpClient Customer, Guid Order)> WantAsync(PaymentsApp app, string kind = "pass")
    {
        var customer = app.CreateClient();
        app.Payer = app.SignedIn.Add(customer);
        var order = Guid.NewGuid();
        await app.HearAsync<ChargeWantedConsumer, ChargeWanted>(
            new ChargeWanted(kind, order, app.Payer, Price, app.Clock.GetUtcNow().AddMinutes(30)));
        return (customer, order);
    }

    private async Task<PaymentsApp> StartAsync()
    {
        var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        await app.OpenCompanyAsync();
        return app;
    }
}
