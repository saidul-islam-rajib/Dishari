using Platform.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Application.Cards;
using Platform.Payments.Application.Charges;
using Platform.Payments.Domain.Cards;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Infrastructure.Cards;
using Platform.Payments.Infrastructure.Leaving;
using Platform.Payments.Infrastructure.Orders;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Payments.Infrastructure.Pretend;
using Platform.Payments.Tests.Running;

namespace Platform.Payments.Tests.Cards;

public sealed class SavedCardTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_card_is_saved_only_when_the_person_asks_for_it()
    {
        await using var app = await StartAsync();
        using var customer = Customer(app);

        await PayAsync(app, customer, keeps: false);
        (await customer.SeeAsync<CardView[]>("/cards")).ShouldBeEmpty();

        await PayAsync(app, customer, keeps: true);
        var card = (await customer.SeeAsync<CardView[]>("/cards")).ShouldHaveSingleItem();
        (card.Way, card.LastDigits).ShouldBe(("card", "4242"));
    }

    [Fact]
    public async Task A_refused_payment_saves_no_card()
    {
        await using var app = await StartAsync();
        using var customer = Customer(app);

        await PayAsync(app, customer, keeps: true, PretendDeed.Refuse);

        (await customer.SeeAsync<CardView[]>("/cards")).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_saved_card_pays_without_the_page_of_the_company()
    {
        await using var app = await StartAsync();
        using var customer = Customer(app);
        await PayAsync(app, customer, keeps: true);
        var card = (await customer.SeeAsync<CardView[]>("/cards"))[0];

        var order = await WantAsync(app);
        var started = await customer.DoAsync<ChargeView>("/charges/pay", new PayCharge("trip", order, "card") { SavedCard = card.Id });
        started.Page.ShouldBeNull();

        (await LookAsync(app, customer, order)).State.ShouldBe(ChargeState.Paid);
        (await customer.SeeAsync<CardView[]>("/cards")).Length.ShouldBe(1);
    }

    [Fact]
    public async Task A_removed_card_pays_nothing_and_the_company_forgets_it_too()
    {
        await using var app = await StartAsync();
        using var customer = Customer(app);
        await PayAsync(app, customer, keeps: true);
        var card = (await customer.SeeAsync<CardView[]>("/cards"))[0];
        var order = await WantAsync(app);

        (await customer.DoAsync<CardView[]>("/cards/remove", new RemoveCard(card.Id))).ShouldBeEmpty();
        (await customer.TryAsync("/cards/remove", new RemoveCard(card.Id))).ShouldBe([CardErrorCodes.Unknown]);
        (await customer.TryAsync("/charges/pay", new PayCharge("trip", order, "card") { SavedCard = card.Id })).ShouldBe([CardErrorCodes.Unknown]);

        (await CountAsync(app)).ShouldBe((1, 1));
        await ForgetAsync(app);
        (await CountAsync(app)).ShouldBe((0, 0));
    }

    [Fact]
    public async Task Nobody_pays_with_or_removes_the_card_of_somebody_else()
    {
        await using var app = await StartAsync();
        using var customer = Customer(app);
        await PayAsync(app, customer, keeps: true);
        var card = (await customer.SeeAsync<CardView[]>("/cards"))[0];
        using var other = Customer(app);
        var order = await WantAsync(app);

        (await other.SeeAsync<CardView[]>("/cards")).ShouldBeEmpty();
        (await other.TryAsync("/cards/remove", new RemoveCard(card.Id))).ShouldBe([CardErrorCodes.Unknown]);
        (await other.TryAsync("/charges/pay", new PayCharge("trip", order, "card") { SavedCard = card.Id })).ShouldBe([CardErrorCodes.Unknown]);
        (await customer.SeeAsync<CardView[]>("/cards")).Length.ShouldBe(1);
    }

    [Fact]
    public async Task Only_cards_can_be_saved()
    {
        await using var app = await StartAsync();
        using var customer = Customer(app);
        var order = await WantAsync(app);

        (await customer.TryAsync("/charges/pay", new PayCharge("trip", order, "bkash") { KeepsCard = true })).ShouldBe([CardErrorCodes.CanNotBeSaved]);
        (await customer.TryAsync("/charges/pay", new PayCharge("trip", order, "bkash") { SavedCard = Guid.NewGuid() }))
            .ShouldBe([CardErrorCodes.CanNotBeSaved]);
    }

    [Fact]
    public async Task A_closed_account_leaves_no_card()
    {
        await using var app = await StartAsync();
        using var customer = Customer(app);
        await PayAsync(app, customer, keeps: true);

        await app.HearAsync<LeavingConsumer, AccountDeleted>(new AccountDeleted(app.Payer, app.Clock.GetUtcNow()));
        await ForgetAsync(app);

        (await CountAsync(app)).ShouldBe((0, 0));
    }

    [Fact]
    public async Task The_code_of_the_company_can_not_be_read_in_our_tables()
    {
        await using var app = await StartAsync();
        using var customer = Customer(app);
        await PayAsync(app, customer, keeps: true);
        await using var connection = new NpgsqlConnection(app.Database);
        await connection.OpenAsync(Token);
        await using var command = new NpgsqlCommand(
            """
            select count(*) from saved_cards card, pretend_payments payment
            where payment.card_code is not null
            and position(convert_to(payment.card_code, 'UTF8') in card.code_content) > 0
            """,
            connection);

        (await command.ExecuteScalarAsync(Token)).ShouldBe(0L);
    }

    private static HttpClient Customer(PaymentsApp app)
    {
        var customer = app.CreateClient();
        app.Payer = app.SignedIn.Add(customer);
        return customer;
    }

    private static async Task<Guid> WantAsync(PaymentsApp app)
    {
        var order = Guid.NewGuid();
        await app.HearAsync<ChargeWantedConsumer, ChargeWanted>(
            new ChargeWanted("trip", order, app.Payer, 12_000, app.Clock.GetUtcNow().AddMinutes(30)));
        return order;
    }

    private static async Task PayAsync(PaymentsApp app, HttpClient customer, bool keeps, PretendDeed deed = PretendDeed.Pay)
    {
        var order = await WantAsync(app);
        await app.PlayAsync(
            await customer.DoAsync<ChargeView>("/charges/pay", new PayCharge("trip", order, "card") { KeepsCard = keeps }), deed);
        await LookAsync(app, customer, order);
    }

    private static Task<ChargeView> LookAsync(PaymentsApp app, HttpClient customer, Guid order)
    {
        app.Clock.Move(TimeSpan.FromSeconds(5));
        return customer.DoAsync<ChargeView>($"/charges/trip/{order}/look", new { });
    }

    private static Task ForgetAsync(PaymentsApp app) =>
        app.Services.GetServices<IHostedService>().OfType<CardWatch>().Single().RunOnceAsync(Token);

    private static Task<(int Ours, int Theirs)> CountAsync(PaymentsApp app) => app.UseAsync(async services =>
    {
        var context = services.GetRequiredService<PaymentsContext>();
        return (await context.Set<SavedCard>().CountAsync(Token),
            await context.Set<PretendPayment>().CountAsync(payment => payment.CardCode != null, Token));
    });

    private async Task<PaymentsApp> StartAsync()
    {
        var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        await app.OpenCompanyAsync();
        return app;
    }
}
