using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Application;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Roles;
using Platform.Accounts.Application.Staff;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Roles;
using Platform.Accounts.Domain.Staff;
using Platform.Accounts.Tests.Running;
using Platform.Application;
using Platform.Contacts;
using Platform.Testing;

namespace Platform.Accounts.Tests.Staff;

public sealed class StaffTests(AccountsApp app, Containers containers) : IClassFixture<AccountsApp>
{
    private const string Path = "/admin/staff";
    private const string Reason = "Test";
    private const string Name = "Rafi";

    private static readonly TimeSpan _codeLife = TimeSpan.FromSeconds(30);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_first_owner_is_set_up_once_and_can_do_everything()
    {
        await using var empty = new AccountsApp(containers);
        using var client = empty.CreateClient();
        var number = Guest.NewNumber();

        var wrong = await SetUpAsync(client, "guess", number);
        wrong.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await wrong.ReadCodesAsync()).ShouldBe([StaffErrorCodes.WrongSetupCode]);
        (await (await SetUpAsync(client, null, number)).ReadCodesAsync()).ShouldBe([StaffErrorCodes.WrongSetupCode]);
        (await (await SetUpAsync(client, TestKeys.OwnerSetupCode, "12", string.Empty)).ReadCodesAsync())
            .ShouldBe([AccountErrorCodes.NameNeeded, PhoneNumberErrorCodes.Wrong]);

        var lost = await (await SetUpAsync(client, TestKeys.OwnerSetupCode, number)).ReadAsync<Invitation>();
        (await (await SetUpAsync(client, TestKeys.OwnerSetupCode, Guest.NewNumber())).ReadCodesAsync())
            .ShouldBe([StaffErrorCodes.OwnerExists]);
        var invitation = await (await SetUpAsync(client, TestKeys.OwnerSetupCode, number)).ReadAsync<Invitation>();
        (await (await OpenAsync(client, lost.Token)).ReadCodesAsync()).ShouldBe([StaffErrorCodes.WrongInvitation]);

        var secret = await JoinAsync(empty, client, invitation.Token);
        empty.Clock.Move(_codeLife);
        using var owner = (await (await StaffSamples.SignInAsync(client, number, empty.CreateCode(secret))).ReadTokensAsync())
            .Use(empty);

        PermissionNames.ReadFrom(typeof(Permissions))
            .Except(await (await owner.GetAsync("/account/permissions", Token)).ReadAsync<string[]>()).ShouldBeEmpty();
        (await owner.GetAsync("/admin/settings", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await (await SetUpAsync(client, TestKeys.OwnerSetupCode, number)).ReadCodesAsync())
            .ShouldBe([StaffErrorCodes.OwnerExists]);
        (await empty.ReadAsync(context => context.Roles.CountAsync(role => role.IsOwner, Token))).ShouldBe(1);
    }

