using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Contacts;
using Platform.Messages;
using Platform.Support.Application.Alerts;
using Platform.Support.Application.Contacts;
using Platform.Support.Domain.Contacts;
using Platform.Support.Infrastructure.Contacts;
using Platform.Support.Infrastructure.Persistence;
using Platform.Support.Tests.Running;
using Platform.Testing;

namespace Platform.Support.Tests.Contacts;

public sealed partial class ContactTests(Containers containers)
{
    private const string Path = "/contacts";
    private const string OwnNumber = "+8801711111111";
    private const string Sister = "+8801722222222";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_contact_who_gives_the_code_has_agreed()
    {
        await using var app = new SupportApp(containers);
        using var rider = SignIn(app);

        var asked = await (await AskAsync(rider, "01722222222")).ReadAsync<ContactView>();
        (asked.Name, asked.Number, asked.State, asked.HasOpenCode).ShouldBe(("Sister", Sister, ContactState.Waiting, true));
        var message = await ReceiveAsync(app, Sister, 1);
        message.Channel.ShouldBe(MessageChannel.Sms);
        message.Text.ShouldContain(OwnNumber);

        var agreed = await (await AgreeAsync(rider, asked.Id, CodeIn(message))).ReadAsync<ContactView>();
        agreed.State.ShouldBe(ContactState.Agreed);
        (await ListAsync(rider)).ShouldHaveSingleItem().State.ShouldBe(ContactState.Agreed);
        (await CodesOfAsync(AgreeAsync(rider, asked.Id, CodeIn(message)))).ShouldBe([ContactErrorCodes.NotWaiting]);
        (await CodesOfAsync(PostAsync(rider, "ask-again", new AskContactAgain(asked.Id, "en")))).ShouldBe([ContactErrorCodes.NotWaiting]);
    }

    [Fact]
    public async Task Nothing_readable_is_stored_about_a_contact()
    {
        await using var app = new SupportApp(containers);
        using var rider = SignIn(app);
        await AskAsync(rider, Sister);

        var stored = await app.UseAsync(services => services.GetRequiredService<SupportContext>()
            .Set<EmergencyContact>().AsNoTracking().SingleAsync(Token));

        System.Text.Encoding.UTF8.GetString(stored.NumberContent).ShouldNotContain(Sister);
        System.Text.Encoding.UTF8.GetString(stored.AskedByContent).ShouldNotContain(OwnNumber);
    }

