using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Messages;
using Platform.Support.Application.Alerts;
using Platform.Support.Application.Contacts;
using Platform.Support.Domain.Alerts;
using Platform.Support.Domain.Contacts;
using Platform.Support.Infrastructure.Contacts;
using Platform.Support.Infrastructure.Persistence;
using Platform.Support.Tests.Running;
using Platform.Testing;

namespace Platform.Support.Tests.Alerts;

public sealed class AlertTests(Containers containers)
{
    private const string Path = "/alerts";
    private const string Rider = "+8801711111111";
    private const string Sister = "+8801722222222";
    private const string Friend = "+8801733333333";

    private static readonly AlertPlace _place =
        new(23.75, 90.39, 8, new DateTimeOffset(2027, 1, 2, 3, 4, 0, TimeSpan.Zero), 90, "Invented Road, near Invented Tower");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_contact_who_agreed_is_told_once_even_when_the_alert_comes_twice()
    {
        await using var app = new SupportApp(containers);
        var (rider, account) = SignIn(app);
        await AddContactAsync(app, account, "Sister", Sister);
        await AddContactAsync(app, account, "Friend", Friend, isAgreed: false);
        var alert = Alert(app);

        var raised = await (await RaiseAsync(rider, alert)).ReadAsync<AlertView>();
        await RaiseAsync(rider, alert);
        var done = await WaitAsync(rider, alert.Id);

        raised.State.ShouldBe(AlertState.Open);
        done.Messages.ShouldHaveSingleItem().ShouldBe(raised.Messages.Single() with { State = AlertMessageState.Sent });
        var text = Inbox(app).ShouldHaveSingleItem().Text;
        text.ShouldContain(Rider);
        text.ShouldContain("Invented Road, near Invented Tower");
        text.ShouldContain("query=23.75000,90.39000");
        text.ShouldContain($"{SupportApp.StopPage}#");
        text.ShouldNotContain("{");
    }