    [Fact]
    public async Task Two_first_owner_attempts_at_once_make_one_owner()
    {
        await using var empty = new AccountsApp(containers);
        using var client = empty.CreateClient();

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ =>
            SetUpAsync(client, TestKeys.OwnerSetupCode, Guest.NewNumber())));

        responses.Count(response => response.IsSuccessStatusCode).ShouldBe(1);
        responses.ShouldAllBe(response => response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.Conflict);
        (await empty.ReadAsync(context => context.Staff.CountAsync(Token))).ShouldBe(1);
    }

    [Fact]
    public async Task Without_a_set_up_code_nobody_becomes_the_first_owner()
    {
        await using var closed = new AccountsApp(containers)
        {
            Customise = services => services.AddSingleton(new StaffSetup(null, "Owner")),
        };
        using var client = closed.CreateClient();

        (await (await SetUpAsync(client, string.Empty, Guest.NewNumber())).ReadCodesAsync())
            .ShouldBe([StaffErrorCodes.WrongSetupCode]);
    }

    [Fact]
    public async Task An_invited_person_joins_with_a_password_and_a_second_step()
    {
        var owner = await app.SignUpOwnerAsync();
        var number = Guest.NewNumber();
        var invitation = await InviteAsync(owner, number);
        using var client = app.CreateClient();

        (await (await InviteRawAsync(owner, number)).ReadCodesAsync()).ShouldBe([StaffErrorCodes.AlreadyInvited]);
        (await (await StaffSamples.SignInAsync(client, number, "000000")).ReadCodesAsync()).ShouldBe([StaffErrorCodes.WrongSignIn]);

        var setup = await (await OpenAsync(client, invitation.Token)).ReadAsync<SecondStepSetup>();
        setup.Name.ShouldBe(Name);
        setup.Address.ShouldStartWith("otpauth://totp/");
        setup.Address.ShouldContain(setup.Secret);

        (await (await JoinRawAsync(client, invitation.Token, "short", app.CreateCode(setup.Secret))).ReadCodesAsync())
            .ShouldBe([StaffErrorCodes.WrongPassword]);
        (await (await JoinRawAsync(client, invitation.Token, StaffSamples.Password, "12")).ReadCodesAsync())
            .ShouldBe([StaffErrorCodes.WrongSecondStep]);
        (await (await JoinRawAsync(client, invitation.Token, StaffSamples.Password, null)).ReadCodesAsync())
            .ShouldBe([StaffErrorCodes.WrongSecondStep]);

        await JoinAsync(app, client, invitation.Token);
        (await (await OpenAsync(client, invitation.Token)).ReadCodesAsync()).ShouldBe([StaffErrorCodes.WrongInvitation]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown")]
    public async Task An_unknown_invitation_is_refused(string? token)
    {
        using var client = app.CreateClient();

        (await (await OpenAsync(client, token)).ReadCodesAsync()).ShouldBe([StaffErrorCodes.WrongInvitation]);
        (await (await JoinRawAsync(client, token, StaffSamples.Password, "123456")).ReadCodesAsync())
            .ShouldBe([StaffErrorCodes.WrongInvitation]);
    }

    [Fact]
    public async Task An_old_invitation_stops_working()
    {
        await using var late = new AccountsApp(containers);
        var owner = await late.SignUpOwnerAsync();
        var invitation = await InviteAsync(owner, Guest.NewNumber());
        late.Clock.Move(invitation.EndsAt - late.Clock.GetUtcNow());
        using var client = late.CreateClient();

        (await (await OpenAsync(client, invitation.Token)).ReadCodesAsync()).ShouldBe([StaffErrorCodes.WrongInvitation]);
    }

    [Fact]
    public async Task Every_wrong_sign_in_gives_the_same_answer()
    {
        var member = await HireAsync(app);
        using var client = app.CreateClient();
        var code = app.CreateCode(member.Secret);

        var responses = new[]
        {
            await StaffSamples.SignInAsync(client, Guest.NewNumber(), code),
            await StaffSamples.SignInAsync(client, null, code),
            await StaffSamples.SignInAsync(client, member.Number, code, "not the password"),
            await StaffSamples.SignInAsync(client, member.Number, code, null),
            await StaffSamples.SignInAsync(client, member.Number, "abc"),
            await StaffSamples.SignInAsync(client, member.Number, null),
        };

        foreach (var response in responses)
        {
            (await response.ReadCodesAsync()).ShouldBe([StaffErrorCodes.WrongSignIn]);
        }
    }

    [Fact]
    public async Task A_code_works_once()
    {
        await using var own = new AccountsApp(containers);
        var member = await HireAsync(own);
        using var client = own.CreateClient();
        own.Clock.Move(_codeLife);
        var code = own.CreateCode(member.Secret);

        (await StaffSamples.SignInAsync(client, member.Number, code)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await (await StaffSamples.SignInAsync(client, member.Number, code)).ReadCodesAsync()).ShouldBe([StaffErrorCodes.WrongSignIn]);
        own.Clock.Move(_codeLife);
        (await StaffSamples.SignInAsync(client, member.Number, own.CreateCode(member.Secret))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_lost_second_step_is_replaced_by_a_spare_code_that_works_once()
    {
        var member = await HireAsync(app);
        using var client = app.CreateClient();
        member.SpareCodes.Distinct().Count().ShouldBe(member.SpareCodes.Count);

        (await StaffSamples.SignInAsync(client, member.Number, member.SpareCodes[0])).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await (await StaffSamples.SignInAsync(client, member.Number, member.SpareCodes[0])).ReadCodesAsync())
            .ShouldBe([StaffErrorCodes.WrongSignIn]);
        (await StaffSamples.SignInAsync(client, member.Number, member.SpareCodes[1])).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Too_many_wrong_codes_pause_the_sign_in_without_saying_so()
    {
        await using var own = new AccountsApp(containers);
        var member = await HireAsync(own);
        using var client = own.CreateClient();
        await own.ChangeSettingAsync(AccountSettings.StaffTries, "3");

        for (var tries = 0; tries < 3; tries++)
        {
            await StaffSamples.SignInAsync(client, member.Number, "000000");
        }

        (await (await StaffSamples.SignInAsync(client, member.Number, member.SpareCodes[0])).ReadCodesAsync())
            .ShouldBe([StaffErrorCodes.WrongSignIn]);
        own.Clock.Move(TimeSpan.FromMinutes(15));
        (await StaffSamples.SignInAsync(client, member.Number, member.SpareCodes[0])).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_stranger_without_the_password_cannot_lock_a_team_member_out()
    {
        await using var own = new AccountsApp(containers);
        var member = await HireAsync(own);
        using var client = own.CreateClient();
        await own.ChangeSettingAsync(AccountSettings.StaffTries, "3");
        List<string> answers = [];

        for (var tries = 0; tries < 5; tries++)
        {
            answers.AddRange(await (await StaffSamples.SignInAsync(client, member.Number, "000000", "not the password")).ReadCodesAsync());
            answers.AddRange(await (await StaffSamples.SignInAsync(client, Guest.NewNumber(), "000000", "not the password")).ReadCodesAsync());
        }

        answers.Distinct().ShouldBe([StaffErrorCodes.WrongSignIn]);
        (await StaffSamples.SignInAsync(client, member.Number, member.SpareCodes[0])).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_role_opens_nothing_for_a_sign_in_without_the_second_step()
    {
        var owner = await app.SignUpOwnerAsync();
        var again = await (await owner.Guest.SignUpAsync(owner.Number)).ReadTokensAsync();
        using var client = again.Use(app);

        var response = await client.GetAsync("/admin/settings", Token);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.ReadCodesAsync()).ShouldBe([RequestErrorCodes.TwoStepsRequired]);
    }

    [Fact]
    public async Task A_renewed_session_keeps_its_second_step()
    {
        var owner = await app.SignUpOwnerAsync();

        var renewed = await (await Guest.RefreshAsync(owner.Guest.Client, owner.Tokens.Refresh)).ReadTokensAsync();

        using var client = renewed.Use(app);
        (await client.GetAsync("/admin/settings", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task An_idle_team_member_is_signed_out_sooner_than_a_rider()
    {
        await using var own = new AccountsApp(containers);
        var member = await own.HireAsync();
        var rider = await own.SignUpAsync();
        own.Clock.Move(TimeSpan.FromHours(13));

        (await Guest.RefreshAsync(member.Guest.Client, member.Tokens.Refresh)).IsSuccessStatusCode.ShouldBeFalse();
        (await Guest.RefreshAsync(rider.Guest.Client, rider.Tokens.Refresh)).IsSuccessStatusCode.ShouldBeTrue();
    }

    [Fact]
    public async Task A_blocked_phone_loses_access_at_once_until_the_person_is_invited_again()
    {
        var owner = await app.SignUpOwnerAsync();
        var member = await app.HireAsync();
        var role = await (await owner.Client.SendAsync(
            HttpMethod.Post, "/admin/roles", new CreateRole("Blocked later", [Permissions.ViewSettings], Reason))).ReadAsync<RoleView>();
        (await owner.Client.SendAsync(HttpMethod.Post, "/admin/roles/give", new GiveRole(role.Id, member.Account, Reason)))
            .EnsureSuccessStatusCode();
        (await member.Client.GetAsync("/admin/settings", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await BlockAsync(owner, member.Account)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await member.Client.GetAsync("/admin/settings", Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Guest.RefreshAsync(member.Guest.Client, member.Tokens.Refresh)).IsSuccessStatusCode.ShouldBeFalse();
        (await (await StaffSamples.SignInAsync(member.Guest.Client, member.Number, "000000")).ReadCodesAsync())
            .ShouldBe([StaffErrorCodes.WrongSignIn]);

        var invitation = await (await ResetAsync(owner, member.Account)).ReadAsync<Invitation>();
        await JoinAsync(app, member.Guest.Client, invitation.Token);
    }

    [Fact]
    public async Task A_reset_ends_the_old_password_and_sessions()
    {
        var owner = await app.SignUpOwnerAsync();
        var member = await app.HireAsync();

        (await ResetAsync(owner, member.Account)).EnsureSuccessStatusCode();

        (await member.Client.GetAsync("/account/permissions", Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await (await StaffSamples.SignInAsync(member.Guest.Client, member.Number, "000000")).ReadCodesAsync())
            .ShouldBe([StaffErrorCodes.WrongSignIn]);
    }

    [Fact]
    public async Task Owners_yourself_and_strangers_are_not_blocked()
    {
        var owner = await app.SignUpOwnerAsync();
        var other = await app.SignUpOwnerAsync();
        using var helper = app.SignIn(Permissions.ChangeStaff);

        (await (await BlockAsync(owner, owner.Account)).ReadCodesAsync()).ShouldBe([StaffErrorCodes.IsSelf]);
        (await (await BlockAsync(owner, other.Account)).ReadCodesAsync()).ShouldBe([StaffErrorCodes.IsOwner]);
        (await (await BlockAsync(owner, Guid.NewGuid())).ReadCodesAsync()).ShouldBe([StaffErrorCodes.Unknown]);
        (await (await ResetAsync(owner, Guid.NewGuid())).ReadCodesAsync()).ShouldBe([StaffErrorCodes.Unknown]);
        (await (await helper.SendAsync(HttpMethod.Post, $"{Path}/reset", new ResetStaff(other.Account, Reason))).ReadCodesAsync())
            .ShouldBe([RoleErrorCodes.BeyondOwn]);
    }

    [Fact]
    public async Task The_team_is_listed_in_pages_with_numbers_and_roles()
    {
        await using var own = new AccountsApp(containers);
        var owner = await own.SignUpOwnerAsync();
        var number = Guest.NewNumber();
        var invited = await InviteAsync(owner, number);

        var first = await (await owner.Client.GetAsync($"{Path}?size=1", Token)).ReadAsync<Page<StaffView>>();
        var second = await (await owner.Client.GetAsync($"{Path}?size=1&after={first.Items[0].AccountId}", Token))
            .ReadAsync<Page<StaffView>>();

        first.HasMore.ShouldBeTrue();
        first.Items.ShouldHaveSingleItem().AccountId.ShouldBe(owner.Account);
        first.Items[0].Roles.Count.ShouldBe(1);
        first.Items[0].LastSignedInAt.ShouldNotBeNull();
        second.HasMore.ShouldBeFalse();
        var member = second.Items.ShouldHaveSingleItem();
        (member.AccountId, member.Name, member.Number, member.State).ShouldBe((invited.AccountId, Name, $"…{number[^2..]}", StaffState.Invited));
        (await owner.Client.GetAsync($"{Path}?size=0", Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var other = own.SignIn(Permissions.ChangeStaff);
        (await other.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("elevenchars", false)]
    [InlineData("aaaaaaaaaaaaaaaa", false)]
    [InlineData("twelve chars", true)]
    [InlineData("একটি লম্বা পাসওয়ার্ড", true)]
    public void A_password_is_long_and_varied(string? password, bool accepted) =>
        PasswordRules.Accepts(password).ShouldBe(accepted);

    [Fact]
    public void A_password_has_a_longest_length() =>
        PasswordRules.Accepts(string.Concat(Enumerable.Repeat("abcdefgh", 17))).ShouldBeFalse();

    private static async Task<Member> HireAsync(AccountsApp app)
    {
        var owner = await app.SignUpOwnerAsync();
        var number = Guest.NewNumber();
        var invitation = await InviteAsync(owner, number);
        using var client = app.CreateClient();
        var setup = await (await OpenAsync(client, invitation.Token)).ReadAsync<SecondStepSetup>();
        var spare = await (await JoinRawAsync(client, invitation.Token, StaffSamples.Password, app.CreateCode(setup.Secret)))
            .ReadAsync<SpareCodes>();
        return new Member(number, setup.Secret, spare.Codes);
    }

    private static async Task<string> JoinAsync(AccountsApp app, HttpClient client, string token)
    {
        var setup = await (await OpenAsync(client, token)).ReadAsync<SecondStepSetup>();
        (await JoinRawAsync(client, token, StaffSamples.Password, app.CreateCode(setup.Secret))).EnsureSuccessStatusCode();
        return setup.Secret;
    }

    private static Task<HttpResponseMessage> SetUpAsync(HttpClient client, string? code, string number, string name = Name) =>
        client.PostAsJsonAsync("/staff/first-owner", new SetUpFirstOwner(code, name, number), Token);

    private static Task<HttpResponseMessage> OpenAsync(HttpClient client, string? token) =>
        client.PostAsJsonAsync("/staff/invitation", new ReadInvitation(token), Token);

    private static Task<HttpResponseMessage> JoinRawAsync(HttpClient client, string? token, string? password, string? code) =>
        client.PostAsJsonAsync("/staff/join", new JoinStaff(token, password, code), Token);

    private static async Task<Invitation> InviteAsync(Person by, string number) =>
        await (await InviteRawAsync(by, number)).ReadAsync<Invitation>();

    private static Task<HttpResponseMessage> InviteRawAsync(Person by, string number) =>
        by.Client.SendAsync(HttpMethod.Post, Path, new InviteStaff(Name, number, Reason));

    private static Task<HttpResponseMessage> BlockAsync(Person by, Guid account) =>
        by.Client.SendAsync(HttpMethod.Post, $"{Path}/block", new BlockStaff(account, Reason));

    private static Task<HttpResponseMessage> ResetAsync(Person by, Guid account) =>
        by.Client.SendAsync(HttpMethod.Post, $"{Path}/reset", new ResetStaff(account, Reason));

    private sealed record Member(string Number, string Secret, IReadOnlyList<string> SpareCodes);
}