    [Fact]
    public async Task A_wrong_code_counts_down_until_the_contact_is_asked_again()
    {
        await using var app = new SupportApp(containers);
        using var rider = SignIn(app);
        var contact = await (await AskAsync(rider, Sister)).ReadAsync<ContactView>();
        var first = CodeIn(await ReceiveAsync(app, Sister, 1));

        for (var tries = 0; tries < 4; tries++)
        {
            (await CodesOfAsync(AgreeAsync(rider, contact.Id, "wrong"))).ShouldBe([ContactErrorCodes.WrongCode]);
        }

        (await CodesOfAsync(AgreeAsync(rider, contact.Id, null))).ShouldBe([ContactErrorCodes.CodeOver]);
        (await CodesOfAsync(AgreeAsync(rider, contact.Id, first))).ShouldBe([ContactErrorCodes.CodeOver]);

        (await PostAsync(rider, "ask-again", new AskContactAgain(contact.Id, "en"))).EnsureSuccessStatusCode();
        var second = CodeIn(await ReceiveAsync(app, Sister, 2));
        (await AgreeAsync(rider, contact.Id, second)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task An_old_code_no_longer_works()
    {
        await using var app = new SupportApp(containers);
        using var rider = SignIn(app);
        var contact = await (await AskAsync(rider, Sister)).ReadAsync<ContactView>();
        var code = CodeIn(await ReceiveAsync(app, Sister, 1));
        app.Clock.Move(TimeSpan.FromMinutes(1440));

        (await CodesOfAsync(AgreeAsync(rider, contact.Id, code))).ShouldBe([ContactErrorCodes.CodeOver]);
        (await ListAsync(rider)).Single().HasOpenCode.ShouldBeFalse();
    }

    [Fact]
    public async Task A_sixth_contact_is_refused_until_one_is_removed()
    {
        await using var app = new SupportApp(containers);
        using var rider = SignIn(app);
        var contacts = new List<ContactView>();

        for (var last = 0; last < 5; last++)
        {
            contacts.Add(await (await AskAsync(rider, $"+880173333333{last}")).ReadAsync<ContactView>());
        }

        (await CodesOfAsync(AskAsync(rider, Sister))).ShouldBe([ContactErrorCodes.TooMany]);
        (await PostAsync(rider, "remove", new RemoveContact(contacts[0].Id))).EnsureSuccessStatusCode();
        (await AskAsync(rider, Sister)).EnsureSuccessStatusCode();
        (await ListAsync(rider)).Length.ShouldBe(5);
    }

    [Fact]
    public async Task Many_presses_at_once_add_one_contact()
    {
        await using var app = new SupportApp(containers);
        using var rider = SignIn(app);
        var id = Guid.CreateVersion7();

        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => AskAsync(rider, Sister, id)));

        answers.ShouldAllBe(answer => answer.IsSuccessStatusCode);
        (await ListAsync(rider)).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Wrong_contacts_are_refused_with_a_reason()
    {
        await using var app = new SupportApp(containers);
        using var rider = SignIn(app);
        using var writer = app.SignIn();
        using var guest = app.CreateClient();
        await AskAsync(rider, Sister);

        (await CodesOfAsync(AskAsync(rider, OwnNumber))).ShouldBe([ContactErrorCodes.OwnNumber]);
        (await CodesOfAsync(AskAsync(rider, Sister))).ShouldBe([ContactErrorCodes.Known]);
        (await CodesOfAsync(AskAsync(rider, "12"))).ShouldBe([PhoneNumberErrorCodes.Wrong]);
        (await CodesOfAsync(AskAsync(rider, "+6581234567"))).ShouldBe([PhoneNumberErrorCodes.CountryNotServed]);
        (await CodesOfAsync(AskAsync(rider, Sister, Guid.Empty))).ShouldBe([RequestErrorCodes.Required]);
        (await CodesOfAsync(PostAsync(rider, "", new AskContact(Guid.CreateVersion7(), " ", Sister, "en")))).ShouldBe([RequestErrorCodes.Required]);
        (await CodesOfAsync(PostAsync(rider, "", new AskContact(Guid.CreateVersion7(), new string('a', 61), Sister, "en")))).ShouldBe([RequestErrorCodes.TooLong]);
        (await CodesOfAsync(PostAsync(rider, "", new AskContact(Guid.CreateVersion7(), "a", Sister, "EN!")))).ShouldBe([RequestErrorCodes.WrongFormat]);
        (await CodesOfAsync(AskAsync(writer, Sister))).ShouldBe([ContactErrorCodes.NumberNeeded]);
        (await guest.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Nobody_reaches_the_contacts_of_another_person()
    {
        await using var app = new SupportApp(containers);
        using var rider = SignIn(app);
        using var other = SignIn(app, "+8801744444444");
        var contact = await (await AskAsync(rider, Sister)).ReadAsync<ContactView>();
        var code = CodeIn(await ReceiveAsync(app, Sister, 1));

        (await ListAsync(other)).ShouldBeEmpty();
        (await CodesOfAsync(AgreeAsync(other, contact.Id, code))).ShouldBe([ContactErrorCodes.Unknown]);
        (await CodesOfAsync(PostAsync(other, "remove", new RemoveContact(contact.Id)))).ShouldBe([ContactErrorCodes.Unknown]);
        (await CodesOfAsync(PostAsync(other, "ask-again", new AskContactAgain(contact.Id, "en")))).ShouldBe([ContactErrorCodes.Unknown]);
        (await CodesOfAsync(AskAsync(other, "+8801755555555", contact.Id))).ShouldBe([ContactErrorCodes.Known]);
    }

    [Fact]
    public async Task A_contact_who_says_no_with_the_link_is_left_alone_for_a_while()
    {
        await using var app = new SupportApp(containers);
        using var rider = SignIn(app);
        using var guest = app.CreateClient();
        var contact = await (await AskAsync(rider, Sister)).ReadAsync<ContactView>();
        var message = await ReceiveAsync(app, Sister, 1);
        await AgreeAsync(rider, contact.Id, CodeIn(message));
        var key = message.Text.Split($"{SupportApp.StopPage}#")[1];

        (await PostAsync(guest, "stop", new StopContact(key))).EnsureSuccessStatusCode();
        (await PostAsync(guest, "stop", new StopContact(key))).EnsureSuccessStatusCode();
        (await CodesOfAsync(PostAsync(guest, "stop", new StopContact("guessed")))).ShouldBe([ContactErrorCodes.Unknown]);
        (await CodesOfAsync(PostAsync(guest, "stop", new StopContact(null)))).ShouldBe([ContactErrorCodes.Unknown]);

        (await ListAsync(rider)).Single().State.ShouldBe(ContactState.Stopped);
        await PostAsync(rider, "remove", new RemoveContact(contact.Id));
        (await CodesOfAsync(AskAsync(rider, Sister))).ShouldBe([ContactErrorCodes.StoppedBefore]);
        using var other = SignIn(app, "+8801744444444");
        (await AskAsync(other, Sister)).EnsureSuccessStatusCode();

        app.Clock.Move(TimeSpan.FromDays(31));
        (await AskAsync(rider, Sister)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task A_number_gets_only_a_few_messages_a_day_from_everybody_together()
    {
        await using var app = new SupportApp(containers);

        for (var person = 0; person < 8; person++)
        {
            using var rider = SignIn(app, $"+880174444444{person}");
            (await AskAsync(rider, Sister)).EnsureSuccessStatusCode();
        }

        using var last = SignIn(app);
        (await CodesOfAsync(AskAsync(last, Sister))).ShouldBe([ContactErrorCodes.AskedTooOften]);
        (await ListAsync(last)).ShouldBeEmpty();
        app.Clock.Move(TimeSpan.FromDays(1.1));
        (await AskAsync(last, Sister)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Contacts_leave_with_the_account()
    {
        await using var app = new SupportApp(containers);
        using var rider = app.CreateClient();
        var account = app.SignedIn.Add(rider);
        PretendSignIn.GiveNumber(rider, OwnNumber);
        using var other = SignIn(app, "+8801744444444");
        await AskAsync(rider, Sister);
        await AskAsync(other, Sister);

        await app.UseAsync(async services =>
        {
            await new LeavingConsumer(
                services.GetRequiredService<IContactStore>(),
                services.GetRequiredService<IAlertStore>(),
                services.GetRequiredService<IDutyStore>())
                .HandleAsync(new AccountDeleted(account, app.Clock.GetUtcNow()), Token);
            return true;
        });

        (await ListAsync(rider)).ShouldBeEmpty();
        (await ListAsync(other)).ShouldHaveSingleItem();
    }

    [GeneratedRegex(@"code: (\d{6})\.")]
    private static partial Regex Code();

    private static string CodeIn(PretendMessage message) => Code().Match(message.Text).Groups[1].Value;

    private static HttpClient SignIn(SupportApp app, string number = OwnNumber)
    {
        var client = app.SignIn();
        PretendSignIn.GiveNumber(client, number);
        return client;
    }

    private static async Task<PretendMessage> ReceiveAsync(SupportApp app, string number, int count)
    {
        var inbox = app.Services.GetRequiredService<PretendInbox>();
        PretendMessage[] Find() => [.. inbox.Messages.Where(message => message.Address == number)];
        (await Eventually.IsTrueAsync(() => Task.FromResult(Find().Length >= count), Token)).ShouldBeTrue();
        return Find()[count - 1];
    }

    private static Task<HttpResponseMessage> AskAsync(HttpClient rider, string number, Guid? id = null) =>
        PostAsync(rider, string.Empty, new AskContact(id ?? Guid.CreateVersion7(), "Sister", number, "en"));

    private static Task<HttpResponseMessage> AgreeAsync(HttpClient rider, Guid id, string? code) =>
        PostAsync(rider, "agree", new AgreeContact(id, code));

    private static Task<HttpResponseMessage> PostAsync<T>(HttpClient client, string step, T body) =>
        client.PostAsJsonAsync(step.Length == 0 ? Path : $"{Path}/{step}", body, Token);

    private static async Task<ContactView[]> ListAsync(HttpClient client) =>
        await (await client.GetAsync(Path, Token)).ReadAsync<ContactView[]>();

    private static async Task<string[]> CodesOfAsync(Task<HttpResponseMessage> answer) => [.. await (await answer).ReadCodesAsync()];
}
