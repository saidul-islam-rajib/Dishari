using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Persistence;
using Platform.Rides.Contracts.Events;
using Platform.Support.Contracts.Events;
using Platform.Talk.Application;
using Platform.Talk.Application.Access;
using Platform.Talk.Application.Calls;
using Platform.Talk.Application.Chats;
using Platform.Talk.Application.Notices;
using Platform.Talk.Domain.Notices;
using Platform.Talk.Infrastructure.Chats;
using Platform.Talk.Infrastructure.Notices;
using Platform.Talk.Infrastructure.Persistence;
using Platform.Talk.Tests.Running;
using Platform.Testing;
using Platform.Tracking.Contracts.Events;

namespace Platform.Talk.Tests.Notices;

public sealed class NoticeTests(Containers containers)
{
    private const string Path = "/notices";
    private const string Phones = "/notices/phones";
    private const string Screen = "/notices/lock-screen";
    private const string Team = "/admin/news";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_ride_gives_its_notices_once_and_in_time()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        await KeepAsync(pair.Customer, "customer-phone");
        var now = app.Clock.GetUtcNow();
        await ArriveAsync(app, pair, now.AddMinutes(9));
        await PushAsync(app);
        app.Clock.Move(TimeSpan.FromMinutes(3));
        await ArriveAsync(app, pair, now.AddMinutes(6));
        await PushAsync(app);
        KindsOf(app).ShouldBe([NoticeKeys.Accepted]);
        app.Clock.Move(TimeSpan.FromMinutes(1));
        await PushAsync(app);
        await PushAsync(app);
        KindsOf(app).ShouldBe([NoticeKeys.Accepted, NoticeKeys.AlmostThere]);
        await ArriveAsync(app, pair, now.AddMinutes(12));
        await HereAsync(app, pair);
        await pair.FinishAsync();
        await PushAsync(app);

