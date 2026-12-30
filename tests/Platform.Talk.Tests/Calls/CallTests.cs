using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Talk.Application;
using Platform.Talk.Application.Access;
using Platform.Talk.Application.Calls;
using Platform.Talk.Application.Chats;
using Platform.Talk.Domain.Calls;
using Platform.Talk.Domain.Chats;
using Platform.Talk.Infrastructure.Chats;
using Platform.Talk.Tests.Running;
using Platform.Testing;

namespace Platform.Talk.Tests.Calls;

public sealed class CallTests(Containers containers)
{
    private const string Start = "/calls";
    private const string Join = "/calls/join";
    private const string Keep = "/calls/keep";
    private const string End = "/calls/end";
    private const string Open = "/calls/open";

    [Fact]
    public async Task A_call_connects_and_its_time_and_length_stay_beside_the_chat()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        var ask = await AskAsync(pair);

        var ringing = await pair.Rider.DoAsync<CallView>(Start, ask);
        var heard = (await pair.Customer.SeeAsync<CallView[]>(Open)).ShouldHaveSingleItem();
        app.Clock.Move(TimeSpan.FromSeconds(8));
        var talking = await pair.Customer.DoAsync<CallView>(Join, new JoinCall(ask.Id));
        app.Clock.Move(TimeSpan.FromSeconds(30));
        await pair.Rider.DoAsync<CallView>(Keep, new KeepCall(ask.Id));
        await pair.Customer.DoAsync<CallView>(Keep, new KeepCall(ask.Id));
        app.Clock.Move(TimeSpan.FromSeconds(35));
        var ended = await pair.Rider.DoAsync<CallView>(End, new EndCall(ask.Id));

