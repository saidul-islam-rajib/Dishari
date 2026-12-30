using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Platform.Application;
using Platform.Payments.Application;
using Platform.Payments.Application.Access;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Company;
using Platform.Payments.Contracts.Events;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Company;
using Platform.Payments.Domain.Transfers;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Payments.Infrastructure.Transfers;
using Platform.Payments.Tests.Running;
using Platform.Testing;

namespace Platform.Payments.Tests.Company;

public sealed class CompanyAccountTests(Containers containers)
{
    internal const string Path = "/admin/company";
    private const string GoodNumber = "1234567891";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_account_works_after_a_second_person_and_a_test_payment()
    {
        await using var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        using var first = Team(app);
        using var second = Team(app);

        var asked = await first.DoAsync<CompanyRoom>(Path, Ask(GoodNumber));
        (asked.IsReady, asked.HasPaymentCompany).ShouldBe((false, true));
        var row = asked.Accounts.ShouldHaveSingleItem();
        (row.State, row.Holder, row.Bank, row.Branch, row.LastDigits)
            .ShouldBe((CompanyAccountState.Asked, "Team Sober", "Test Bank", "Dhanmondi", "7891"));

        var approved = await second.DoAsync<CompanyRoom>($"{Path}/approve", new ApproveCompanyAccount(row.Id));
        approved.Accounts[0].State.ShouldBe(CompanyAccountState.Testing);
        app.Heard.Of<CompanyAccountChanged>().ShouldBeEmpty();

        await app.SendMoneyAsync();

        var ready = await first.SeeAsync<CompanyRoom>(Path);
        (ready.IsReady, ready.Accounts[0].State).ShouldBe((true, CompanyAccountState.InUse));
        app.Heard.Of<CompanyAccountChanged>().ShouldHaveSingleItem().IsReady.ShouldBeTrue();
        (await SumAsync(app, Purpose.Company)).ShouldBe(100);
        (await SumAsync(app, Purpose.OnTheWay)).ShouldBe(-100);
    }

    [Fact]
    public async Task Nobody_approves_what_they_asked_for()
    {
        await using var app = new PaymentsApp(containers);
        using var first = Team(app);
        var id = (await first.DoAsync<CompanyRoom>(Path, Ask(GoodNumber))).Accounts[0].Id;

        (await first.TryAsync($"{Path}/approve", new ApproveCompanyAccount(id))).ShouldBe([CompanyErrorCodes.SecondPersonNeeded]);
        (await first.DoAsync<CompanyRoom>($"{Path}/refuse", new RefuseCompanyAccount(id, "Typed it wrong")))
            .Accounts[0].State.ShouldBe(CompanyAccountState.Refused);
        (await first.TryAsync($"{Path}/refuse", new RefuseCompanyAccount(id, "Again"))).ShouldBe([CompanyErrorCodes.AlreadyDecided]);
        (await first.TryAsync($"{Path}/approve", new ApproveCompanyAccount(Guid.NewGuid()))).ShouldBe([CompanyErrorCodes.UnknownAccount]);
    }

    [Fact]
    public async Task Two_people_who_approve_together_send_one_test_payment()
    {
        await using var app = new PaymentsApp(containers);
        using var first = Team(app);
        using var second = Team(app);
        using var third = Team(app);
        var id = (await first.DoAsync<CompanyRoom>(Path, Ask(GoodNumber))).Accounts[0].Id;

        var answers = await Task.WhenAll(
            second.TryAsync($"{Path}/approve", new ApproveCompanyAccount(id)),
            third.TryAsync($"{Path}/approve", new ApproveCompanyAccount(id)));

        answers.Count(codes => codes.Length == 0).ShouldBe(1);
        answers.Single(codes => codes.Length > 0).ShouldBe([CompanyErrorCodes.AlreadyDecided]);
        (await app.UseAsync(services => services.GetRequiredService<PaymentsContext>().Set<Transfer>().CountAsync(Token))).ShouldBe(1);
    }

