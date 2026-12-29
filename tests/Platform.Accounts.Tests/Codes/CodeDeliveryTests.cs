using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Platform.Accounts.Application;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Application.Messages;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Infrastructure.Messages;
using Platform.Accounts.Tests.Running;
using Platform.Application;
using Platform.Testing;

namespace Platform.Accounts.Tests.Codes;

public sealed class CodeDeliveryTests(AccountsApp app, Containers containers) : IClassFixture<AccountsApp>, IAsyncLifetime
{
    private static readonly TimeSpan _wait = TimeSpan.FromSeconds(60);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await app.ChangeSettingAsync(AccountSettings.CodeBySms, "true");
        await app.ChangeSettingAsync(AccountSettings.CodeByWhatsApp, "true");
        await app.ChangeSettingAsync(AccountSettings.CodeByCall, "false");
        await app.ChangeSettingAsync(AccountSettings.CodeOrder, "WhatsApp, Sms, Email, Call");
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task The_code_comes_in_whatsapp_first()
    {
        var number = Guest.NewNumber();
        var guest = await Guest.CreateAsync(app);
        var view = await (await guest.AskAsync(number)).ReadAsync<CodeRequestView>();

        view.Channel.ShouldBe(CodeChannel.WhatsApp);
        view.Channels.ShouldBe([CodeChannel.WhatsApp, CodeChannel.Sms]);
        var message = await ReceiveAsync(app, number, 1);
        message.Channel.ShouldBe(CodeChannel.WhatsApp);
        message.Text.ShouldBe($"{await guest.ReadCodeAsync(view.RequestId)} is your Dishari code. Never share it with anyone.");
    }

    [Fact]
    public async Task With_whatsapp_off_a_new_person_signs_up_by_sms()
    {
        await app.ChangeSettingAsync(AccountSettings.CodeByWhatsApp, "false");
        var number = Guest.NewNumber();
        var guest = await Guest.CreateAsync(app);

        var view = await (await guest.AskAsync(number)).ReadAsync<CodeRequestView>();
        var message = await ReceiveAsync(app, number, 1);
        (await guest.ConfirmAsync(view.RequestId, message.Text[..view.Digits])).EnsureSuccessStatusCode();

        message.Channel.ShouldBe(CodeChannel.Sms);
        (await (await guest.AskAsync(number, CodeChannel.WhatsApp)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.ChannelOff]);
    }

    [Theory]
    [InlineData("Sms, WhatsApp, Email, Call", CodeChannel.Sms, CodeChannel.WhatsApp, CodeChannel.Call)]
    [InlineData("email,call,whatsapp,sms", CodeChannel.Call, CodeChannel.WhatsApp, CodeChannel.Sms)]
    public async Task Admins_choose_the_order(string order, params CodeChannel[] expected)
    {
        await app.ChangeSettingAsync(AccountSettings.CodeByCall, "true");
        await app.ChangeSettingAsync(AccountSettings.CodeOrder, order);
        var guest = await Guest.CreateAsync(app);

        var view = await (await guest.AskAsync(Guest.NewNumber())).ReadAsync<CodeRequestView>();

        view.Channel.ShouldBe(expected[0]);
        view.Channels.ShouldBe(expected);
    }

    [Fact]
    public async Task An_email_way_is_never_used_for_a_number()
    {
        var guest = await Guest.CreateAsync(app);

        (await (await guest.AskAsync(Guest.NewNumber(), CodeChannel.Email)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.ChannelOff]);
    }

    [Fact]
    public async Task A_code_reaches_an_email_address()
    {
        var email = Guest.NewEmail();
        var guest = await Guest.CreateAsync(app);

        var view = await (await guest.AskByEmailAsync($" {email.ToUpperInvariant()} ")).ReadAsync<CodeRequestView>();

        view.Channel.ShouldBe(CodeChannel.Email);
        view.Channels.ShouldBe([CodeChannel.Email]);
        var message = await ReceiveAsync(app, email, 1);
        message.Channel.ShouldBe(CodeChannel.Email);
        message.Text.ShouldStartWith(await guest.ReadCodeAsync(view.RequestId));
    }

