using System.Text;
using Microsoft.EntityFrameworkCore;
using Platform.Accounts.Application;
using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Tests.Running;
using Platform.Testing;

namespace Platform.Accounts.Tests.Codes;

public sealed class EmailSignUpTests(AccountsApp app) : IClassFixture<AccountsApp>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_confirmed_email_opens_one_account_and_signs_in_later()
    {
        var email = Guest.NewEmail();
        var guest = await Guest.CreateAsync(app);
        var otherPhone = await Guest.CreateAsync(app);

        var first = await (await guest.SignUpByEmailAsync(email)).ReadTokensAsync();
        var again = await (await otherPhone.SignUpByEmailAsync(email.ToUpperInvariant(), " salma ")).ReadTokensAsync();

        again.Account.ShouldBe(first.Account);
        using var client = again.Use(app);
        (await (await client.GetAsync("/account", Token)).ReadAsync<OwnAccount>())
            .ShouldBe(new OwnAccount(first.Account, "Salma", Number: null, email, false));
    }

    [Fact]
    public async Task A_new_phone_needs_the_name_on_the_account()
    {
        var email = Guest.NewEmail();
        (await (await Guest.CreateAsync(app)).SignUpByEmailAsync(email)).EnsureSuccessStatusCode();

        var response = await (await Guest.CreateAsync(app)).SignUpByEmailAsync(email, "Nila");

        (await response.ReadCodesAsync()).ShouldBe([AccountErrorCodes.ConfirmOwner]);
    }

    [Fact]
    public async Task Somebody_who_now_has_the_address_gets_a_fresh_account()
    {
        var email = Guest.NewEmail();
        var old = await (await (await Guest.CreateAsync(app)).SignUpByEmailAsync(email)).ReadTokensAsync();

        var fresh = await (await (await Guest.CreateAsync(app)).SignUpByEmailAsync(email, "Nila", notMine: true)).ReadTokensAsync();

        fresh.Account.ShouldNotBe(old.Account);
        var kept = await app.ReadAsync(context =>
            context.Accounts.AsNoTracking().SingleAsync(account => account.Id == new AccountId(old.Account), Token));
        kept.EmailIndex.ShouldBeNull();
        kept.EmailContent.ShouldBeNull();
        using var client = old.Use(app);
        (await client.GetAsync("/account", Token)).IsSuccessStatusCode.ShouldBeFalse();
    }

    [Fact]
    public async Task Two_email_sign_ups_together_open_one_account()
    {
        var email = Guest.NewEmail();
        var guests = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Guest.CreateAsync(app)));

        await Task.WhenAll(guests.Select(guest => guest.SignUpByEmailAsync(email)));

        var again = await (await guests[0].SignUpByEmailAsync(email)).ReadTokensAsync();
        var accounts = await app.ReadAsync(context => context.Accounts.AsNoTracking()
            .Where(account => account.EmailIndex != null)
            .Select(account => new { account.Id, account.EmailIndex })
            .ToListAsync(Token));
        var own = accounts.Single(account => account.Id == new AccountId(again.Account)).EmailIndex!;
        accounts.Count(account => account.EmailIndex!.AsSpan().SequenceEqual(own)).ShouldBe(1);
    }

    [Fact]
    public async Task A_database_copy_does_not_show_the_address()
    {
        var email = Guest.NewEmail();
        var tokens = await (await (await Guest.CreateAsync(app)).SignUpByEmailAsync(email)).ReadTokensAsync();

        var rows = await app.ReadAsync(async context => string.Concat(
            [
                .. await context.Database.SqlQuery<string>($"select to_jsonb(accounts)::text as \"Value\" from accounts").ToListAsync(Token),
                .. await context.Database.SqlQuery<string>($"select to_jsonb(code_requests)::text as \"Value\" from code_requests").ToListAsync(Token),
            ]));

        rows.ShouldContain(tokens.Account.ToString());
        rows.ShouldNotContain(email);
        rows.ShouldNotContain(Convert.ToHexStringLower(Encoding.UTF8.GetBytes(email)));
    }

    [Theory]
    [InlineData(SignUpContact.Number, AccountErrorCodes.NumberOnly)]
    [InlineData(SignUpContact.Email, AccountErrorCodes.EmailOnly)]
    public async Task Admins_close_one_way_for_new_accounts_only(SignUpContact open, string code)
    {
        Func<Guest, string, Task<HttpResponseMessage>> closed = open == SignUpContact.Number
            ? (guest, contact) => guest.SignUpByEmailAsync(contact)
            : (guest, contact) => guest.SignUpAsync(contact);
        Func<string> create = open == SignUpContact.Number ? Guest.NewEmail : Guest.NewNumber;
        var known = create();
        var member = await Guest.CreateAsync(app);
        (await closed(member, known)).EnsureSuccessStatusCode();
        await app.ChangeSettingAsync(AccountSettings.SignUpWith, open.ToString());

        try
        {
            (await (await closed(await Guest.CreateAsync(app), create())).ReadCodesAsync()).ShouldBe([code]);
            (await closed(member, known)).EnsureSuccessStatusCode();
        }
        finally
        {
            await app.ChangeSettingAsync(AccountSettings.SignUpWith, nameof(SignUpContact.Either));
        }
    }

    [Fact]
    public async Task An_email_code_does_not_change_the_number()
    {
        var person = await app.SignUpAsync();
        var request = (await (await person.Guest.AskByEmailAsync(Guest.NewEmail())).ReadAsync<CodeRequestView>()).RequestId;

        var response = await person.Client.SendAsync(
            HttpMethod.Put, "/account/number", new ChangeNumber(person.Guest.Phone, request, await person.Guest.ReadCodeAsync(request)));

        (await response.ReadCodesAsync()).ShouldBe([CodeErrorCodes.UnknownRequest]);
    }
}
