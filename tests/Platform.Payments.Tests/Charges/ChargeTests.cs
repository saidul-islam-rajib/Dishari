using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Application;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Charges;
using Platform.Payments.Contracts.Events;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Domain.Refunds;
using Platform.Payments.Infrastructure.Orders;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Payments.Infrastructure.Pretend;
using Platform.Payments.Tests.Running;
using Platform.Testing;

namespace Platform.Payments.Tests.Charges;

public sealed class ChargeTests(Containers containers)
{
    private const long Price = 12_000;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_order_is_paid_on_the_page_of_the_company()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;

        var open = await customer.SeeAsync<ChargeView>(Path(order));
        (open.State, open.Paisa, open.IsWaiting).ShouldBe((ChargeState.Open, Price, false));
        open.Ways.Select(way => way.Key).ShouldBe(["bkash", "nagad", "card"]);

        var started = await PayAsync(customer, order);
        started.Page!.AbsoluteUri.ShouldStartWith("http://dashboard.test/pretend-payment/");
        await app.PlayAsync(started, PretendDeed.Pay);
        var paid = await LookAsync(app, customer, order);

        (paid.State, paid.Way, paid.Ways.Count).ShouldBe((ChargeState.Paid, "bkash", 0));
        var settled = app.Heard!.Of<ChargeSettled>().ShouldHaveSingleItem();
        (settled.Kind, settled.OrderId, settled.Paisa, settled.Way).ShouldBe(("trip", order, Price, "bkash"));
        app.Heard.KeysOf<ChargeSettled>().ShouldBe([order.ToString()]);
        (await SumAsync(app, Purpose.Orders)).ShouldBe(-Price);
        (await customer.TryAsync("/charges/pay", new PayCharge("trip", order, "bkash"))).ShouldBe([ChargeErrorCodes.Closed]);
    }

    [Fact]
    public async Task A_notice_that_comes_often_and_at_once_settles_once()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        var started = await PayAsync(customer, order);
        await app.PlayAsync(started, PretendDeed.Pay);
        using var company = app.CreateClient();
        var number = started.Page!.Segments[^1];

        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => company.PostAsync($"/notices/{number}", null, Token)));

        answers.ShouldAllBe(answer => answer.StatusCode == HttpStatusCode.Accepted);
        app.Heard!.Of<ChargeSettled>().Count.ShouldBe(1);
        (await SumAsync(app, Purpose.Orders)).ShouldBe(-Price);
        (await company.PostAsync($"/notices/{Guid.NewGuid()}", null, Token)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Without_any_notice_we_ask_by_ourselves()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        await app.PlayAsync(await PayAsync(customer, order), PretendDeed.Pay);

        await app.AskCompanyAsync();
        app.Heard!.Of<ChargeSettled>().ShouldBeEmpty();
        app.Clock.Move(TimeSpan.FromMinutes(1));
        await app.AskCompanyAsync();

        app.Heard.Of<ChargeSettled>().Count.ShouldBe(1);
    }

    [Fact]
    public async Task Money_that_is_on_its_way_shows_as_waiting_and_is_not_paid_again()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        var started = await PayAsync(customer, order);
        await app.PlayAsync(started, PretendDeed.Wait);

        (await LookAsync(app, customer, order)).IsWaiting.ShouldBeTrue();
        (await customer.TryAsync("/charges/pay", new PayCharge("trip", order, "nagad"))).ShouldBe([ChargeErrorCodes.Waiting]);

        app.Clock.Move(TimeSpan.FromDays(2));
        await app.AskCompanyAsync();
        (await customer.SeeAsync<ChargeView>(Path(order))).State.ShouldBe(ChargeState.Open);

        await app.PlayAsync(started, PretendDeed.Pay);
        (await LookAsync(app, customer, order)).State.ShouldBe(ChargeState.Paid);
        app.Heard!.Of<ChargeRefused>().ShouldBeEmpty();
    }

    [Fact]
    public async Task A_refused_payment_can_be_tried_another_way()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        await app.PlayAsync(await PayAsync(customer, order), PretendDeed.Refuse);

        var refused = await LookAsync(app, customer, order);
        (refused.State, refused.IsWaiting, refused.HasFailed, refused.Ways.Count).ShouldBe((ChargeState.Open, false, true, 3));

        var second = await PayAsync(customer, order, "nagad");
        second.HasFailed.ShouldBeFalse();
        await app.PlayAsync(second, PretendDeed.Pay);
        (await LookAsync(app, customer, order)).Way.ShouldBe("nagad");
    }

    [Fact]
    public async Task The_second_of_two_payments_goes_back()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        var first = await PayAsync(customer, order);
        var second = await PayAsync(customer, order, "card");
        await app.PlayAsync(first, PretendDeed.Pay);
        await app.PlayAsync(second, PretendDeed.Pay);

        (await LookAsync(app, customer, order)).State.ShouldBe(ChargeState.Paid);
        await app.SendMoneyAsync();

        app.Heard!.Of<ChargeSettled>().Count.ShouldBe(1);
        (await RefundAsync(app)).ShouldBe((RefundCause.PaidTwice, RefundState.Sent, Price));
        (await SumAsync(app, Purpose.Orders)).ShouldBe(-Price);
        (await SumAsync(app, Purpose.OnTheWay)).ShouldBe(Price - 100);
    }

    [Fact]
    public async Task Too_little_money_pays_nothing_and_goes_back()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        await app.PlayAsync(await PayAsync(customer, order), PretendDeed.PayLess);

        (await LookAsync(app, customer, order)).State.ShouldBe(ChargeState.Open);
        await app.SendMoneyAsync();

        (await RefundAsync(app)).ShouldBe((RefundCause.WrongAmount, RefundState.Sent, Price - 1));
        (await SumAsync(app, Purpose.Orders)).ShouldBe(0);
    }

    [Fact]
    public async Task An_order_nobody_paid_ends_and_late_money_goes_back()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        var started = await PayAsync(customer, order);

        app.Clock.Move(TimeSpan.FromHours(1));
        await app.AskCompanyAsync();
        await app.AskCompanyAsync();

        app.Heard!.Of<ChargeRefused>().ShouldHaveSingleItem().OrderId.ShouldBe(order);
        (await customer.SeeAsync<ChargeView>(Path(order))).State.ShouldBe(ChargeState.Expired);
        (await customer.TryAsync("/charges/pay", new PayCharge("trip", order, "bkash"))).ShouldBe([ChargeErrorCodes.Closed]);

        app.Clock.Move(TimeSpan.FromHours(3));
        await app.AskCompanyAsync();
        await app.PlayAsync(started, PretendDeed.Pay);
        using var company = app.CreateClient();
        await company.PostAsync($"/notices/{started.Page!.Segments[^1]}", null, Token);
        app.Clock.Move(TimeSpan.FromSeconds(2));
        await app.AskCompanyAsync();
        await app.SendMoneyAsync();

        (await RefundAsync(app)).ShouldBe((RefundCause.PaidLate, RefundState.Sent, Price));
        app.Heard.Of<ChargeSettled>().ShouldBeEmpty();
    }

    [Fact]
    public async Task Money_goes_back_when_the_order_no_longer_wants_it()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        await app.PlayAsync(await PayAsync(customer, order), PretendDeed.Pay);
        await LookAsync(app, customer, order);
        var withdrawn = new ChargeWithdrawn("trip", order, app.Payer);

        await app.HearAsync<ChargeWithdrawnConsumer, ChargeWithdrawn>(withdrawn);
        await app.HearAsync<ChargeWithdrawnConsumer, ChargeWithdrawn>(withdrawn);
        await app.HearAsync<ChargeWithdrawnConsumer, ChargeWithdrawn>(withdrawn with { OrderId = Guid.NewGuid() });
        await app.SendMoneyAsync();

        (await RefundAsync(app)).ShouldBe((RefundCause.Withdrawn, RefundState.Sent, Price));
        (await SumAsync(app, Purpose.Orders)).ShouldBe(0);
        (await customer.SeeAsync<ChargeView>(Path(order))).State.ShouldBe(ChargeState.Withdrawn);
    }

    [Fact]
    public async Task A_package_goes_to_our_sales()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app, "pass");
        using var _ = customer;
        await app.PlayAsync(await PayAsync(customer, order, kind: "pass"), PretendDeed.Pay);
        await LookAsync(app, customer, order, "pass");

        (await SumAsync(app, Purpose.Sales)).ShouldBe(-Price);
    }

    [Fact]
    public async Task The_same_wish_twice_opens_one_charge_and_an_unknown_kind_none()
    {
        await using var app = await StartAsync();
        var wanted = new ChargeWanted("trip", Guid.NewGuid(), Guid.NewGuid(), Price, app.Clock.GetUtcNow().AddHours(1));

        await app.HearAsync<ChargeWantedConsumer, ChargeWanted>(wanted);
        await app.HearAsync<ChargeWantedConsumer, ChargeWanted>(wanted with { Paisa = 1 });
        await app.HearAsync<ChargeWantedConsumer, ChargeWanted>(wanted with { PayerId = Guid.NewGuid() });
        await Should.ThrowAsync<ArgumentException>(() => app.HearAsync<ChargeWantedConsumer, ChargeWanted>(wanted with { Kind = "boat" }));
        await Should.ThrowAsync<ArgumentException>(() =>
            app.HearAsync<ChargeWantedConsumer, ChargeWanted>(wanted with { OrderId = Guid.NewGuid(), Paisa = 0 }));

        var charges = await app.UseAsync(services =>
            services.GetRequiredService<PaymentsContext>().Set<Charge>().AsNoTracking().ToListAsync(Token));
        charges.Select(charge => charge.Paisa).ShouldBe([Price, Price]);
    }

    [Fact]
    public async Task Nobody_sees_or_pays_the_order_of_somebody_else()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        using var other = app.SignIn();
        using var guest = app.CreateClient();

        (await other.TrySeeAsync(Path(order))).ShouldBe([ChargeErrorCodes.Unknown]);
        (await other.TryAsync("/charges/pay", new PayCharge("trip", order, "bkash"))).ShouldBe([ChargeErrorCodes.Unknown]);
        (await other.TryAsync($"{Path(order)}/look", new { })).ShouldBe([ChargeErrorCodes.Unknown]);
        (await guest.GetAsync(Path(order), Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_way_that_is_switched_off_or_missing_can_not_be_used()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        await app.SetAsync(PaymentsSettings.WaysOn, "nagad");

        (await customer.SeeAsync<ChargeView>(Path(order))).Ways.Select(way => way.Key).ShouldBe(["nagad"]);
        (await customer.TryAsync("/charges/pay", new PayCharge("trip", order, "bkash"))).ShouldBe([ChargeErrorCodes.WayOff]);
        (await customer.TryAsync("/charges/pay", new PayCharge("trip", order, "gold"))).ShouldBe([ChargeErrorCodes.WayOff]);
        (await customer.TryAsync("/charges/pay", new PayCharge(null, order, null)))
            .ShouldBe([RequestErrorCodes.Required, RequestErrorCodes.Required]);
    }

    [Fact]
    public async Task Without_a_company_account_only_cash_works()
    {
        await using var app = new PaymentsApp(containers);
        var (customer, order) = await WantAsync(app);
        using var _ = customer;

        (await customer.SeeAsync<ChargeView>(Path(order))).Ways.ShouldBeEmpty();
        (await customer.TryAsync("/charges/pay", new PayCharge("trip", order, "bkash"))).ShouldBe([ChargeErrorCodes.WayOff]);
    }

    [Fact]
    public async Task Tries_have_a_limit()
    {
        await using var app = await StartAsync();
        var (customer, order) = await WantAsync(app);
        using var _ = customer;
        await app.SetAsync(PaymentsSettings.MostTries, "2");
        await PayAsync(customer, order);
        await PayAsync(customer, order, "card");

        (await customer.TryAsync("/charges/pay", new PayCharge("trip", order, "card"))).ShouldBe([ChargeErrorCodes.TooManyTries]);
    }

    private static string Path(Guid order, string kind = "trip") => $"/charges/{kind}/{order}";

    private static Task<ChargeView> PayAsync(HttpClient customer, Guid order, string way = "bkash", string kind = "trip") =>
        customer.DoAsync<ChargeView>("/charges/pay", new PayCharge(kind, order, way));

    private static Task<ChargeView> LookAsync(PaymentsApp app, HttpClient customer, Guid order, string kind = "trip")
    {
        app.Clock.Move(TimeSpan.FromSeconds(5));
        return customer.DoAsync<ChargeView>($"{Path(order, kind)}/look", new { });
    }

    private static Task<long> SumAsync(PaymentsApp app, Purpose purpose) => app.UseAsync(services =>
        services.GetRequiredService<IBookStore>().SumAsync(new Pot(purpose), Token));

    private static Task<(RefundCause Cause, RefundState State, long Paisa)> RefundAsync(PaymentsApp app) => app.UseAsync(async services =>
    {
        var refund = await services.GetRequiredService<PaymentsContext>().Set<Refund>().AsNoTracking().SingleAsync(Token);
        return (refund.Cause, refund.State, refund.Paisa);
    });

    private static async Task<(HttpClient Customer, Guid Order)> WantAsync(PaymentsApp app, string kind = "trip")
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