    [Fact]
    public async Task A_refused_test_leaves_the_old_account_in_use()
    {
        await using var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        using var first = Team(app);
        using var second = Team(app);
        await app.OpenCompanyAsync(first, second);

        await app.OpenCompanyAsync(second, first, "1234560000");

        var room = await first.SeeAsync<CompanyRoom>(Path);
        room.IsReady.ShouldBeTrue();
        room.Accounts.Select(account => account.State).ShouldBe([CompanyAccountState.Failed, CompanyAccountState.InUse]);
        app.Heard.Of<CompanyAccountChanged>().Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_new_account_takes_the_place_of_the_old_one_after_its_test()
    {
        await using var app = new PaymentsApp(containers);
        using var first = Team(app);
        using var second = Team(app);
        await app.OpenCompanyAsync(first, second);

        await app.OpenCompanyAsync(second, first, "7654321987");

        (await first.SeeAsync<CompanyRoom>(Path)).Accounts.Select(account => (account.State, account.LastDigits))
            .ShouldBe([(CompanyAccountState.InUse, "1987"), (CompanyAccountState.Old, "7891")]);
    }

    [Fact]
    public async Task Only_one_account_waits_at_a_time()
    {
        await using var app = new PaymentsApp(containers);
        using var first = Team(app);
        await first.DoAsync<CompanyRoom>(Path, Ask(GoodNumber));

        (await first.TryAsync(Path, Ask("22222222"))).ShouldBe([CompanyErrorCodes.AlreadyAsked]);
    }

    [Theory]
    [InlineData("12345", RequestErrorCodes.WrongFormat)]
    [InlineData("12345678901234567890123", RequestErrorCodes.WrongFormat)]
    [InlineData("12ab567890", RequestErrorCodes.WrongFormat)]
    [InlineData(null, RequestErrorCodes.WrongFormat)]
    public async Task A_wrong_number_is_refused(string? number, string code)
    {
        await using var app = new PaymentsApp(containers);
        using var first = Team(app);

        (await first.TryAsync(Path, Ask(number))).ShouldBe([code]);
        (await first.TryAsync(Path, Ask(GoodNumber) with { Holder = " " })).ShouldBe([RequestErrorCodes.Required]);
        (await first.TryAsync(Path, Ask(GoodNumber) with { Reason = null })).ShouldBe([RequestErrorCodes.Required]);
    }

    [Fact]
    public async Task The_full_number_is_never_shown_or_kept_in_plain_text()
    {
        await using var app = new PaymentsApp(containers);
        using var first = Team(app);
        using var second = Team(app);
        await app.OpenCompanyAsync(first, second);

        (await first.GetStringAsync(Path, Token)).ShouldNotContain(GoodNumber);
        await using var connection = new NpgsqlConnection(app.Database);
        await connection.OpenAsync(Token);

        foreach (var table in new[] { "company_accounts", "transfers" })
        {
            await using var command = new NpgsqlCommand($"select string_agg(t::text, ' ') from {table} t", connection);
            var text = (string)(await command.ExecuteScalarAsync(Token))!;
            text.ShouldNotContain(GoodNumber);
            text.ShouldNotContain(Convert.ToHexStringLower(System.Text.Encoding.UTF8.GetBytes(GoodNumber)));
        }
    }

    [Fact]
    public async Task Without_a_payment_company_nothing_can_be_approved()
    {
        await using var app = new PaymentsApp(containers) { HasCompany = false };
        using var first = Team(app);
        using var second = Team(app);
        var room = await first.DoAsync<CompanyRoom>(Path, Ask(GoodNumber));

        (await second.TryAsync($"{Path}/approve", new ApproveCompanyAccount(room.Accounts[0].Id))).ShouldBe([CompanyErrorCodes.Closed]);
        room.HasPaymentCompany.ShouldBeFalse();
        await app.SendMoneyAsync();
    }

    [Fact]
    public async Task Without_the_right_nobody_sees_or_changes_it()
    {
        await using var app = new PaymentsApp(containers);
        using var viewer = app.SignIn(Permissions.ViewMoney);
        using var customer = app.SignIn();
        using var guest = app.CreateClient();

        await viewer.SeeAsync<CompanyRoom>(Path);
        (await viewer.TryAsync(Path, Ask(GoodNumber))).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await customer.TrySeeAsync(Path)).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await guest.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("1234569999")]
    [InlineData("1234568888")]
    public async Task A_silent_company_is_asked_again_and_the_money_is_sent_once(string number)
    {
        await using var app = new PaymentsApp(containers);
        using var first = Team(app);
        using var second = Team(app);
        await app.OpenCompanyAsync(first, second, number);

        for (var round = 0; round < 3; round++)
        {
            app.Clock.Move(TimeSpan.FromHours(1));
            await app.SendMoneyAsync();
        }

        (await first.SeeAsync<CompanyRoom>(Path)).Accounts[0].State.ShouldBe(CompanyAccountState.Testing);
        var transfer = await app.UseAsync(services =>
            services.GetRequiredService<PaymentsContext>().Set<Transfer>().AsNoTracking().SingleAsync(Token));
        (transfer.State, transfer.Tries).ShouldBe((TransferState.Sending, 4));
    }

    internal static HttpClient Team(PaymentsApp app) => app.SignIn(Permissions.ViewMoney, Permissions.ChangeCompany);

    internal static AskCompanyAccount Ask(string? number) => new("Team Sober", "Test Bank", "Dhanmondi", number, "First account");

    private static Task<long> SumAsync(PaymentsApp app, Purpose purpose) => app.UseAsync(services =>
        services.GetRequiredService<IBookStore>().SumAsync(new Pot(purpose), Token));
}
