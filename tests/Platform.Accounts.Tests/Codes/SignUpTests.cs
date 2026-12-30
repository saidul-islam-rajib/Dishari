using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Phones;
using Platform.Accounts.Tests.Running;
using Platform.Testing;

namespace Platform.Accounts.Tests.Codes;

public sealed class SignUpTests(AccountsApp app) : IClassFixture<AccountsApp>
{
    private const int HourlyCodes = 5;
    private const int Askers = 30;

    private static readonly TimeSpan _lifetime = TimeSpan.FromMinutes(5);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_confirmed_number_opens_one_account_and_signs_in_later()
    {
        var number = Guest.NewNumber();
        var guest = await Guest.CreateAsync(app);
        var otherPhone = await Guest.CreateAsync(app);

        var first = await (await guest.SignUpAsync(number)).ReadTokensAsync();
        var again = await (await otherPhone.SignUpAsync(number[4..], " salma ")).ReadTokensAsync();

        again.Account.ShouldBe(first.Account);
        again.Session.ShouldNotBe(first.Session);
    }

    [Fact]
    public async Task A_database_copy_shows_neither_the_number_nor_the_code()
    {
        var number = Guest.NewNumber();
        var guest = await Guest.CreateAsync(app);
        var request = await guest.RequestAsync(number);
        var code = await guest.ReadCodeAsync(request);
        (await guest.ConfirmAsync(request, code)).EnsureSuccessStatusCode();

        var rows = await app.ReadAsync(async context => string.Concat(
            [
                .. await context.Database.SqlQuery<string>($"select to_jsonb(accounts)::text as \"Value\" from accounts").ToListAsync(Token),
                .. await context.Database.SqlQuery<string>($"select to_jsonb(code_requests)::text as \"Value\" from code_requests").ToListAsync(Token),
            ]));

        rows.ShouldContain(request.ToString());
        rows.ShouldNotContain(number[4..]);
        rows.ShouldNotContain(Convert.ToHexStringLower(Encoding.UTF8.GetBytes(number[4..])));
        rows.ShouldNotContain(Convert.ToHexStringLower(Encoding.UTF8.GetBytes(code)));
    }

