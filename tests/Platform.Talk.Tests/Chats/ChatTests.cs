using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Rides.Contracts.Events;
using Platform.Talk.Application;
using Platform.Talk.Application.Access;
using Platform.Talk.Application.Chats;
using Platform.Talk.Domain.Chats;
using Platform.Talk.Infrastructure.Chats;
using Platform.Talk.Infrastructure.Persistence;
using Platform.Talk.Tests.Running;
using Platform.Testing;

namespace Platform.Talk.Tests.Chats;

public sealed class ChatTests(Containers containers)
{
    private const string Send = "/chats/messages";
    private const string Stop = "/chats/stop";
    private const string Open = "/admin/chats/open";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Both_see_the_same_history_in_order_with_what_was_read()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        await pair.Customer.DoAsync<ChatMessageView>(Send, await pair.WriteAsync("  I am at the blue gate.  "));
        await pair.Rider.DoAsync<ChatMessageView>(Send, await pair.WriteAsync(null, "arrived"));
        var id = await pair.ChatIdAsync();

        var seen = await pair.Customer.SeeAsync<ChatView>($"/chats/{id}");
        var other = await pair.Rider.SeeAsync<ChatView>($"/chats/{id}");

        seen.Messages.ShouldBe(other.Messages);
        seen.Messages.Select(message => (message.Number, message.Text, message.Quick, message.By, message.RideId)).ShouldBe(
        [
            (1, "I am at the blue gate.", null, pair.CustomerId, pair.RideId),
            (2, null, "arrived", pair.RiderId, pair.RideId),
        ]);
        seen.Messages.Select(message => message.IsRead).ShouldBe([true, false]);
        (seen.Chat.Unread, seen.Chat.IsCustomer, seen.Chat.OtherId, other.Chat.IsCustomer).ShouldBe((1, true, pair.RiderId, false));
        seen.QuickMessages.ShouldNotBe(other.QuickMessages);
        (await pair.Customer.TryAsync("/chats/read", new MarkRead(id, 99))).ShouldBeEmpty();
        (await pair.Rider.SeeAsync<ChatView>($"/chats/{id}")).Messages.ShouldAllBe(message => message.IsRead);
    }

    [Fact]
    public async Task A_message_sent_late_keeps_its_time_and_one_sent_twice_counts_once()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        var late = await pair.WriteAsync("I am late", secondsAgo: 300);

        var first = await pair.Customer.DoAsync<ChatMessageView>(Send, late);
        var second = await pair.Customer.DoAsync<ChatMessageView>(Send, late);
        var future = await pair.Customer.DoAsync<ChatMessageView>(Send, await pair.WriteAsync("From tomorrow", secondsAgo: -86_400));

        second.ShouldBe(first);
        first.SentAt.ShouldBe(late.SentAt, TimeSpan.FromMilliseconds(1));
        future.SentAt.ShouldBeLessThanOrEqualTo(app.Clock.GetUtcNow());
        (await pair.Rider.SeeAsync<ChatView>($"/chats/{late.ChatId}")).Messages.Count.ShouldBe(2);
        (await pair.Rider.TryAsync(Send, late)).ShouldBe([ChatErrorCodes.Unknown]);
    }

    [Fact]
    public async Task The_chat_stays_open_after_the_ride_until_one_stops_it()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        await pair.FinishAsync();
        var id = await pair.ChatIdAsync();
        await pair.Customer.DoAsync<ChatMessageView>(Send, await pair.WriteAsync("I found your glove"));
        (await pair.Rider.TryAsync(Stop, new StopMessages(id, true))).ShouldBeEmpty();

        (await pair.Customer.TryAsync(Send, await pair.WriteAsync("Hello?"))).ShouldBe([ChatErrorCodes.Closed]);
        (await pair.Rider.TryAsync(Send, await pair.WriteAsync("No"))).ShouldBe([ChatErrorCodes.StoppedByYou]);
        (await pair.Customer.SeeAsync<ChatView>($"/chats/{id}")).Messages.Count.ShouldBe(1);
        (await pair.Customer.SeeAsync<ChatView>($"/chats/{id}")).Chat.WhyClosed.ShouldBe(ChatErrorCodes.Closed);

        await pair.MeetAsync(isNewRide: true);
        (await pair.ChatIdAsync()).ShouldBe(id);
        (await pair.Customer.TryAsync(Send, await pair.WriteAsync("I am at the gate"))).ShouldBeEmpty();
        await pair.FinishAsync();
        (await pair.Customer.TryAsync(Send, await pair.WriteAsync("Thank you"))).ShouldBe([ChatErrorCodes.Closed]);
        (await pair.Rider.TryAsync(Stop, new StopMessages(id, false))).ShouldBeEmpty();
        (await pair.Customer.TryAsync(Send, await pair.WriteAsync("Thank you"))).ShouldBeEmpty();
    }

    [Fact]
    public async Task Messages_from_everyone_can_be_stopped_outside_a_ride()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        (await pair.Customer.TryAsync(Stop, new StopMessages(null, true))).ShouldBeEmpty();
        (await pair.Rider.TryAsync(Send, await pair.WriteAsync("During the ride"))).ShouldBeEmpty();
        await pair.FinishAsync();

        (await pair.Rider.TryAsync(Send, await pair.WriteAsync("After it"))).ShouldBe([ChatErrorCodes.Closed]);
        (await pair.Customer.SeeAsync<ChatList>("/chats")).StopsAll.ShouldBeTrue();
        (await pair.Customer.TryAsync(Stop, new StopMessages(null, false))).ShouldBeEmpty();
        (await pair.Rider.TryAsync(Send, await pair.WriteAsync("After it"))).ShouldBeEmpty();
    }

    [Fact]
    public async Task After_a_ride_somebody_waits_for_an_answer()
    {
        await using var app = new TalkApp(containers);
        await app.SetAsync(TalkSettings.MostWaiting, "2");
        using var pair = await Couple.RideAsync(app);

        for (var message = 0; message < 4; message++)
        {
            (await pair.Customer.TryAsync(Send, await pair.WriteAsync("During"))).ShouldBeEmpty();
        }

        await pair.FinishAsync();
        (await pair.Customer.TryAsync(Send, await pair.WriteAsync("One"))).ShouldBeEmpty();
        (await pair.Customer.TryAsync(Send, await pair.WriteAsync("Two"))).ShouldBeEmpty();
        (await pair.Customer.TryAsync(Send, await pair.WriteAsync("Three"))).ShouldBe([ChatErrorCodes.WaitForAnswer]);
        (await pair.Rider.TryAsync(Send, await pair.WriteAsync("Yes?"))).ShouldBeEmpty();
        (await pair.Customer.TryAsync(Send, await pair.WriteAsync("Three"))).ShouldBeEmpty();
    }

    [Fact]
    public async Task Wrong_messages_and_strangers_are_refused()
    {
        await using var app = new TalkApp(containers);
        await app.SetAsync(TalkSettings.MessagesAMinute, "3");
        using var pair = await Couple.RideAsync(app);
        using var stranger = app.SignIn();
        using var guest = app.CreateClient();
        var message = await pair.WriteAsync("Hello");

        (await pair.Customer.TryAsync(Send, message with { Text = " " })).ShouldBe([RequestErrorCodes.Required]);
        (await pair.Customer.TryAsync(Send, message with { Text = new string('a', 1001) })).ShouldBe([RequestErrorCodes.TooLong]);
        (await pair.Customer.TryAsync(Send, message with { Quick = "arrived" })).ShouldBe([RequestErrorCodes.WrongFormat]);
        (await pair.Customer.TryAsync(Send, message with { Text = null, Quick = "arrived" })).ShouldBe([ChatErrorCodes.UnknownQuick]);
        (await stranger.TryAsync(Send, message)).ShouldBe([ChatErrorCodes.Unknown]);
        (await stranger.GetAsync($"/chats/{message.ChatId}", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await stranger.SeeAsync<ChatRow[]>($"/rides/{pair.RideId}/chats")).ShouldBeEmpty();
        (await stranger.TryAsync(Stop, new StopMessages(message.ChatId, true))).ShouldBe([ChatErrorCodes.Unknown]);
        (await stranger.TryAsync("/chats/read", new MarkRead(message.ChatId, 1))).ShouldBe([ChatErrorCodes.Unknown]);
        (await guest.TryAsync(Send, message)).ShouldBe([RequestErrorCodes.SignInRequired]);

        for (var count = 0; count < 3; count++)
        {
            (await pair.Customer.TryAsync(Send, await pair.WriteAsync("Fast"))).ShouldBeEmpty();
        }

        (await pair.Customer.TryAsync(Send, await pair.WriteAsync("Fast"))).ShouldBe([ChatErrorCodes.TooMany]);
        app.Clock.Move(TimeSpan.FromSeconds(61));
        (await pair.Customer.TryAsync(Send, await pair.WriteAsync("Slow"))).ShouldBeEmpty();
    }

    [Fact]
    public async Task Old_messages_and_old_chats_load_page_by_page()
    {
        await using var app = new TalkApp(containers);
        await app.SetAsync(TalkSettings.PageSize, "10");
        using var pair = await Couple.RideAsync(app);

        for (var count = 1; count <= 12; count++)
        {
            await pair.Customer.DoAsync<ChatMessageView>(Send, await pair.WriteAsync($"Message {count}"));
        }

        var id = await pair.ChatIdAsync();
        var newest = await pair.Rider.SeeAsync<ChatView>($"/chats/{id}");
        var older = await pair.Rider.SeeAsync<ChatView>($"/chats/{id}?before={newest.Messages[0].Number}");

        (newest.Messages.Count, newest.HasOlder, newest.Messages[^1].Text).ShouldBe((10, true, "Message 12"));
        (older.Messages.Count, older.HasOlder, older.Messages[0].Text).ShouldBe((2, false, "Message 1"));
        var row = (await pair.Rider.SeeAsync<ChatList>("/chats")).Chats.ShouldHaveSingleItem();
        (row.Unread, row.Last!.Text).ShouldBe((12, "Message 12"));
        (await pair.Rider.SeeAsync<ChatList>($"/chats?before={Uri.EscapeDataString(row.LastAt.ToString("O"))}")).Chats.ShouldBeEmpty();
    }

    [Fact]
    public async Task News_of_a_ride_in_the_wrong_order_or_twice_changes_nothing()
    {
        await using var app = new TalkApp(containers);
        using var pair = new Couple(app);
        var accepted = app.Clock.GetUtcNow();
        await pair.FinishAsync(accepted.AddMinutes(20));
        await pair.AcceptAsync(accepted);
        await pair.AcceptAsync(accepted);

        (await pair.Customer.SeeAsync<ChatList>("/chats")).Chats.ShouldHaveSingleItem().RideId.ShouldBeNull();

        await pair.MeetAsync(isNewRide: true);
        var old = new TripCancelled(Guid.CreateVersion7(), pair.CustomerId, pair.RiderId, app.Clock.GetUtcNow());
        await app.HearAsync<TripCancelledConsumer, TripCancelled>(old);
        (await pair.Customer.SeeAsync<ChatList>("/chats")).Chats[0].RideId.ShouldBe(pair.RideId);

        app.Clock.Move(TimeSpan.FromMinutes(1));
        await app.HearAsync<TripRiderLeftConsumer, TripRiderLeft>(
            new TripRiderLeft(pair.RideId, pair.CustomerId, pair.RiderId, app.Clock.GetUtcNow()));
        (await pair.Customer.SeeAsync<ChatList>("/chats")).Chats[0].RideId.ShouldBeNull();
        await pair.MeetAsync();
        (await pair.Customer.SeeAsync<ChatList>("/chats")).Chats[0].RideId.ShouldBe(pair.RideId);
    }

    [Fact]
    public async Task The_team_opens_a_chat_only_for_a_case_and_a_reason()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        await pair.Customer.DoAsync<ChatMessageView>(Send, await pair.WriteAsync("A rude word"));
        using var team = app.SignIn(Permissions.ReadChats);
        var ask = new OpenRideChats(pair.RideId, 1001, "Complaint about words");

        (await team.DoAsync<TeamChat[]>(Open, ask)).ShouldHaveSingleItem().Messages.ShouldHaveSingleItem().Text.ShouldBe("A rude word");
        (await team.TryAsync(Open, ask with { CaseNumber = 0 })).ShouldBe([RequestErrorCodes.Required]);
        (await team.TryAsync(Open, ask with { Reason = null })).ShouldNotBeEmpty();
        (await team.TryAsync(Open, ask with { RideId = Guid.CreateVersion7() })).ShouldBe([ChatErrorCodes.Unknown]);
        (await pair.Customer.TryAsync(Open, ask)).ShouldBe([RequestErrorCodes.NotAllowed]);
    }

    [Fact]
    public async Task The_other_keeps_the_chat_of_a_closed_account_until_both_are_gone()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        await pair.Customer.DoAsync<ChatMessageView>(Send, await pair.WriteAsync("Hello"));
        await pair.Customer.TryAsync(Stop, new StopMessages(null, true));
        var id = await pair.ChatIdAsync();

        await app.HearAsync<LeavingConsumer, AccountDeleted>(new AccountDeleted(pair.CustomerId, app.Clock.GetUtcNow()));

        var seen = await pair.Rider.SeeAsync<ChatView>($"/chats/{id}");
        (seen.Chat.HasOtherLeft, seen.Messages.Count).ShouldBe((true, 1));
        (await pair.Rider.TryAsync(Send, new SendMessage(Guid.CreateVersion7(), id, "Are you there?", null, app.Clock.GetUtcNow()))).ShouldBe([ChatErrorCodes.Closed]);
        await app.HearAsync<LeavingConsumer, AccountDeleted>(new AccountDeleted(pair.RiderId, app.Clock.GetUtcNow()));
        (await CountAsync(app)).ShouldBe((0, 0, 0));
    }

    [Fact]
    public async Task Words_are_saved_encrypted()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        await pair.Customer.DoAsync<ChatMessageView>(Send, await pair.WriteAsync("Blue gate"));

        var content = await app.UseAsync(services =>
            services.GetRequiredService<TalkContext>().Set<ChatMessage>().Select(message => message.TextContent).SingleAsync(Token));

        System.Text.Encoding.UTF8.GetString(content!).ShouldNotContain("Blue");
    }

    [Fact]
    public async Task An_open_phone_hears_of_a_message_at_once()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        using var answer = await pair.Rider.GetAsync("/changes", HttpCompletionOption.ResponseHeadersRead, Token);
        using var lines = new StreamReader(await answer.Content.ReadAsStreamAsync(Token));
        await ReadUntilAsync(lines, "alive");

        await pair.Customer.DoAsync<ChatMessageView>(Send, await pair.WriteAsync("Hello"));

        await ReadUntilAsync(lines, "changed");
    }

    private static async Task ReadUntilAsync(StreamReader lines, string word)
    {
        while (await lines.ReadLineAsync(Token) is { } line && !line.Contains(word, StringComparison.Ordinal))
        {
        }
    }

    private static Task<(int Chats, int Messages, int Wishes)> CountAsync(TalkApp app) => app.UseAsync(async services =>
    {
        var context = services.GetRequiredService<TalkContext>();
        return (await context.Set<Chat>().CountAsync(Token), await context.Set<ChatMessage>().CountAsync(Token), await context.Set<ChatWish>().CountAsync(Token));
    });
}
