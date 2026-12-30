using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Application.Messages;
using Platform.Accounts.Application.Recoveries;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Messages;
using Platform.Accounts.Tests.Running;
using Platform.Persistence;
using Platform.Testing;

namespace Platform.Accounts.Tests.Messages;

public sealed class SentMessageTests(AccountsApp app) : IClassFixture<AccountsApp>
{
    private const string Path = "/account/messages";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_message_sent_to_the_person_is_listed_with_the_newest_first()
    {
        var person = await SignUpAsync();
        app.Clock.Move(TimeSpan.FromMinutes(1));
        var other = await Guest.CreateAsync(app);
        var code = await other.RequestAsync(Guest.NewNumber());
        (await other.Client.SendAsync(
            HttpMethod.Post,
            "/recoveries",
            new RequestRecovery(other.Phone, code, await other.ReadCodeAsync(code), person.Number, "Salma", null)))
            .EnsureSuccessStatusCode();

        var listed = await WaitAsync(person, message => message.Kind == MessageKind.RecoveryNotice);

        listed[0].Kind.ShouldBe(MessageKind.RecoveryNotice);
        listed.Skip(1).ShouldNotBeEmpty();
        listed.Skip(1).ShouldAllBe(message => message.Kind == MessageKind.Code);
        listed.ShouldAllBe(message => message.Channel == CodeChannel.WhatsApp);
        listed[0].SentAt.ShouldBeGreaterThan(listed[1].SentAt);
    }

    [Fact]
    public async Task A_message_by_email_is_listed_and_nobody_else_sees_it()
    {
        var person = await app.SignUpByEmailAsync();
        (await person.Guest.AskByEmailAsync(person.Number)).EnsureSuccessStatusCode();
        var other = await SignUpAsync();

        (await WaitAsync(person, _ => true)).ShouldAllBe(message => message.Channel == CodeChannel.Email);
        (await WaitAsync(other, _ => true)).ShouldAllBe(message => message.Channel == CodeChannel.WhatsApp);
    }

    [Fact]
    public async Task A_guest_sees_no_messages()
    {
        var guest = await Guest.CreateAsync(app);

        (await guest.Client.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Old_messages_leave_the_list()
    {
        var person = await SignUpAsync();
        var id = (await WaitAsync(person, _ => true))[0].Id;
        app.Clock.Move(TimeSpan.FromDays(91));

        await app.UseAsync(async services =>
        {
            foreach (var cleaner in services.GetServices<ICleaner>())
            {
                await cleaner.CleanAsync(Token);
            }

            return true;
        });

        (await app.ReadAsync(context => context.SentMessages.CountAsync(message => message.Id == new SentMessageId(id), Token)))
            .ShouldBe(0);
    }

    private async Task<Person> SignUpAsync()
    {
        var person = await app.SignUpAsync();
        await person.Guest.RequestAsync(person.Number);
        await WaitAsync(person, _ => true);
        return person;
    }

    private static async Task<SentMessageView[]> WaitAsync(Person person, Func<SentMessageView, bool> isWanted)
    {
        SentMessageView[] listed = [];
        (await Eventually.IsTrueAsync(
            async () =>
            {
                listed = await (await person.Client.GetAsync(Path, Token)).ReadAsync<SentMessageView[]>();
                return listed.Any(isWanted);
            },
            Token)).ShouldBeTrue();
        return listed;
    }
}