    [Fact]
    public async Task Many_alerts_with_one_id_at_once_make_one_alert()
    {
        await using var app = new SupportApp(containers);
        var (rider, account) = SignIn(app);
        await AddContactAsync(app, account, "Sister", Sister);
        var alert = Alert(app);

        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RaiseAsync(rider, alert)));

        answers.ShouldAllBe(answer => answer.IsSuccessStatusCode);
        await WaitAsync(rider, alert.Id);
        Inbox(app).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_contact_the_phone_already_told_gets_no_second_message()
    {
        await using var app = new SupportApp(containers);
        var (rider, account) = SignIn(app);
        var sister = await AddContactAsync(app, account, "Sister", Sister);
        await AddContactAsync(app, account, "Friend", Friend);
        var alert = Alert(app) with { ToldByPhone = [sister] };

        await RaiseAsync(rider, alert);
        var done = await WaitAsync(rider, alert.Id);

        done.Messages.Select(message => (message.Name, message.State)).ShouldBe(
            [("Friend", AlertMessageState.Sent), ("Sister", AlertMessageState.ByPhone)]);
        Inbox(app).ShouldHaveSingleItem().Address.ShouldBe(Friend);
    }

    [Fact]
    public async Task A_message_that_does_not_leave_is_shown_as_failed_until_the_phone_tells_the_contact()
    {
        var sender = new BrokenSender();
        await using var app = new SupportApp(containers) { Sender = sender };
        var (rider, account) = SignIn(app);
        var sister = await AddContactAsync(app, account, "Sister", Sister);
        var alert = Alert(app);

        await RaiseAsync(rider, alert);
        (await WaitAsync(rider, alert.Id)).Messages.Single().State.ShouldBe(AlertMessageState.Failed);
        sender.Tries.ShouldBe(3);

        var told = await (await RaiseAsync(rider, alert with { ToldByPhone = [sister] })).ReadAsync<AlertView>();
        told.Messages.Single().State.ShouldBe(AlertMessageState.ByPhone);
    }

    [Fact]
    public async Task An_alert_without_contacts_or_place_is_still_taken()
    {
        await using var app = new SupportApp(containers);
        var (rider, _) = SignIn(app);
        var alert = Alert(app) with { Place = null, RaisedAt = app.Clock.GetUtcNow().AddYears(1) };

        var raised = await (await RaiseAsync(rider, alert)).ReadAsync<AlertView>();

        raised.Messages.ShouldBeEmpty();
        raised.RaisedAt.ShouldBeLessThan(app.Clock.GetUtcNow().AddMinutes(1));
    }

    [Fact]
    public async Task A_crash_without_a_place_says_so()
    {
        await using var app = new SupportApp(containers);
        var (rider, account) = SignIn(app);
        await AddContactAsync(app, account, "Sister", Sister);
        var alert = Alert(app) with { Place = null, Source = AlertSource.Crash };

        await RaiseAsync(rider, alert);
        await WaitAsync(rider, alert.Id);

        var text = Inbox(app).Single().Text;
        text.ShouldContain("may have crashed");
        text.ShouldContain("Their place is not known.");
    }

    [Fact]
    public async Task A_secret_alert_asks_the_contacts_not_to_call()
    {
        await using var app = new SupportApp(containers);
        var (rider, account) = SignIn(app);
        await AddContactAsync(app, account, "Sister", Sister);
        var alert = Alert(app) with { Source = AlertSource.Secret };

        await RaiseAsync(rider, alert);
        await WaitAsync(rider, alert.Id);

        var text = Inbox(app).ShouldHaveSingleItem().Text;
        text.ShouldContain("DON'T call or write to them");
        text.ShouldNotContain("Call them now");
    }

    [Fact]
    public async Task Wrong_alerts_and_alerts_of_others_are_refused()
    {
        await using var app = new SupportApp(containers);
        var (rider, _) = SignIn(app);
        var (other, _) = SignIn(app);
        using var guest = app.CreateClient();
        var alert = Alert(app);
        await RaiseAsync(rider, alert);

        (await CodesOfAsync(RaiseAsync(other, alert))).ShouldBe([AlertErrorCodes.Unknown]);
        (await other.GetAsync($"{Path}/{alert.Id}", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RaiseAsync(guest, alert)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await CodesOfAsync(RaiseAsync(rider, alert with { Id = Guid.Empty }))).ShouldBe([RequestErrorCodes.Required]);
        (await CodesOfAsync(RaiseAsync(rider, alert with { Language = null }))).ShouldBe([RequestErrorCodes.Required]);
        (await CodesOfAsync(RaiseAsync(rider, alert with { Place = _place with { Latitude = 91 } })))
            .ShouldBe([RequestErrorCodes.WrongFormat]);
        (await CodesOfAsync(RaiseAsync(rider, alert with { Place = _place with { Longitude = -181 } })))
            .ShouldBe([RequestErrorCodes.WrongFormat]);
        (await CodesOfAsync(RaiseAsync(rider, alert with { Place = _place with { Words = new string('a', 301) } })))
            .ShouldBe([RequestErrorCodes.TooLong]);
    }

    [Fact]
    public async Task Too_many_alerts_in_a_day_are_refused_so_the_phone_tells_the_contacts()
    {
        await using var app = new SupportApp(containers);
        var (rider, _) = SignIn(app);

        for (var count = 0; count < 10; count++)
        {
            (await RaiseAsync(rider, Alert(app))).EnsureSuccessStatusCode();
        }

        (await CodesOfAsync(RaiseAsync(rider, Alert(app)))).ShouldBe([AlertErrorCodes.TooMany]);
        app.Clock.Move(TimeSpan.FromDays(1.1));
        (await RaiseAsync(rider, Alert(app))).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task An_open_alert_stays_when_the_account_is_closed_and_is_marked()
    {
        await using var app = new SupportApp(containers);
        var (rider, account) = SignIn(app);
        await RaiseAsync(rider, Alert(app));

        await DutyTests.LeaveAsync(app, account);

        var left = await app.UseAsync(services => services.GetRequiredService<SupportContext>()
            .Set<EmergencyAlert>().AsNoTracking().SingleAsync(alert => alert.AccountId == account, Token));
        left.HasLeft.ShouldBeTrue();
    }

    internal static RaiseAlert Alert(SupportApp app) =>
        new(Guid.CreateVersion7(), AlertSource.Button, app.Clock.GetUtcNow(), _place, "en", null);

    internal static (HttpClient Client, Guid Account) SignIn(SupportApp app)
    {
        var client = app.CreateClient();
        var account = app.SignedIn.Add(client);
        PretendSignIn.GiveNumber(client, Rider);
        return (client, account);
    }

    internal static Task<Guid> AddContactAsync(
        SupportApp app, Guid account, string name, string number, bool isAgreed = true) =>
        app.UseAsync(async services =>
        {
            var hidden = services.GetRequiredService<IPersonalData>();
            var now = app.Clock.GetUtcNow();
            var key = Guid.NewGuid().ToString();
            var contact = new EmergencyContact(
                new EmergencyContactId(Guid.CreateVersion7()),
                account,
                name,
                new HiddenNumber(hidden.Protect(number), hidden.Index(number)),
                new HiddenKey(hidden.Protect(key), hidden.Index(key)));
            contact.Ask([1], [1], "en", new CodeLimits(TimeSpan.FromHours(1), 3), Guid.CreateVersion7(), now);

            if (isAgreed)
            {
                contact.Agree(isRight: true, now).Succeeded.ShouldBeTrue();
            }

            contact.ClearDomainEvents();
            var context = services.GetRequiredService<SupportContext>();
            context.Add(contact);
            await context.SaveChangesAsync(Token);
            return contact.Id.Value;
        });

    internal static IReadOnlyList<PretendMessage> Inbox(SupportApp app) =>
        app.Services.GetRequiredService<PretendInbox>().Messages;

    private static async Task<AlertView> WaitAsync(HttpClient rider, Guid id)
    {
        AlertView? view = null;
        (await Eventually.IsTrueAsync(
            async () =>
            {
                view = await (await rider.GetAsync($"{Path}/{id}", Token)).ReadAsync<AlertView>();
                return view.Messages.All(message => message.State != AlertMessageState.Waiting);
            },
            Token)).ShouldBeTrue();
        return view!;
    }

    internal static Task<HttpResponseMessage> RaiseAsync(HttpClient client, RaiseAlert alert) =>
        client.PostAsJsonAsync(Path, alert, Responses.Format, Token);

    internal static async Task<string[]> CodesOfAsync(Task<HttpResponseMessage> answer) => [.. await (await answer).ReadCodesAsync()];

    private sealed class BrokenSender : IMessageSender
    {
        public int Tries { get; private set; }

        public MessageChannel Channel => MessageChannel.Sms;

        public Task SendAsync(string address, string text, CancellationToken cancellationToken)
        {
            Tries++;
            throw new HttpRequestException("The company doesn't answer.");
        }
    }
}