    [Fact]
    public async Task Wrong_codes_run_out_and_then_the_right_one_fails_too()
    {
        var guest = await Guest.CreateAsync(app);
        var request = await guest.RequestAsync(Guest.NewNumber());
        var code = await guest.ReadCodeAsync(request);

        foreach (var expected in new[] { "wrong", "wrong", "wrong", "wrong", "too_many_tries", "too_many_tries" })
        {
            (await (await guest.ConfirmAsync(request, "none")).ReadCodesAsync()).ShouldBe([$"codes.{expected}"]);
        }

        (await guest.ConfirmAsync(request, code)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task A_code_works_once()
    {
        var guest = await Guest.CreateAsync(app);
        var request = await guest.RequestAsync(Guest.NewNumber());
        var code = await guest.ReadCodeAsync(request);

        (await guest.ConfirmAsync(request, code)).EnsureSuccessStatusCode();

        (await (await guest.ConfirmAsync(request, code)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.Used]);
    }

    [Fact]
    public async Task An_old_code_is_refused()
    {
        var guest = await Guest.CreateAsync(app);
        var request = await guest.RequestAsync(Guest.NewNumber());
        var code = await guest.ReadCodeAsync(request);
        app.Clock.Move(_lifetime);

        (await (await guest.ConfirmAsync(request, code)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.Expired]);
    }

    [Fact]
    public async Task A_missing_name_does_not_waste_the_code()
    {
        var guest = await Guest.CreateAsync(app);
        var request = await guest.RequestAsync(Guest.NewNumber());
        var code = await guest.ReadCodeAsync(request);

        (await (await guest.ConfirmAsync(request, code, " ")).ReadCodesAsync()).ShouldBe([AccountErrorCodes.NameNeeded]);

        (await guest.ConfirmAsync(request, $" {code[..3]} {code[3..]} ")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Local_digits_are_accepted_in_a_code()
    {
        var guest = await Guest.CreateAsync(app);
        var request = await guest.RequestAsync(Guest.NewNumber());
        var code = string.Concat((await guest.ReadCodeAsync(request)).Select(digit => "০১২৩৪৫৬৭৮৯"[digit - '0']));

        (await guest.ConfirmAsync(request, code)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Another_phone_cannot_use_the_request()
    {
        var guest = await Guest.CreateAsync(app);
        var thief = await Guest.CreateAsync(app);
        var request = await guest.RequestAsync(Guest.NewNumber());
        var code = await guest.ReadCodeAsync(request);

        (await (await thief.ConfirmAsync(request, code)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.UnknownRequest]);
        (await (await guest.ConfirmAsync(Guid.Empty, code)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.UnknownRequest]);
    }

    [Fact]
    public async Task An_unknown_phone_cannot_ask_for_a_code()
    {
        var guest = await Guest.CreateAsync(app);

        foreach (var phone in new[]
        {
            null,
            new PhoneProof(Guid.Empty, guest.Phone.Secret),
            new PhoneProof(Guid.NewGuid(), guest.Phone.Secret),
            guest.Phone with { Secret = null },
            guest.Phone with { Secret = "other" },
        })
        {
            var response = await new Guest(app, guest.Client, phone!).AskAsync(Guest.NewNumber());
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            (await response.ReadCodesAsync()).ShouldBe([PhoneErrorCodes.NotRecognised]);
        }
    }

    [Fact]
    public async Task Codes_are_limited_for_one_number_and_for_one_phone()
    {
        var number = Guest.NewNumber();
        var guest = await Guest.CreateAsync(app);
        var other = await Guest.CreateAsync(app);

        for (var count = 0; count < HourlyCodes; count++)
        {
            (await guest.AskAsync(number)).EnsureSuccessStatusCode();
        }

        (await guest.AskAsync(Guest.NewNumber())).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await (await other.AskAsync(number)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.TooManyRequests]);
        (await other.AskAsync(Guest.NewNumber())).EnsureSuccessStatusCode();
        app.Clock.Move(TimeSpan.FromHours(1));
        (await guest.AskAsync(number)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task More_people_than_database_connections_can_ask_for_a_code_at_the_same_moment()
    {
        var number = Guest.NewNumber();
        var guest = await Guest.CreateAsync(app);

        var answers = await Task.WhenAll(Enumerable.Range(0, Askers).Select(_ => guest.AskAsync(number)));

        answers.Count(answer => answer.IsSuccessStatusCode).ShouldBe(HourlyCodes);
        answers.Count(answer => answer.StatusCode == HttpStatusCode.TooManyRequests).ShouldBe(Askers - HourlyCodes);
    }

    [Fact]
    public async Task Codes_sent_again_count_for_the_number_too()
    {
        var number = Guest.NewNumber();
        var guest = await Guest.CreateAsync(app);
        var other = await Guest.CreateAsync(app);
        var request = await guest.RequestAsync(number);

        for (var sent = 1; sent < HourlyCodes; sent++)
        {
            app.Clock.Move(TimeSpan.FromMinutes(1));
            (await guest.ResendAsync(request)).EnsureSuccessStatusCode();
        }

        app.Clock.Move(TimeSpan.FromMinutes(1));
        (await (await guest.ResendAsync(request)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.TooManyRequests]);
        (await (await other.AskAsync(number)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.TooManyRequests]);
        (await other.AskAsync(Guest.NewNumber())).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Two_sign_ups_together_open_one_account()
    {
        var number = Guest.NewNumber();
        var guests = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Guest.CreateAsync(app)));
        var requests = await Task.WhenAll(guests.Select(async guest =>
        {
            var request = await guest.RequestAsync(number);
            return (Guest: guest, Request: request, Code: await guest.ReadCodeAsync(request));
        }));

        var responses = await Task.WhenAll(
            requests.Select(entry => entry.Guest.ConfirmAsync(entry.Request, entry.Code)));

        var accounts = new List<Guid>();
        for (var index = 0; index < responses.Length; index++)
        {
            var (guest, request, code) = requests[index];
            var response = responses[index].StatusCode == HttpStatusCode.Conflict
                ? await guest.ConfirmAsync(request, code)
                : responses[index];
            accounts.Add((await response.ReadTokensAsync()).Account);
        }

        accounts.Distinct().ShouldHaveSingleItem();
    }
}
