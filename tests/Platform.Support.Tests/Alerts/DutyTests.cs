using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Messages;
using Platform.Persistence;
using Platform.Support.Application.Access;
using Platform.Support.Application.Alerts;
using Platform.Support.Application.Contacts;
using Platform.Support.Application.Offices;
using Platform.Support.Application.Tickets;
using Platform.Support.Domain.Alerts;
using Platform.Support.Infrastructure.Alerts;
using Platform.Support.Infrastructure.Contacts;
using Platform.Support.Infrastructure.Persistence;
using Platform.Support.Tests.Running;
using Platform.Testing;

namespace Platform.Support.Tests.Alerts;

public sealed class DutyTests(Containers containers)
{
    private const string Desk = "/admin/alerts";
    private const string Duty = "/admin/duty";
    private const string Sister = "+8801722222222";
    private const string Member = "+8801744444444";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_practice_alert_records_every_step_with_its_person_and_time()
    {
        await using var app = new SupportApp(containers);
        var (member, account) = SignInMember(app);
        await AlertTests.AddContactAsync(app, account, "Sister", Sister);
        var id = Guid.CreateVersion7();
        var begin = app.Clock.GetUtcNow();

        await DoAsync(member, $"{Desk}/practice", new StartPractice(id, "en"));
        await DoAsync(member, $"{Desk}/practice", new StartPractice(id, "en"));
        app.Clock.Move(TimeSpan.FromSeconds(10));
        await DoAsync(member, $"{Desk}/take", new TakeAlert(id, TakesOver: false));
        app.Clock.Move(TimeSpan.FromSeconds(10));
        await DoAsync(member, $"{Desk}/call", new NoteAlertCall(id, AlertStepKind.CalledRider, null));
        app.Clock.Move(TimeSpan.FromSeconds(10));
        await DoAsync(member, $"{Desk}/call", new NoteAlertCall(id, AlertStepKind.CalledEmergency, null));
        app.Clock.Move(TimeSpan.FromSeconds(10));
        var closed = await (await SendAsync(member, $"{Desk}/close", new CloseAlert(id, AlertResult.Helped, " All fine. ")))
            .ReadAsync<AlertForTeam>();

        closed.Steps.Select(step => step.Kind).ShouldBe(
            [AlertStepKind.Taken, AlertStepKind.CalledRider, AlertStepKind.CalledEmergency, AlertStepKind.Closed]);
        closed.Steps.ShouldAllBe(step => step.By == account);
        closed.Steps.Select(step => Math.Round((step.At - begin).TotalSeconds / 10)).ShouldBe([1, 2, 3, 4]);
        closed.Alert.IsPractice.ShouldBeTrue();
        closed.Alert.Result.ShouldBe(AlertResult.Helped);
        closed.Note.ShouldBe("All fine.");
        closed.Contacts.ShouldBeEmpty();
        var read = await member.GetFromJsonAsync<AlertForTeam>($"{Desk}/{id}", Responses.Format, Token);
        read!.Steps.Select(step => (step.Kind, step.By)).ShouldBe(closed.Steps.Select(step => (step.Kind, step.By)));
        AlertTests.Inbox(app).ShouldBeEmpty();
    }

    [Fact]
    public async Task Only_the_member_who_took_it_sees_the_numbers_and_may_go_on()
    {
        await using var app = new SupportApp(containers);
        var (rider, account) = AlertTests.SignIn(app);
        var sister = await AlertTests.AddContactAsync(app, account, "Sister", Sister);
        var alert = AlertTests.Alert(app);
        await AlertTests.RaiseAsync(rider, alert);
        var (first, firstId) = SignInMember(app);
        var (second, secondId) = SignInMember(app);

        var before = await ReadAsync(first, alert.Id);
        before.Number.ShouldBeNull();
        before.Contacts.Single().Number.ShouldBeNull();
        before.MapLink!.ShouldContain("23.75000,90.39000");
        (await AlertTests.CodesOfAsync(SendAsync(first, $"{Desk}/call", new NoteAlertCall(alert.Id, AlertStepKind.CalledRider, null))))
            .ShouldBe([AlertErrorCodes.NotYours]);

        var answers = await Task.WhenAll(
            SendAsync(first, $"{Desk}/take", new TakeAlert(alert.Id, TakesOver: false)),
            SendAsync(second, $"{Desk}/take", new TakeAlert(alert.Id, TakesOver: false)));

        answers.Count(answer => answer.IsSuccessStatusCode).ShouldBe(1);
        var isFirst = answers[0].IsSuccessStatusCode;
        (await answers[isFirst ? 1 : 0].ReadCodesAsync()).ShouldBe([AlertErrorCodes.Taken]);
        var (owner, other) = isFirst ? (first, second) : (second, first);
        var own = await ReadAsync(owner, alert.Id);
        own.Number.ShouldBe("+8801711111111");
        own.Contacts.Single().Number.ShouldBe(Sister);
        await DoAsync(owner, $"{Desk}/take", new TakeAlert(alert.Id, TakesOver: false));
        (await ReadAsync(owner, alert.Id)).Steps.ShouldHaveSingleItem();
        await DoAsync(owner, $"{Desk}/call", new NoteAlertCall(alert.Id, AlertStepKind.CalledContact, sister));
        (await ReadAsync(owner, alert.Id)).Steps[^1].Contact.ShouldBe("Sister");

        await DoAsync(other, $"{Desk}/take", new TakeAlert(alert.Id, TakesOver: true));

        var after = await ReadAsync(other, alert.Id);
        after.Steps[^1].Kind.ShouldBe(AlertStepKind.TakenOver);
        after.Alert.TakenBy.ShouldBe(isFirst ? secondId : firstId);
        (await ReadAsync(owner, alert.Id)).Number.ShouldBeNull();
        (await AlertTests.CodesOfAsync(SendAsync(owner, $"{Desk}/close", new CloseAlert(alert.Id, AlertResult.Helped, null))))
            .ShouldBe([AlertErrorCodes.NotYours]);
    }