        (ringing.State, ringing.IsMine, ringing.OtherId, heard.State, heard.IsMine, heard.OtherId)
            .ShouldBe((CallState.Ringing, true, pair.CustomerId, CallState.Ringing, false, pair.RiderId));
        heard.Pass.ShouldBeNull();
        talking.Pass!.Room.ShouldBe(ringing.Pass!.Room);
        talking.Pass.Secret.ShouldNotBe(ringing.Pass.Secret);
        (ended.State, ended.Seconds, ended.Pass).ShouldBe((CallState.Ended, 65, null));
        (await pair.Customer.SeeAsync<CallView[]>(Open)).ShouldBeEmpty();
        var line = (await pair.Customer.SeeAsync<ChatView>($"/chats/{ask.ChatId}")).Messages.ShouldHaveSingleItem();
        (line.By, line.Call).ShouldBe((pair.RiderId, new CallLine(CallState.Ended, 65)));
        (await pair.Customer.SeeAsync<ChatList>("/chats")).Chats[0].Unread.ShouldBe(0);
    }

    [Fact]
    public async Task Nothing_about_a_call_holds_a_phone_number()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        PretendSignIn.GiveNumber(pair.Customer, "+8801000000001");
        PretendSignIn.GiveNumber(pair.Rider, "+8801000000002");
        var ask = await AskAsync(pair);

        var call = await pair.Rider.DoAsync<CallView>(Start, ask);
        var answered = await pair.Customer.DoAsync<CallView>(Join, new JoinCall(ask.Id));
        var chat = await pair.Rider.SeeAsync<ChatView>($"/chats/{ask.ChatId}");

        JsonSerializer.Serialize(new { call, answered, chat }).ShouldNotContain("0100000000");
    }

    [Fact]
    public async Task A_call_without_an_answer_is_missed_and_shows_as_new()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        var ask = await AskAsync(pair);
        await pair.Rider.DoAsync<CallView>(Start, ask);
        app.Clock.Move(TimeSpan.FromSeconds(41));

        (await pair.Customer.SeeAsync<CallView[]>(Open)).ShouldBeEmpty();
        await SettleAsync(app);
        var late = await pair.Customer.DoAsync<CallView>(Join, new JoinCall(ask.Id));

        (late.State, late.Pass, late.Seconds).ShouldBe((CallState.Missed, null, 0));
        var row = (await pair.Customer.SeeAsync<ChatList>("/chats")).Chats[0];
        (row.Unread, row.Last!.Call!.State).ShouldBe((1, CallState.Missed));
    }

    [Fact]
    public async Task Either_side_can_end_a_call_that_still_rings()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        var (first, second) = (await AskAsync(pair), await AskAsync(pair));

        await pair.Rider.DoAsync<CallView>(Start, first);
        (await pair.Customer.DoAsync<CallView>(End, new EndCall(first.Id))).State.ShouldBe(CallState.Declined);
        await pair.Rider.DoAsync<CallView>(Start, second);
        (await pair.Rider.DoAsync<CallView>(Join, new JoinCall(second.Id))).State.ShouldBe(CallState.Ringing);
        (await pair.Rider.DoAsync<CallView>(End, new EndCall(second.Id))).State.ShouldBe(CallState.Cancelled);
        (await pair.Customer.DoAsync<CallView>(End, new EndCall(second.Id))).State.ShouldBe(CallState.Cancelled);
    }

    [Fact]
    public async Task A_phone_that_goes_silent_ends_the_call_at_its_last_sign()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        var ask = await TalkAsync(pair);

        foreach (var _ in Enumerable.Range(0, 3))
        {
            app.Clock.Move(TimeSpan.FromSeconds(20));
            await SettleAsync(app);
            (await pair.Rider.DoAsync<CallView>(Keep, new KeepCall(ask.Id))).KeepEverySeconds.ShouldBe(15);
        }

        var seen = await pair.Rider.DoAsync<CallView>(Keep, new KeepCall(ask.Id));
        (seen.State, seen.Seconds).ShouldBe((CallState.Ended, 0));
    }

    [Fact]
    public async Task A_very_long_call_ends_by_itself()
    {
        await using var app = new TalkApp(containers);
        await app.SetAsync(TalkSettings.LongestCallMinutes, "5");
        using var pair = await Couple.RideAsync(app);
        var ask = await TalkAsync(pair);

        for (var part = 0; part < 11; part++)
        {
            app.Clock.Move(TimeSpan.FromSeconds(30));
            await pair.Rider.DoAsync<CallView>(Keep, new KeepCall(ask.Id));
            await pair.Customer.DoAsync<CallView>(Keep, new KeepCall(ask.Id));
        }

        var ended = await pair.Rider.DoAsync<CallView>(End, new EndCall(ask.Id));
        (ended.State, ended.Seconds).ShouldBe((CallState.Ended, 300));
    }

    [Fact]
    public async Task One_person_has_one_call_at_a_time()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        using var other = new Couple(app);
        await app.HearAsync<TripAcceptedConsumer, Rides.Contracts.Events.TripAccepted>(
            new Rides.Contracts.Events.TripAccepted(other.RideId, other.CustomerId, pair.RiderId, app.Clock.GetUtcNow()));
        var second = new StartCall(Guid.CreateVersion7(), await other.ChatIdAsync());
        var first = await AskAsync(pair);
        await pair.Customer.DoAsync<CallView>(Start, first);

        (await other.Customer.TryAsync(Start, second)).ShouldBe([CallErrorCodes.Busy]);
        (await pair.Rider.TryAsync(Start, second)).ShouldBe([CallErrorCodes.AlreadyTalking]);
        (await pair.Customer.TryAsync(Start, first)).ShouldBeEmpty();
        app.Clock.Move(TimeSpan.FromSeconds(41));
        (await other.Customer.TryAsync(Start, second)).ShouldBeEmpty();
    }

    [Fact]
    public async Task After_the_ride_calls_follow_the_chat_and_stop_earlier()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        await pair.FinishAsync();
        var ask = await AskAsync(pair);
        await pair.Customer.DoAsync<CallView>(Start, ask);
        await pair.Customer.DoAsync<CallView>(End, new EndCall(ask.Id));

        (await pair.Rider.TryAsync("/chats/stop", new StopMessages(ask.ChatId, true))).ShouldBeEmpty();
        (await pair.Customer.TryAsync(Start, await AskAsync(pair))).ShouldBe([ChatErrorCodes.Closed]);
        (await pair.Rider.TryAsync("/chats/stop", new StopMessages(ask.ChatId, false))).ShouldBeEmpty();
        app.Clock.Move(TimeSpan.FromHours(25));

        (await pair.Customer.TryAsync(Start, await AskAsync(pair))).ShouldBe([CallErrorCodes.TooLate]);
        (await pair.Customer.SeeAsync<ChatView>($"/chats/{ask.ChatId}")).WhyNoCall.ShouldBe(CallErrorCodes.TooLate);
        (await pair.Customer.TryAsync("/chats/messages", await pair.WriteAsync("Did you find my glove?"))).ShouldBeEmpty();
    }

    [Fact]
    public async Task Strangers_can_not_touch_a_call()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        using var stranger = app.SignIn();
        using var guest = app.CreateClient();
        var ask = await AskAsync(pair);
        await pair.Customer.DoAsync<CallView>(Start, ask);

        (await stranger.TryAsync(Start, ask with { Id = Guid.CreateVersion7() })).ShouldBe([ChatErrorCodes.Unknown]);
        (await stranger.TryAsync(Join, new JoinCall(ask.Id))).ShouldBe([CallErrorCodes.Unknown]);
        (await stranger.TryAsync(Keep, new KeepCall(ask.Id))).ShouldBe([CallErrorCodes.Unknown]);
        (await stranger.TryAsync(End, new EndCall(ask.Id))).ShouldBe([CallErrorCodes.Unknown]);
        (await pair.Rider.TryAsync(Start, ask)).ShouldBe([CallErrorCodes.Unknown]);
        (await guest.TryAsync(Start, ask)).ShouldBe([RequestErrorCodes.SignInRequired]);
        (await stranger.SeeAsync<CallView[]>(Open)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Without_a_call_company_or_with_calls_off_only_messages_work()
    {
        await using var without = new TalkApp(containers) { HasCalls = false };
        using var pair = await Couple.RideAsync(without);
        (await pair.Customer.TryAsync(Start, await AskAsync(pair))).ShouldBe([CallErrorCodes.Off]);

        await using var off = new TalkApp(containers);
        await off.SetAsync(TalkSettings.CallsAreOn, "false");
        using var other = await Couple.RideAsync(off);
        (await other.Customer.TryAsync(Start, await AskAsync(other))).ShouldBe([CallErrorCodes.Off]);
        (await other.Customer.TryAsync("/chats/messages", await other.WriteAsync("Hello"))).ShouldBeEmpty();
    }

    [Fact]
    public async Task The_team_sees_only_that_a_call_took_place()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        var ask = await TalkAsync(pair);
        app.Clock.Move(TimeSpan.FromSeconds(12));
        await pair.Customer.DoAsync<CallView>(End, new EndCall(ask.Id));
        using var team = app.SignIn(Permissions.ReadChats);

        var chat = (await team.DoAsync<TeamChat[]>("/admin/chats/open", new OpenRideChats(pair.RideId, 1001, "Complaint"))).ShouldHaveSingleItem();

        chat.Messages.ShouldHaveSingleItem().Call.ShouldBe(new CallLine(CallState.Ended, 12));
        await app.HearAsync<LeavingConsumer, AccountDeleted>(new AccountDeleted(pair.CustomerId, app.Clock.GetUtcNow()));
        (await pair.Rider.TryAsync(Start, new StartCall(Guid.CreateVersion7(), ask.ChatId))).ShouldBe([ChatErrorCodes.Closed]);
    }

    private static async Task<StartCall> AskAsync(Couple pair) => new(Guid.CreateVersion7(), await pair.ChatIdAsync());

    private static async Task<StartCall> TalkAsync(Couple pair)
    {
        var ask = await AskAsync(pair);
        await pair.Rider.DoAsync<CallView>(Start, ask);
        await pair.Customer.DoAsync<CallView>(Join, new JoinCall(ask.Id));
        return ask;
    }

    private static Task<bool> SettleAsync(TalkApp app) => app.UseAsync(async services =>
    {
        await services.GetRequiredService<CallKeeper>().SettleAsync(TestContext.Current.CancellationToken);
        return true;
    });
}