    [Fact]
    public async Task An_email_code_is_sent_again_only_by_email()
    {
        var guest = await Guest.CreateAsync(app);
        var view = await (await guest.AskByEmailAsync(Guest.NewEmail())).ReadAsync<CodeRequestView>();
        app.Clock.Move(_wait);

        (await (await guest.ResendAsync(view.RequestId, CodeChannel.Sms)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.ChannelOff]);
        (await (await guest.ResendAsync(view.RequestId)).ReadAsync<CodeRequestView>()).Channel.ShouldBe(CodeChannel.Email);
    }

    [Fact]
    public async Task With_email_off_nobody_gets_a_code_by_email()
    {
        await app.ChangeSettingAsync(AccountSettings.CodeByEmail, "false");
        var guest = await Guest.CreateAsync(app);

        var response = await guest.AskByEmailAsync(Guest.NewEmail());

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await response.ReadCodesAsync()).ShouldBe([CodeErrorCodes.NoChannel]);
        await app.ChangeSettingAsync(AccountSettings.CodeByEmail, "true");
    }

    [Fact]
    public async Task A_wrong_or_misplaced_email_is_refused()
    {
        var guest = await Guest.CreateAsync(app);

        (await (await guest.AskByEmailAsync("salma")).ReadCodesAsync()).ShouldBe([AccountErrorCodes.WrongEmail]);
        (await (await guest.AskByEmailAsync(Guest.NewEmail(), number: Guest.NewNumber())).ReadCodesAsync())
            .ShouldBe([RequestErrorCodes.WrongFormat]);
        (await (await guest.AskByEmailAsync(Guest.NewEmail(), purpose: CodePurpose.Guardian)).ReadCodesAsync())
            .ShouldBe([RequestErrorCodes.WrongFormat]);
    }

    [Fact]
    public async Task The_same_code_is_sent_again_another_way_and_nothing_is_typed_twice()
    {
        var number = Guest.NewNumber();
        var guest = await Guest.CreateAsync(app);
        var request = await guest.RequestAsync(number);
        var first = await ReceiveAsync(app, number, 1);

        var early = await guest.ResendAsync(request, CodeChannel.Sms);
        early.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await early.ReadCodesAsync()).ShouldBe([CodeErrorCodes.TooSoon]);

        app.Clock.Move(_wait);
        var again = await (await guest.ResendAsync(request, CodeChannel.Sms)).ReadAsync<CodeRequestView>();
        var second = await ReceiveAsync(app, number, 2);

        again.RequestId.ShouldBe(request);
        again.Channel.ShouldBe(CodeChannel.Sms);
        second.Channel.ShouldBe(CodeChannel.Sms);
        second.Text.ShouldBe(first.Text);
        (await guest.ConfirmAsync(request, second.Text[..again.Digits])).EnsureSuccessStatusCode();
        (await (await guest.ResendAsync(request)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.Used]);
    }

    [Fact]
    public async Task A_code_is_sent_again_only_a_few_times_and_only_from_its_phone()
    {
        const int limit = 5;
        var guest = await Guest.CreateAsync(app);
        var other = await Guest.CreateAsync(app);
        var request = await guest.RequestAsync(Guest.NewNumber());

        for (var count = 1; count < limit; count++)
        {
            app.Clock.Move(_wait);
            (await guest.ResendAsync(request)).EnsureSuccessStatusCode();
        }

        app.Clock.Move(_wait);
        (await (await guest.ResendAsync(request)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.TooManyRequests]);
        (await (await other.ResendAsync(request)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.UnknownRequest]);
        (await (await guest.ResendAsync(request, CodeChannel.Call)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.ChannelOff]);
    }

    [Fact]
    public async Task A_slow_or_failing_sender_does_not_hold_the_person()
    {
        var sender = new SlowSender();
        await using var slow = new AccountsApp(containers)
        {
            Customise = services => services.RemoveAll<IMessageSender>().AddSingleton<IMessageSender>(sender),
        };
        var guest = await Guest.CreateAsync(slow);
        var watch = Stopwatch.StartNew();

        var request = await guest.RequestAsync(Guest.NewNumber());

        watch.Elapsed.ShouldBeLessThan(SlowSender.Delay);
        (await Eventually.IsTrueAsync(() => Task.FromResult(sender.Sent is not null), Token)).ShouldBeTrue();
        sender.Attempts.ShouldBe(2);
        (await guest.ConfirmAsync(request, sender.Sent![..6])).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task A_late_message_for_a_finished_request_is_not_sent()
    {
        var number = Guest.NewNumber();
        var guest = await Guest.CreateAsync(app);
        var request = await guest.RequestAsync(number);
        await ReceiveAsync(app, number, 1);
        (await guest.ConfirmAsync(request, await guest.ReadCodeAsync(request))).EnsureSuccessStatusCode();

        foreach (var id in new[] { request, Guid.NewGuid() })
        {
            await app.UseAsync(async services =>
            {
                await services.GetRequiredService<CodeDelivery>().SendAsync(id, CodeChannel.Sms, Token);
                return true;
            });
        }

        app.Services.GetRequiredService<PretendInbox>().Messages.Count(message => message.Address == number).ShouldBe(1);
    }

    [Theory]
    [InlineData(null, RequestErrorCodes.Required)]
    [InlineData("English", RequestErrorCodes.WrongFormat)]
    [InlineData("../en", RequestErrorCodes.WrongFormat)]
    public async Task A_language_is_needed(string? language, string code)
    {
        var guest = await Guest.CreateAsync(app);

        (await (await guest.AskAsync(Guest.NewNumber(), language: language)).ReadCodesAsync()).ShouldBe([code]);
    }

    [Fact]
    public void An_unknown_language_falls_back()
    {
        var texts = new MessageTextFiles();

        texts.Write("xx", MessageKeys.Code, ("code", "1")).ShouldBe(texts.Write("en", MessageKeys.Code, ("code", "1")));
    }

    [Fact]
    public async Task Pretend_messages_never_run_in_production()
    {
        await using var production = new AccountsApp(containers);
        await using var factory = production.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));

        Should.Throw<InvalidOperationException>(() => factory.Services).Message.ShouldContain("production");
    }

    [Fact]
    public async Task The_pretend_inbox_is_open_only_when_messages_are_pretend()
    {
        await using var real = new AccountsApp(containers);
        await using var factory = real.WithWebHostBuilder(builder => builder.UseSetting("Messages:Pretend", "false"));
        using var closed = factory.CreateClient();
        using var open = app.CreateClient();

        (await closed.GetAsync("/pretend/messages", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await open.GetAsync("/pretend/messages", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public void The_pretend_inbox_keeps_only_the_newest()
    {
        var inbox = new PretendInbox(new MessageOptions { PretendInboxSize = 2 });

        foreach (var text in new[] { "a", "b", "c" })
        {
            inbox.Add(new PretendMessage(CodeChannel.Sms, "number", text, DateTimeOffset.UnixEpoch));
        }

        inbox.Messages.Select(message => message.Text).ShouldBe(["b", "c"]);
    }

    private static async Task<PretendMessage> ReceiveAsync(AccountsApp app, string number, int count)
    {
        var inbox = app.Services.GetRequiredService<PretendInbox>();
        PretendMessage[] Find() => [.. inbox.Messages.Where(message => message.Address == number)];
        (await Eventually.IsTrueAsync(() => Task.FromResult(Find().Length >= count), Token)).ShouldBeTrue();
        return Find()[count - 1];
    }

    private sealed class SlowSender : IMessageSender
    {
        public static readonly TimeSpan Delay = TimeSpan.FromSeconds(3);

        public CodeChannel Channel => CodeChannel.WhatsApp;

        public int Attempts { get; private set; }

        public string? Sent { get; private set; }

        public async Task SendAsync(string number, string text, CancellationToken cancellationToken)
        {
            Attempts++;
            await Task.Delay(Delay, cancellationToken);

            if (Attempts == 1)
            {
                throw new TimeoutException();
            }

            Sent = text;
        }
    }
}