    [Fact]
    public async Task Wrong_steps_are_refused()
    {
        await using var app = new SupportApp(containers);
        var (rider, _) = AlertTests.SignIn(app);
        var alert = AlertTests.Alert(app);
        await AlertTests.RaiseAsync(rider, alert);
        var (member, _) = SignInMember(app);
        await DoAsync(member, $"{Desk}/take", new TakeAlert(alert.Id, TakesOver: false));

        (await CodesAsync("call", new NoteAlertCall(alert.Id, AlertStepKind.Closed, null))).ShouldBe([RequestErrorCodes.WrongFormat]);
        (await CodesAsync("call", new NoteAlertCall(alert.Id, AlertStepKind.CalledContact, null))).ShouldBe([RequestErrorCodes.Required]);
        (await CodesAsync("call", new NoteAlertCall(alert.Id, AlertStepKind.CalledContact, Guid.NewGuid())))
            .ShouldBe([AlertErrorCodes.UnknownContact]);
        (await CodesAsync("close", new CloseAlert(alert.Id, AlertResult.Helped, new string('a', 1001)))).ShouldBe([RequestErrorCodes.TooLong]);
        (await CodesAsync("take", new TakeAlert(Guid.NewGuid(), TakesOver: false))).ShouldBe([AlertErrorCodes.Unknown]);
        (await CodesAsync("close", new CloseAlert(Guid.NewGuid(), AlertResult.Helped, null))).ShouldBe([AlertErrorCodes.Unknown]);
        (await CodesAsync("practice", new StartPractice(Guid.Empty, "en"))).ShouldBe([RequestErrorCodes.Required]);
        (await member.GetAsync($"{Desk}/{Guid.NewGuid()}", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await DoAsync(member, $"{Desk}/close", new CloseAlert(alert.Id, AlertResult.FalseAlarm, null));
        (await CodesAsync("take", new TakeAlert(alert.Id, TakesOver: true))).ShouldBe([AlertErrorCodes.Closed]);
        (await CodesAsync("call", new NoteAlertCall(alert.Id, AlertStepKind.CalledRider, null))).ShouldBe([AlertErrorCodes.Closed]);

        foreach (var path in (string[])[Desk, Duty, $"{Desk}/{alert.Id}"])
        {
            (await rider.GetAsync(path, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        Task<string[]> CodesAsync(string step, object body) => AlertTests.CodesOfAsync(SendAsync(member, $"{Desk}/{step}", body));
    }

    [Fact]
    public async Task The_rider_learns_at_once_whether_somebody_is_on_duty()
    {
        await using var app = new SupportApp(containers);
        var (rider, _) = AlertTests.SignIn(app);
        var alert = AlertTests.Alert(app);
        var (member, account) = SignInMember(app);

        (await IsTeamThereAsync()).ShouldBeFalse();
        await DoAsync(member, $"{Duty}/begin", new BeginDuty("en"));
        (await IsTeamThereAsync()).ShouldBeTrue();
        app.SignedIn.Change(account);
        (await IsTeamThereAsync()).ShouldBeFalse();
        app.SignedIn.Change(account, Permissions.AnswerAlerts);
        (await IsTeamThereAsync()).ShouldBeTrue();
        app.Clock.Move(TimeSpan.FromHours(12.1));
        (await IsTeamThereAsync()).ShouldBeFalse();

        async Task<bool> IsTeamThereAsync() =>
            (await (await AlertTests.RaiseAsync(rider, alert)).ReadAsync<AlertView>()).IsTeamThere;
    }

    [Fact]
    public async Task Going_on_duty_again_makes_it_longer_and_going_off_ends_it()
    {
        await using var app = new SupportApp(containers);
        var (member, account) = SignInMember(app);
        await DoAsync(member, $"{Duty}/begin", new BeginDuty("en"));
        var first = await ReadDutyAsync(member);
        app.Clock.Move(TimeSpan.FromHours(6));
        await DoAsync(member, $"{Duty}/begin", new BeginDuty("en"));
        var second = await ReadDutyAsync(member);

        second.OnDuty.Single().AccountId.ShouldBe(account);
        second.OnDuty.Single().Since.ShouldBe(first.OnDuty.Single().Since);
        (second.Until!.Value - first.Until!.Value).TotalHours.ShouldBe(6, 0.1);

        await DoAsync(member, $"{Duty}/end", new EndDuty());
        await DoAsync(member, $"{Duty}/end", new EndDuty());
        var last = await ReadDutyAsync(member);
        last.Until.ShouldBeNull();
        last.OnDuty.ShouldBeEmpty();
        (await AlertTests.CodesOfAsync(SendAsync(member, $"{Duty}/begin", new BeginDuty(null)))).ShouldBe([RequestErrorCodes.Required]);
    }

    [Fact]
    public async Task An_alert_not_taken_in_time_warns_everybody_on_duty_again_until_somebody_takes_it()
    {
        await using var app = new SupportApp(containers);
        var (rider, _) = AlertTests.SignIn(app);
        var alert = AlertTests.Alert(app);
        await AlertTests.RaiseAsync(rider, alert);
        app.Clock.Move(TimeSpan.FromMinutes(3));
        await WatchAsync(app);
        var (member, _) = SignInMember(app);
        (await ReadAsync(member, alert.Id)).Alert.Warnings.ShouldBe(0);

        await DoAsync(member, $"{Duty}/begin", new BeginDuty("en"));
        var (silent, _) = SignInMember(app, number: null);
        await DoAsync(silent, $"{Duty}/begin", new BeginDuty("en"));
        await WatchAsync(app);
        await WatchAsync(app);

        (await ReadAsync(member, alert.Id)).Steps.ShouldHaveSingleItem().Kind.ShouldBe(AlertStepKind.WarnedAgain);
        await WaitForMessagesAsync(app, 1);
        app.Clock.Move(TimeSpan.FromMinutes(2.1));
        await WatchAsync(app);
        await WaitForMessagesAsync(app, 2);
        AlertTests.Inbox(app).ShouldAllBe(message => message.Address == Member && message.Text.Contains("nobody has taken it"));

        await DoAsync(member, $"{Desk}/take", new TakeAlert(alert.Id, TakesOver: false));
        app.Clock.Move(TimeSpan.FromMinutes(5));
        await WatchAsync(app);
        (await ReadAsync(member, alert.Id)).Alert.Warnings.ShouldBe(2);
        await app.UseAsync(async services =>
        {
            await services.GetRequiredService<DutyMessages>().SendAsync(alert.Id, Guid.NewGuid(), Token);
            return true;
        });
        AlertTests.Inbox(app).Count.ShouldBe(2);
    }

    [Fact]
    public async Task Warnings_stop_after_the_most_and_practice_is_marked()
    {
        await using var app = new SupportApp(containers);
        var (member, _) = SignInMember(app);
        await DoAsync(member, $"{Duty}/begin", new BeginDuty("en"));
        var id = Guid.CreateVersion7();
        await DoAsync(member, $"{Desk}/practice", new StartPractice(id, "en"));

        for (var count = 0; count < 7; count++)
        {
            app.Clock.Move(TimeSpan.FromMinutes(2.1));
            await WatchAsync(app);
        }

        (await ReadAsync(member, id)).Alert.Warnings.ShouldBe(5);
        await WaitForMessagesAsync(app, 5);
        AlertTests.Inbox(app).ShouldAllBe(message => message.Text.Contains("PRACTICE"));
    }

    [Fact]
    public async Task Open_alerts_come_first_and_the_oldest_of_them_on_top()
    {
        await using var app = new SupportApp(containers);
        var (member, _) = SignInMember(app);
        var ids = Enumerable.Range(0, 4).Select(_ => Guid.CreateVersion7()).ToArray();

        foreach (var id in ids)
        {
            await DoAsync(member, $"{Desk}/practice", new StartPractice(id, "en"));
            app.Clock.Move(TimeSpan.FromMinutes(1));
        }

        foreach (var id in ids[..2])
        {
            await DoAsync(member, $"{Desk}/take", new TakeAlert(id, TakesOver: false));
            await DoAsync(member, $"{Desk}/close", new CloseAlert(id, AlertResult.Helped, null));
            app.Clock.Move(TimeSpan.FromMinutes(1));
        }

        var rows = await member.GetFromJsonAsync<AlertRow[]>(Desk, Responses.Format, Token);

        rows!.Select(row => row.Id).ShouldBe([ids[2], ids[3], ids[1], ids[0]]);
    }

    [Fact]
    public async Task Old_places_go_first_then_the_alerts_and_open_ones_stay()
    {
        await using var app = new SupportApp(containers);
        var (rider, account) = AlertTests.SignIn(app);
        var (member, memberId) = SignInMember(app);
        var closed = AlertTests.Alert(app);
        var open = AlertTests.Alert(app);
        await AlertTests.RaiseAsync(rider, closed);
        await AlertTests.RaiseAsync(rider, open);
        await DoAsync(member, $"{Duty}/begin", new BeginDuty("en"));
        await DoAsync(member, $"{Desk}/take", new TakeAlert(closed.Id, TakesOver: false));
        await DoAsync(member, $"{Desk}/close", new CloseAlert(closed.Id, AlertResult.Helped, null));

        app.Clock.Move(TimeSpan.FromDays(89));
        await CleanAsync();
        (await ReadAsync(member, closed.Id)).Place.ShouldNotBeNull();
        app.Clock.Move(TimeSpan.FromDays(2));
        await CleanAsync();
        (await ReadAsync(member, closed.Id)).Place.ShouldBeNull();
        app.Clock.Move(TimeSpan.FromDays(275));
        await CleanAsync();

        (await member.GetAsync($"{Desk}/{closed.Id}", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(member, open.Id)).Place.ShouldNotBeNull();

        await DoAsync(member, $"{Duty}/begin", new BeginDuty("en"));
        await LeaveAsync(app, account);
        await LeaveAsync(app, memberId);
        await CleanAsync();
        (await ReadAsync(member, open.Id)).Alert.State.ShouldBe(AlertState.Open);
        (await ReadDutyAsync(member)).OnDuty.ShouldBeEmpty();
        await DoAsync(member, $"{Desk}/take", new TakeAlert(open.Id, TakesOver: false));
        await DoAsync(member, $"{Desk}/close", new CloseAlert(open.Id, AlertResult.NotReached, null));
        await CleanAsync();
        (await member.GetAsync($"{Desk}/{open.Id}", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        Task CleanAsync() => app.Services.GetRequiredService<CleaningService>().RunOnceAsync(Token);
    }

    internal static Task LeaveAsync(SupportApp app, Guid account) => app.UseAsync(async services =>
    {
        await new LeavingConsumer(
            services.GetRequiredService<IContactStore>(),
            services.GetRequiredService<IAlertStore>(),
            services.GetRequiredService<IDutyStore>(),
            services.GetRequiredService<ITicketStore>(),
                services.GetRequiredService<IOfficeStore>())
            .HandleAsync(new AccountDeleted(account, app.Clock.GetUtcNow()), Token);
        return await services.GetRequiredService<SupportContext>().SaveChangesAsync(Token);
    });

    private static (HttpClient Client, Guid Account) SignInMember(SupportApp app, string? number = Member)
    {
        var client = app.CreateClient();
        var account = app.SignedIn.Add(client, Permissions.AnswerAlerts);

        if (number is not null)
        {
            PretendSignIn.GiveNumber(client, number);
        }

        return (client, account);
    }

    private static Task WatchAsync(SupportApp app) => app.Services.GetRequiredService<AlertWatch>().RunOnceAsync(Token);

    private static async Task WaitForMessagesAsync(SupportApp app, int count) =>
        (await Eventually.IsTrueAsync(() => Task.FromResult(AlertTests.Inbox(app).Count == count), Token)).ShouldBeTrue();

    private static async Task<AlertForTeam> ReadAsync(HttpClient member, Guid id) =>
        (await member.GetFromJsonAsync<AlertForTeam>($"{Desk}/{id}", Responses.Format, Token))!;

    private static async Task<DutyView> ReadDutyAsync(HttpClient member) =>
        (await member.GetFromJsonAsync<DutyView>(Duty, Responses.Format, Token))!;

    private static async Task DoAsync(HttpClient member, string path, object body)
    {
        using var answer = await SendAsync(member, path, body);
        answer.IsSuccessStatusCode.ShouldBeTrue(await answer.Content.ReadAsStringAsync(Token));
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient member, string path, object body) =>
        member.PostAsJsonAsync(path, body, Responses.Format, Token);
}