        KindsOf(app).ShouldBe([NoticeKeys.Accepted, NoticeKeys.AlmostThere, NoticeKeys.Finished]);
        var inbox = await ReadAsync(pair.Customer);
        inbox.Items.Select(item => item.Kind).ShouldBe([NoticeKeys.Finished, NoticeKeys.RiderHere, NoticeKeys.AlmostThere, NoticeKeys.Accepted]);
        inbox.New.ShouldBe(new Dictionary<NoticeGroup, int> { [NoticeGroup.Trips] = 4 });
    }

    [Fact]
    public async Task A_late_notice_is_not_pushed_but_stays_in_the_inbox()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        await KeepAsync(pair.Customer, "customer-phone");
        app.Clock.Move(TimeSpan.FromMinutes(6));

        await PushAsync(app);

        KindsOf(app).ShouldBeEmpty();
        (await ReadAsync(pair.Customer)).Items.ShouldHaveSingleItem().Kind.ShouldBe(NoticeKeys.Accepted);
    }

    [Fact]
    public async Task Without_a_ride_nobody_hears_that_the_rider_is_near()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        await KeepAsync(pair.Customer, "customer-phone");
        await KeepAsync(pair.Rider, "rider-phone");
        await PushAsync(app);
        await ArriveAsync(app, pair, app.Clock.GetUtcNow().AddMinutes(4));
        app.Clock.Move(TimeSpan.FromSeconds(1));
        await app.HearAsync<TripCancelledConsumer, TripCancelled>(
            new TripCancelled(pair.RideId, pair.CustomerId, pair.RiderId, app.Clock.GetUtcNow()));
        app.Clock.Move(TimeSpan.FromMinutes(3));

        await PushAsync(app);

        Sent(app).Skip(1).Select(message => (message.Kind, message.Address)).ShouldBe(
            [(NoticeKeys.Cancelled, "customer-phone"), (NoticeKeys.Cancelled, "rider-phone")], ignoreOrder: true);
        (await ReadAsync(pair.Customer)).Items.Select(item => item.Kind).ShouldNotContain(NoticeKeys.AlmostThere);
    }

    [Fact]
    public async Task Changes_doubts_answers_and_messages_reach_the_right_person()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        await KeepAsync(pair.Customer, "customer-phone");
        await KeepAsync(pair.Rider, "rider-phone");
        await PushAsync(app);
        var now = app.Clock.GetUtcNow();
        await app.HearAsync<RouteChangedConsumer, TripRouteChanged>(new TripRouteChanged(pair.RideId, pair.CustomerId, pair.RiderId, now));
        await app.HearAsync<TripFilmedConsumer, TripFilmed>(new TripFilmed(pair.RideId, pair.CustomerId, pair.RiderId, now));
        await app.HearAsync<UnusualRideConsumer, TripLooksUnusual>(new TripLooksUnusual(
            Guid.CreateVersion7(), pair.RideId, pair.CustomerId, pair.RiderId, TripDoubt.LongStop, 23.1, 90.1, 5, now));
        await app.HearAsync<TicketAnsweredConsumer, TicketAnswered>(new TicketAnswered(Guid.CreateVersion7(), pair.RiderId, now));
        await pair.Customer.DoAsync<ChatMessageView>("/chats/messages", await pair.WriteAsync("One secret word"));
        await pair.Customer.DoAsync<ChatMessageView>("/chats/messages", await pair.WriteAsync("Another"));

        await PushAsync(app);

        Sent(app).Skip(1).Select(message => (message.Kind, message.Address, message.IsLoud)).ShouldBe(
        [
            (NoticeKeys.RouteChanged, "rider-phone", false),
            (NoticeKeys.Filmed, "customer-phone", false),
            (NoticeKeys.IsAllOkay, "customer-phone", true),
            (NoticeKeys.IsAllOkay, "rider-phone", true),
            (NoticeKeys.Answered, "rider-phone", false),
            (NoticeKeys.Message, "rider-phone", false),
        ],
            ignoreOrder: true);
        Sent(app).ShouldAllBe(message => !message.Text!.Contains("secret", StringComparison.Ordinal));
        (await ReadAsync(pair.Rider)).New.ShouldBe(
            new Dictionary<NoticeGroup, int> { [NoticeGroup.Trips] = 1, [NoticeGroup.Important] = 1, [NoticeGroup.Support] = 1 }, ignoreOrder: true);
    }

    [Fact]
    public async Task A_call_rings_on_a_closed_app_only_while_it_rings()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        await KeepAsync(pair.Rider, "rider-phone");
        var chat = await pair.ChatIdAsync();
        var (first, second) = (new StartCall(Guid.CreateVersion7(), chat), new StartCall(Guid.CreateVersion7(), chat));
        await pair.Customer.DoAsync<CallView>("/calls", first);
        await PushAsync(app);
        await pair.Customer.DoAsync<CallView>("/calls/end", new EndCall(first.Id));
        await pair.Customer.DoAsync<CallView>("/calls", second);
        app.Clock.Move(TimeSpan.FromSeconds(41));
        await app.UseAsync(async services =>
        {
            await services.GetRequiredService<CallKeeper>().SettleAsync(Token);
            return true;
        });

        await PushAsync(app);

        KindsOf(app).ShouldBe([NoticeKeys.Ringing, NoticeKeys.Missed]);
        (await ReadAsync(pair.Rider)).Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task The_lock_screen_follows_the_ride_and_clears_at_its_end()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        (await pair.Customer.TryAsync(Screen, new ShowOnLockScreen(pair.RideId, PhoneSystem.Iphone, "screen"))).ShouldBeEmpty();
        var arrives = Whole(app.Clock.GetUtcNow().AddMinutes(4));

        await StepAsync(() => ArriveAsync(app, pair, arrives));
        await StepAsync(() => HereAsync(app, pair));
        await StepAsync(() => ArriveAsync(app, pair, arrives));
        await StepAsync(() => app.HearAsync<TripStartedConsumer, TripStarted>(
            new TripStarted(pair.RideId, pair.CustomerId, pair.RiderId, app.Clock.GetUtcNow())));
        await StepAsync(() => ArriveAsync(app, pair, arrives.AddMinutes(20), ArrivalGoal.Destination));
        await StepAsync(() => pair.FinishAsync());
        await StepAsync(() => ArriveAsync(app, pair, arrives.AddMinutes(30), ArrivalGoal.Destination));

        Sent(app).Select(message => (message.Address, message.Title, message.Screen!.Step, message.Screen.ArrivesAt)).ShouldBe(
        [
            ("screen", null, LockScreenStep.Coming, arrives),
            ("screen", null, LockScreenStep.RiderHere, null),
            ("screen", null, LockScreenStep.Riding, null),
            ("screen", null, LockScreenStep.Riding, arrives.AddMinutes(20)),
            ("screen", null, LockScreenStep.Over, null),
        ]);
        (await pair.Customer.TryAsync(Screen, new ShowOnLockScreen(pair.RideId, PhoneSystem.Iphone, "screen"))).ShouldBe([NoticeErrorCodes.NoRide]);

        async Task StepAsync(Func<Task> step)
        {
            app.Clock.Move(TimeSpan.FromSeconds(5));
            await step();
            await PushAsync(app);
        }
    }

    [Fact]
    public async Task The_lock_screen_searches_again_when_the_rider_leaves()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        await pair.Customer.TryAsync(Screen, new ShowOnLockScreen(pair.RideId, PhoneSystem.Android, "customer"));
        await pair.Rider.TryAsync(Screen, new ShowOnLockScreen(pair.RideId, PhoneSystem.Android, "rider"));
        await HereAsync(app, pair);
        await PushAsync(app);
        app.Clock.Move(TimeSpan.FromSeconds(5));
        await app.HearAsync<TripRiderLeftConsumer, TripRiderLeft>(
            new TripRiderLeft(pair.RideId, pair.CustomerId, pair.RiderId, app.Clock.GetUtcNow()));
        await PushAsync(app);
        app.Clock.Move(TimeSpan.FromSeconds(5));
        await app.HearAsync<TripAcceptedConsumer, TripAccepted>(
            new TripAccepted(pair.RideId, pair.CustomerId, Guid.CreateVersion7(), app.Clock.GetUtcNow()));
        await PushAsync(app);

        Sent(app).Skip(2).Select(message => (message.Address, message.Screen!.Step)).ShouldBe(
            [("customer", LockScreenStep.Searching), ("rider", LockScreenStep.Over), ("customer", LockScreenStep.Coming)], ignoreOrder: true);
    }

    [Fact]
    public async Task The_person_and_the_team_can_switch_the_lock_screen_off()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        var ask = new ShowOnLockScreen(pair.RideId, PhoneSystem.Android, "screen");
        await pair.Customer.TryAsync(Screen, ask);
        (await pair.Customer.DoAsync<NoticeChoices>("/notices/choices", new ChooseNotices(true, false))).ShouldBe(new NoticeChoices(true, false, true));
        await PushAsync(app);

        Sent(app).ShouldHaveSingleItem().Screen!.Step.ShouldBe(LockScreenStep.Over);
        (await pair.Customer.TryAsync(Screen, ask)).ShouldBe([NoticeErrorCodes.LockScreenOff]);
        await pair.Customer.DoAsync<NoticeChoices>("/notices/choices", new ChooseNotices(true, true));
        (await pair.Customer.TryAsync(Screen, ask)).ShouldBeEmpty();
        (await pair.Customer.TryAsync($"{Screen}/hide", new HideFromLockScreen(pair.RideId))).ShouldBeEmpty();
        (await pair.Customer.TryAsync(Screen, ask)).ShouldBeEmpty();
        using var stranger = app.SignIn();
        (await stranger.TryAsync(Screen, ask)).ShouldBe([NoticeErrorCodes.NoRide]);
        await app.SetAsync(TalkSettings.LockScreenIsOn, "false");
        (await pair.Rider.TryAsync(Screen, ask)).ShouldBe([NoticeErrorCodes.LockScreenOff]);
    }

    [Fact]
    public async Task With_adverts_off_offers_do_not_arrive_and_other_news_does()
    {
        await using var app = new TalkApp(containers);
        await app.SetAsync(TalkSettings.PushesAtOnce, "10");
        using var team = app.SignIn(Permissions.WriteNews);
        using var quiet = app.SignIn();
        await KeepAsync(quiet, "quiet");
        await quiet.DoAsync<NoticeChoices>("/notices/choices", new ChooseNotices(false, true));
        using var others = app.SignIn();
        await app.SetAsync(TalkSettings.MostPhones, "20");

        for (var phone = 0; phone < 11; phone++)
        {
            await KeepAsync(others, $"other-{phone}");
        }

        (await team.TryAsync(Team, NewsOf(NoticeGroup.Offers))).ShouldBeEmpty();
        (await team.TryAsync(Team, NewsOf(NoticeGroup.Important))).ShouldBeEmpty();

        for (var round = 0; round < 8; round++)
        {
            await PushAsync(app);
        }

        Sent(app).Count(message => message.Kind == "news.Offers").ShouldBe(11);
        Sent(app).Count(message => message.Kind == "news.Important").ShouldBe(12);
        Sent(app).Where(message => message.Address == "quiet").Select(message => message.Kind).ShouldBe(["news.Important"]);
        (await ReadAsync(quiet)).New.ShouldBe(new Dictionary<NoticeGroup, int> { [NoticeGroup.Important] = 1 });
        (await ReadAsync(others)).New.Values.Sum().ShouldBe(2);
        (await ReadAsync(others, "?group=Offers")).Items.ShouldHaveSingleItem().Title.ShouldBe("Offers");
    }

    [Fact]
    public async Task News_is_new_until_it_is_opened_and_can_be_stopped()
    {
        await using var app = new TalkApp(containers);
        using var team = app.SignIn(Permissions.WriteNews);
        using var person = app.SignIn();
        using var plain = app.SignIn();
        var news = NewsOf(NoticeGroup.Updates);
        await team.TryAsync(Team, news);
        (await team.TryAsync(Team, news)).ShouldBeEmpty();

        (await person.TryAsync("/notices/open", new OpenNotices([Guid.CreateVersion7()], null))).ShouldBeEmpty();
        (await ReadAsync(person)).New.ShouldNotBeEmpty();
        (await person.TryAsync("/notices/open", new OpenNotices(null, NoticeGroup.Updates))).ShouldBeEmpty();
        (await person.TryAsync("/notices/open", new OpenNotices([news.Id], null))).ShouldBeEmpty();
        (await ReadAsync(person)).New.ShouldBeEmpty();
        (await plain.TryAsync(Team, news)).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await team.TryAsync($"{Team}/stop", new StopNews(news.Id, "Wrong text"))).ShouldBeEmpty();
        (await team.TryAsync($"{Team}/stop", new StopNews(news.Id, "Again"))).ShouldBe([NoticeErrorCodes.NewsOver]);
        (await team.TryAsync($"{Team}/stop", new StopNews(Guid.CreateVersion7(), "Unknown"))).ShouldBe([NoticeErrorCodes.UnknownNews]);
        (await ReadAsync(person)).Items.ShouldBeEmpty();
        (await team.SeeAsync<NewsForTeam[]>(Team)).ShouldHaveSingleItem().StoppedAt.ShouldNotBeNull();
        (await team.TryAsync(Team, news with { Id = Guid.CreateVersion7(), Group = NoticeGroup.Trips })).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await team.TryAsync(Team, news with { Id = Guid.CreateVersion7(), Hours = 0 })).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await team.TryAsync(Team, news with { Id = Guid.CreateVersion7(), Texts = null })).ShouldBe([RequestErrorCodes.Required]);
        (await team.TryAsync(Team, news with { Id = Guid.CreateVersion7(), Texts = TextsOf(new string('a', 81)) })).ShouldBe([RequestErrorCodes.TooLong]);
    }

    [Fact]
    public async Task A_phone_belongs_to_whoever_signed_in_last()
    {
        await using var app = new TalkApp(containers);
        await app.SetAsync(TalkSettings.MostPhones, "2");
        using var pair = await Couple.RideAsync(app);
        await KeepAsync(pair.Rider, "shared");
        await KeepAsync(pair.Customer, "shared");
        (await pair.Rider.TryAsync($"{Phones}/forget", new ForgetPushPhone("shared"))).ShouldBeEmpty();
        await PushAsync(app);
        Sent(app).ShouldHaveSingleItem().Address.ShouldBe("shared");

        foreach (var address in new[] { "second", "third" })
        {
            app.Clock.Move(TimeSpan.FromSeconds(1));
            await KeepAsync(pair.Customer, address);
        }

        await HereAsync(app, pair);
        await PushAsync(app);
        Sent(app).Skip(1).Select(message => message.Address).ShouldBe(["second", "third"]);
        (await pair.Customer.TryAsync($"{Phones}/forget", new ForgetPushPhone("second"))).ShouldBeEmpty();
        (await pair.Customer.TryAsync(Phones, new KeepPushPhone(PhoneSystem.Android, null, "en"))).ShouldBe([RequestErrorCodes.Required]);
        (await pair.Customer.TryAsync(Phones, new KeepPushPhone(PhoneSystem.Android, "address", "English"))).ShouldBe([RequestErrorCodes.WrongFormat]);
        (await pair.Customer.TryAsync(Phones, new KeepPushPhone(PhoneSystem.Android, new string('a', 4097), "en"))).ShouldBe([RequestErrorCodes.TooLong]);
    }

    [Theory]
    [InlineData(PushAnswer.TryAgain, 2, 1)]
    [InlineData(PushAnswer.PhoneGone, 1, 0)]
    public async Task A_failed_push_is_tried_again_and_a_lost_phone_forgotten(PushAnswer answer, int tries, int phones)
    {
        var company = new StubbornCompany(answer);
        await using var app = new TalkApp(containers) { Company = company };
        using var pair = await Couple.RideAsync(app);
        await KeepAsync(pair.Customer, "phone");

        await PushAsync(app);
        await PushAsync(app);

        company.Tries.ShouldBe(tries);
        (await app.UseAsync(services => services.GetRequiredService<TalkContext>().Set<PushPhone>().CountAsync(Token))).ShouldBe(phones);
    }

    [Fact]
    public async Task Old_notices_and_silent_phones_are_deleted()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        await KeepAsync(pair.Customer, "phone");
        using var team = app.SignIn(Permissions.WriteNews);
        await team.TryAsync(Team, NewsOf(NoticeGroup.Updates));
        await pair.Customer.TryAsync("/notices/open", new OpenNotices(null, null));
        app.Clock.Move(TimeSpan.FromDays(91));
        (await CleanAndCountAsync(app)).ShouldBe((1, 1, 0));
        app.Clock.Move(TimeSpan.FromDays(91));
        (await CleanAndCountAsync(app)).ShouldBe((0, 0, 0));
    }

    [Fact]
    public async Task A_closed_account_leaves_nothing_behind()
    {
        await using var app = new TalkApp(containers);
        using var pair = await Couple.RideAsync(app);
        await KeepAsync(pair.Customer, "phone");
        await pair.Customer.TryAsync(Screen, new ShowOnLockScreen(pair.RideId, PhoneSystem.Android, "screen"));

        await app.HearAsync<LeavingConsumer, AccountDeleted>(new AccountDeleted(pair.CustomerId, app.Clock.GetUtcNow()));

        (await CleanAndCountAsync(app)).ShouldBe((0, 0, 0));
        (await app.UseAsync(services => services.GetRequiredService<TalkContext>().Set<LockScreen>().CountAsync(Token))).ShouldBe(0);
    }

    [Fact]
    public async Task Every_kind_has_its_words()
    {
        await using var app = new TalkApp(containers);

        await app.UseAsync(services =>
        {
            var texts = services.GetRequiredService<IMessageTexts>();

            foreach (var kind in services.GetRequiredService<INoticeKinds>().All)
            {
                texts.Write("en", NoticeKeys.TitleOf(kind.Key)).ShouldNotBeEmpty();
                texts.Write("en", NoticeKeys.TextOf(kind.Key)).ShouldNotBeEmpty();
            }

            return Task.FromResult(true);
        });
    }

    private static DateTimeOffset Whole(DateTimeOffset time) => new(time.Ticks - (time.Ticks % TimeSpan.TicksPerSecond), time.Offset);

    private static Dictionary<string, NewsText> TextsOf(string title) => new() { ["en"] = new NewsText(title, "Something new.") };

    private static WriteNews NewsOf(NoticeGroup group) => new(Guid.CreateVersion7(), group, TextsOf(group.ToString()), 24, "Planned");

    private static Task KeepAsync(HttpClient client, string address) => client.TryAsync(Phones, new KeepPushPhone(PhoneSystem.Android, address, "en"));

    private static Task<Inbox> ReadAsync(HttpClient client, string query = "") => client.SeeAsync<Inbox>($"{Path}{query}");

    private static IReadOnlyList<PushMessage> Sent(TalkApp app) => ((PretendPushCompany)app.Services.GetRequiredService<IPushCompany>()).Messages;

    private static IEnumerable<string> KindsOf(TalkApp app) => Sent(app).Select(message => message.Kind);

    private static Task ArriveAsync(TalkApp app, Couple pair, DateTimeOffset arrivesAt, ArrivalGoal goal = ArrivalGoal.Pickup) =>
        app.HearAsync<ArrivalConsumer, ArrivalChanged>(
            new ArrivalChanged(pair.RideId, pair.CustomerId, pair.RiderId, goal, arrivesAt, app.Clock.GetUtcNow()));

    private static Task HereAsync(TalkApp app, Couple pair) => app.HearAsync<RiderHereConsumer, RiderApproachChanged>(
        new RiderApproachChanged(pair.RideId, pair.RiderId, RiderApproach.AtPickup, app.Clock.GetUtcNow()));

    private static Task<bool> PushAsync(TalkApp app) => app.UseAsync(async services =>
    {
        await services.GetRequiredService<PushWork>().RunAsync(Token);
        return true;
    });

    private static Task<(int Notices, int News, int Phones)> CleanAndCountAsync(TalkApp app) => app.UseAsync(async services =>
    {
        foreach (var cleaner in services.GetServices<ICleaner>())
        {
            await cleaner.CleanAsync(Token);
        }

        var context = services.GetRequiredService<TalkContext>();
        return (await context.Set<Notice>().CountAsync(Token), await context.Set<News>().CountAsync(Token), await context.Set<PushPhone>().CountAsync(Token));
    });

    private sealed class StubbornCompany(PushAnswer answer) : IPushCompany
    {
        public int Tries { get; private set; }

        public Task<PushAnswer> SendAsync(PushMessage message, CancellationToken cancellationToken)
        {
            Tries++;
            return Task.FromResult(answer);
        }
    }
}
