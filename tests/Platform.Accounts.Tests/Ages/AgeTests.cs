using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Application.Ages;
using Platform.Accounts.Application.PersonalParts;
using Platform.Accounts.Application.Recoveries;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Ages;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Infrastructure.Cleaning;
using Platform.Accounts.Infrastructure.Messages;
using Platform.Accounts.Tests.Running;
using Platform.Domain;
using Platform.Testing;

namespace Platform.Accounts.Tests.Ages;

public sealed class AgeTests(AccountsApp app, Containers containers) : IClassFixture<AccountsApp>
{
    private const string AgePath = "/account/age";
    private const string ChildrenPath = "/account/children";
    private const int AdultYears = 18;

    private static readonly TimeZoneInfo _dhaka = TimeZoneInfo.FindSystemTimeZoneById("Asia/Dhaka");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("2010-05-06", "2028-05-06")]
    [InlineData("2008-02-29", "2026-03-01")]
    [InlineData("2002-02-28", "2020-02-28")]
    public void The_birthday_of_a_leap_day_comes_a_day_later(string birthDate, string adult) =>
        Birthday.After(ReadDate(birthDate), AdultYears).ShouldBe(ReadDate(adult));

    [Fact]
    public async Task A_person_is_an_adult_from_the_birthday_on()
    {
        var today = app.Clock.GetDate(_dhaka);
        var birthday = await app.SignUpAsync();
        var dayBefore = await app.SignUpAsync();

        (await ReadAsync(birthday)).ShouldBe(new AgeView(Stated: false, NeedsGuardian: false, null, null));
        (await StateAsync(birthday, today.AddYears(-AdultYears)))
            .ShouldBe(new AgeView(Stated: true, NeedsGuardian: false, null, null));

        var child = await StateAsync(dayBefore, today.AddYears(-AdultYears).AddDays(1));
        child.NeedsGuardian.ShouldBeTrue();
        child.AdultAt!.Value.ToOffset(TimeSpan.FromHours(6)).TimeOfDay.ShouldBe(TimeSpan.Zero);
        (await ReadAsync(dayBefore)).ShouldBe(child);
    }

    [Fact]
    public async Task Only_a_real_birth_date_is_taken_and_only_once()
    {
        var person = await app.SignUpAsync();
        var today = app.Clock.GetDate(_dhaka);

        foreach (var date in new[] { default, today, today.AddDays(1), today.AddYears(-120).AddDays(-1) })
        {
            (await (await SendAgeAsync(person, date)).ReadCodesAsync()).ShouldBe([AgeErrorCodes.WrongDate]);
        }

        await StateAsync(person, today.AddDays(-1));
        (await (await SendAgeAsync(person, today.AddYears(-30))).ReadCodesAsync()).ShouldBe([AgeErrorCodes.AlreadyStated]);
        using var guest = app.CreateClient();
        (await guest.GetAsync(AgePath, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task An_adult_leaves_no_birth_date_behind()
    {
        var person = await app.SignUpAsync();
        await StateAsync(person, new DateOnly(1990, 1, 1));

        (await FindAsync(person)).AdultAt.ShouldBeNull();
    }

    [Fact]
    public async Task Somebody_with_only_an_email_confirms_a_number_before_the_birth_date()
    {
        var person = await app.SignUpByEmailAsync();
        var birthDate = new DateOnly(1990, 1, 1);

        var refused = await SendAgeAsync(person, birthDate);
        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await refused.ReadCodesAsync()).ShouldBe([AgeErrorCodes.NumberNeeded]);

        var taken = await app.SignUpAsync();
        (await (await TryMoveAsync(person, taken.Number)).ReadCodesAsync()).ShouldBe([AccountErrorCodes.NumberInUse]);
        await MoveAsync(person, Guest.NewNumber());

        (await StateAsync(person, birthDate)).Stated.ShouldBeTrue();
    }

    [Fact]
    public async Task A_number_that_goes_to_somebody_else_is_noticed_and_can_be_replaced()
    {
        var person = await app.SignUpByEmailAsync();
        var number = Guest.NewNumber();
        await MoveAsync(person, number);
        await StateAsync(person, new DateOnly(1990, 1, 1));
        (await FindAsync(person)).HasNumber.ShouldBeTrue();

        (await (await Guest.CreateAsync(app)).SignUpAsync(number, "Nila", notMine: true)).EnsureSuccessStatusCode();
        var lost = await FindAsync(person);
        lost.HasNumber.ShouldBeFalse();

        var back = await (await person.Guest.SignUpByEmailAsync(person.Number)).ReadTokensAsync();
        back.Account.ShouldBe(person.Account);
        await MoveAsync(person with { Tokens = back, Client = back.Use(app) }, Guest.NewNumber());
        var again = await FindAsync(person);
        again.HasNumber.ShouldBeTrue();
        again.Version.ShouldBe(lost.Version + 1);
    }

    [Fact]
    public async Task A_guardian_agrees_with_a_code_and_can_take_it_back()
    {
        var guardian = await app.SignUpAsync();
        var child = await CreateChildAsync();

        var agreed = await (await AcceptAsync(child, guardian.Number)).ReadAsync<AgeView>();

        agreed.NeedsGuardian.ShouldBeFalse();
        agreed.GuardianAgreedAt.ShouldNotBeNull();
        (await ListAsync(guardian)).ShouldHaveSingleItem().AccountId.ShouldBe(child.Account);
        (await ListAsync(child)).ShouldBeEmpty();

        var stranger = await app.SignUpAsync();
        (await (await StopAsync(stranger, child)).ReadCodesAsync()).ShouldBe([AgeErrorCodes.UnknownChild]);
        (await (await StopAsync(child, child)).ReadCodesAsync()).ShouldBe([AgeErrorCodes.UnknownChild]);
        (await StopAsync(guardian, child)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await (await StopAsync(guardian, child)).ReadCodesAsync()).ShouldBe([AgeErrorCodes.UnknownChild]);

        (await ReadAsync(child)).NeedsGuardian.ShouldBeTrue();
        (await ListAsync(guardian)).ShouldBeEmpty();
        (await FindAsync(child)).Version.ShouldBe(3);
    }

    [Fact]
    public async Task The_guardian_is_told_what_the_code_is_for()
    {
        var number = Guest.NewNumber();
        var child = await CreateChildAsync();
        var request = await child.Guest.RequestAsync(number, CodePurpose.Guardian);
        var code = await child.Guest.ReadCodeAsync(request);
        var inbox = app.Services.GetRequiredService<PretendInbox>();

        (await Eventually.IsTrueAsync(
            () => Task.FromResult(inbox.Messages.Any(message => message.Address == number
                && message.Text.Contains("guardian", StringComparison.Ordinal)
                && message.Text.Contains(code, StringComparison.Ordinal))),
            Token)).ShouldBeTrue();
    }

    [Fact]
    public async Task A_code_for_a_guardian_opens_nothing_else_and_the_other_way_round()
    {
        var guardian = await app.SignUpAsync();
        var child = await CreateChildAsync();
        var forGuardian = await child.Guest.RequestAsync(guardian.Number, CodePurpose.Guardian);
        var forSignIn = await child.Guest.RequestAsync(guardian.Number);

        (await (await child.Guest.ConfirmAsync(forGuardian, await child.Guest.ReadCodeAsync(forGuardian)))
            .Content.ReadAsStringAsync(Token)).ShouldContain(CodeErrorCodes.UnknownRequest);
        (await (await AcceptAsync(child, forSignIn, await child.Guest.ReadCodeAsync(forSignIn))).ReadCodesAsync())
            .ShouldBe([CodeErrorCodes.UnknownRequest]);
        (await (await child.Guest.AskAsync(guardian.Number, purpose: (CodePurpose)9)).ReadCodesAsync())
            .ShouldNotBeEmpty();
        (await ReadAsync(child)).NeedsGuardian.ShouldBeTrue();
    }

    [Fact]
    public async Task A_wrong_code_and_an_unfit_guardian_are_refused()
    {
        var child = await CreateChildAsync();
        var otherChild = await CreateChildAsync();
        var request = await child.Guest.RequestAsync(Guest.NewNumber(), CodePurpose.Guardian);

        (await (await AcceptAsync(child, request, "0")).ReadCodesAsync()).ShouldBe([CodeErrorCodes.Wrong]);
        (await (await AcceptAsync(child, child.Number)).ReadCodesAsync()).ShouldBe([AgeErrorCodes.OwnNumber]);
        (await (await AcceptAsync(child, otherChild.Number)).ReadCodesAsync()).ShouldBe([AgeErrorCodes.GuardianTooYoung]);
    }

    [Fact]
    public async Task An_adult_needs_no_guardian_and_can_be_one()
    {
        var child = await CreateChildAsync();
        var adult = await app.SignUpAsync();

        (await (await AcceptAsync(adult, child.Number)).ReadCodesAsync()).ShouldBe([AgeErrorCodes.NoGuardianNeeded]);
        await StateAsync(adult, new DateOnly(1990, 1, 1));
        (await (await AcceptAsync(adult, child.Number)).ReadCodesAsync()).ShouldBe([AgeErrorCodes.NoGuardianNeeded]);
        (await AcceptAsync(child, adult.Number)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task A_guardian_who_changes_number_stays_the_guardian()
    {
        var guardian = await app.SignUpAsync();
        var child = await CreateChildAsync();
        (await AcceptAsync(child, guardian.Number)).EnsureSuccessStatusCode();

        await MoveAsync(guardian, Guest.NewNumber());

        (await ListAsync(guardian)).ShouldHaveSingleItem().AccountId.ShouldBe(child.Account);
        (await ReadAsync(child)).NeedsGuardian.ShouldBeFalse();
    }

    [Fact]
    public async Task A_child_who_takes_the_number_of_the_guardian_needs_another_one()
    {
        var number = Guest.NewNumber();
        var child = await CreateChildAsync();
        (await AcceptAsync(child, number)).EnsureSuccessStatusCode();

        await MoveAsync(child, number);

        (await ReadAsync(child)).NeedsGuardian.ShouldBeTrue();
        (await ListAsync(child)).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_recovered_guardian_keeps_the_children()
    {
        await app.ChangeSettingAsync(Application.AccountSettings.RecoveryWaitHours, "0");
        var guardian = await app.SignUpAsync();
        var child = await CreateChildAsync();
        (await AcceptAsync(child, guardian.Number)).EnsureSuccessStatusCode();
        var guest = await Guest.CreateAsync(app);
        var number = Guest.NewNumber();
        var request = await guest.RequestAsync(number);
        var recovery = await (await guest.Client.SendAsync(HttpMethod.Post, "/recoveries", new RequestRecovery(
            guest.Phone, request, await guest.ReadCodeAsync(request), guardian.Number, "Salma", null))).ReadAsync<RequestedRecovery>();
        using var admin = app.SignIn(Permissions.RecoverAccounts);

        (await admin.SendAsync(
            HttpMethod.Post, "/admin/recoveries/decide", new DecideRecovery(recovery.RecoveryId, Approve: true, "Checked by phone")))
            .EnsureSuccessStatusCode();

        (await ListAsync(await app.SignUpAsync(number))).ShouldHaveSingleItem().AccountId.ShouldBe(child.Account);
    }

    [Fact]
    public async Task A_new_owner_of_the_number_never_sees_the_children()
    {
        var guardian = await app.SignUpAsync();
        var child = await CreateChildAsync();
        (await AcceptAsync(child, guardian.Number)).EnsureSuccessStatusCode();
        var guest = await Guest.CreateAsync(app);

        var tokens = await (await guest.SignUpAsync(guardian.Number, "Rafi", notMine: true)).ReadTokensAsync();

        (await ListAsync(new Person(guardian.Number, guest, tokens, tokens.Use(app)))).ShouldBeEmpty();
        (await ReadAsync(child)).NeedsGuardian.ShouldBeTrue();
    }

    [Fact]
    public async Task A_guardian_who_deletes_the_account_stops_being_one()
    {
        var guardian = await app.SignUpAsync();
        var child = await CreateChildAsync();
        (await AcceptAsync(child, guardian.Number)).EnsureSuccessStatusCode();
        var request = await guardian.Guest.RequestAsync(guardian.Number);

        (await guardian.Client.SendAsync(HttpMethod.Post, "/account/data/delete", new DeleteOwnData(
            guardian.Guest.Phone, request, await guardian.Guest.ReadCodeAsync(request)))).EnsureSuccessStatusCode();

        (await ReadAsync(child)).NeedsGuardian.ShouldBeTrue();
        (await FindAsync(child)).GuardianContent.ShouldBeNull();
    }

    [Fact]
    public async Task At_the_birthday_the_guardian_is_forgotten()
    {
        await using var own = new AccountsApp(containers);
        var guardian = await own.SignUpAsync();
        var child = await own.SignUpAsync();
        await StateAsync(child, own.Clock.GetDate(_dhaka).AddYears(-AdultYears).AddDays(1));
        (await AcceptAsync(child, guardian.Number)).EnsureSuccessStatusCode();
        var cleaning = own.Services.GetRequiredService<CleaningService>();

        await cleaning.CleanAsync(Token);
        (await FindAsync(own, child)).GuardianIndex.ShouldNotBeNull();
        own.Clock.Move(TimeSpan.FromDays(1));
        await cleaning.CleanAsync(Token);

        var grown = await FindAsync(own, child);
        grown.AdultAt.ShouldBeNull();
        grown.GuardianIndex.ShouldBeNull();
        grown.GuardianContent.ShouldBeNull();
        grown.GuardianAgreedAt.ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("Mars/Base")]
    public async Task A_wrong_time_zone_stops_the_start(string zone)
    {
        await using var own = new AccountsApp(containers);
        await using var wrong = own.WithWebHostBuilder(builder => builder.UseSetting("Calendar:TimeZone", zone));

        Should.Throw<OptionsValidationException>(() => _ = wrong.Services).Message.ShouldContain("Calendar:TimeZone");
    }

    private static DateOnly ReadDate(string text) =>
        DateOnly.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    private async Task<Person> CreateChildAsync()
    {
        var child = await app.SignUpAsync();
        await StateAsync(child, app.Clock.GetDate(_dhaka).AddYears(-10));
        return child;
    }

    private static Task<HttpResponseMessage> SendAgeAsync(Person person, DateOnly birthDate) =>
        person.Client.SendAsync(HttpMethod.Post, AgePath, new StateAge(birthDate));

    private static async Task<AgeView> StateAsync(Person person, DateOnly birthDate) =>
        await (await SendAgeAsync(person, birthDate)).ReadAsync<AgeView>();

    private static async Task<AgeView> ReadAsync(Person person) =>
        await (await person.Client.GetAsync(AgePath, Token)).ReadAsync<AgeView>();

    private static async Task<HttpResponseMessage> AcceptAsync(Person child, string number)
    {
        var request = await child.Guest.RequestAsync(number, CodePurpose.Guardian);
        return await AcceptAsync(child, request, await child.Guest.ReadCodeAsync(request));
    }

    private static Task<HttpResponseMessage> AcceptAsync(Person child, Guid request, string code) =>
        child.Client.SendAsync(HttpMethod.Post, "/account/guardian", new AcceptGuardian(child.Guest.Phone, request, code));

    private static async Task<ChildView[]> ListAsync(Person guardian) =>
        await (await guardian.Client.GetAsync(ChildrenPath, Token)).ReadAsync<ChildView[]>();

    private static Task<HttpResponseMessage> StopAsync(Person guardian, Person child) =>
        guardian.Client.SendAsync(HttpMethod.Post, $"{ChildrenPath}/stop", new StopBeingGuardian(child.Account));

    private static async Task MoveAsync(Person person, string number) =>
        (await TryMoveAsync(person, number)).EnsureSuccessStatusCode();

    private static async Task<HttpResponseMessage> TryMoveAsync(Person person, string number)
    {
        var request = await person.Guest.RequestAsync(number);
        return await person.Client.SendAsync(HttpMethod.Put, "/account/number", new ChangeNumber(
            person.Guest.Phone, request, await person.Guest.ReadCodeAsync(request)));
    }

    private Task<AccountAge> FindAsync(Person person) => FindAsync(app, person);

    private static Task<AccountAge> FindAsync(AccountsApp app, Person person) => app.ReadAsync(context =>
        context.AccountAges.AsNoTracking().SingleAsync(age => age.Id == new Domain.Accounts.AccountId(person.Account), Token));
}
