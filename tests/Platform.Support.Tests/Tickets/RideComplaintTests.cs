using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Application;
using Platform.Rides.Contracts.Trips;
using Platform.Settings;
using Platform.Support.Application;
using Platform.Support.Application.Access;
using Platform.Support.Application.Safety;
using Platform.Support.Application.Tickets;
using Platform.Support.Contracts.Events;
using Platform.Support.Domain.Tickets;
using Platform.Support.Infrastructure.Tickets;
using Platform.Support.Tests.Alerts;
using Platform.Support.Tests.Running;
using Platform.Testing;

namespace Platform.Support.Tests.Tickets;

public sealed class RideComplaintTests(Containers containers)
{
    private const string Own = "/tickets";
    private const string Desk = "/admin/tickets";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_complaint_carries_its_ride_to_the_member_in_charge_only()
    {
        var rides = new PretendRides();
        await using var app = new SupportApp(containers) { Rides = rides, Heard = new HeardEvents() };
        var (member, memberId) = SignInMember(app);
        var customer = app.SignIn();
        (await customer.SeeAsync<IReadOnlyList<ComplaintChoice>>("/ride-complaints")).ShouldContain(choice => choice.Key == "wrong_drop_off");

        var asked = await AskAsync(customer, rides.TripId, "wrong_drop_off");

        (asked.Ticket.Kind, asked.Ticket.TripId, asked.Ticket.Complaint).ShouldBe((TicketKind.Ride, rides.TripId, "wrong_drop_off"));
        var (other, _) = SignInMember(app);
        var seen = await ReadAsync(member, asked.Ticket.Id);
        (seen.Ticket.InCharge, seen.Ticket.IsSerious, seen.Ride!.LeftMetresAway).ShouldBe((memberId, false, 300));
        (await ReadAsync(other, asked.Ticket.Id)).Ride.ShouldBeNull();
        var made = app.Heard!.Of<RideComplaintMade>().ShouldHaveSingleItem();
        (made.TripId, made.IsSerious).ShouldBe((rides.TripId, false));
        rides.IsOff = true;
        (await ReadAsync(member, asked.Ticket.Id)).Ride.ShouldBeNull();
    }

    [Fact]
    public async Task Danger_is_answered_first_and_no_daily_limit_stops_it()
    {
        var rides = new PretendRides { IsRider = true };
        await using var app = new SupportApp(containers) { Rides = rides, Heard = new HeardEvents() };
        SignInMember(app);
        var rider = app.SignIn();
        var normal = await AskAsync(rider, rides.TripId, "not_paid");

        for (var count = 0; (await TryAskAsync(rider, rides.TripId, "rude")).Length == 0; count++)
        {
            count.ShouldBeLessThan(100);
        }

        (await TryAskAsync(rider, rides.TripId, "violence_or_threat")).ShouldBe([TicketErrorCodes.TooMany]);
        var danger = await AskAsync(rider, rides.Second, "violence_or_threat");

        danger.Ticket.AnswerBy!.Value.ShouldBeLessThan(normal.Ticket.AnswerBy!.Value);
        app.Heard!.Of<RideComplaintMade>()[^1].IsSerious.ShouldBeTrue();
    }

    [Fact]
    public async Task Only_a_fitting_choice_about_an_own_ride_is_taken()
    {
        var rides = new PretendRides();
        await using var app = new SupportApp(containers) { Rides = rides, Heard = new HeardEvents() };
        var customer = app.SignIn();

        (await TryAskAsync(customer, Guid.NewGuid(), "rude")).ShouldBe([TicketErrorCodes.UnknownRide]);
        (await TryAskAsync(customer, rides.TripId, "not_paid")).ShouldBe([TicketErrorCodes.WrongComplaint]);
        (await TryAskAsync(customer, rides.TripId, "invented")).ShouldBe([TicketErrorCodes.WrongComplaint]);
        (await customer.TryAsync(Own, new StartTicket(Guid.CreateVersion7(), TicketKind.Ride, "Words", false))).ShouldBe([RequestErrorCodes.Required]);
        app.Heard!.Of<RideComplaintMade>().ShouldBeEmpty();
        rides.IsOff = true;

        (await TryAskAsync(customer, rides.TripId, "rude")).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_second_look_goes_once_to_another_member()
    {
        var rides = new PretendRides();
        await using var app = new SupportApp(containers) { Rides = rides, Heard = new HeardEvents() };
        var (first, firstId) = SignInMember(app);
        var customer = app.SignIn();
        var id = (await AskAsync(customer, rides.TripId, "wrong_price")).Ticket.Id;
        (await AgainAsync(customer, id)).ShouldBe([TicketErrorCodes.NoSecondLook]);
        (await first.TryAsync($"{Desk}/name", new ChangeSupportName("Mina"))).ShouldBeEmpty();
        (await first.TryAsync($"{Desk}/answer", new AnswerTicket(id, Guid.CreateVersion7(), "The price is right."))).ShouldBeEmpty();
        (await SeeOwnAsync(customer, id)).Ticket.CanAskAgain.ShouldBeTrue();
        (await AgainAsync(app.SignIn(), id)).ShouldBe([TicketErrorCodes.Unknown]);

        (await AgainAsync(customer, id)).ShouldBeEmpty();

        var waiting = await ReadAsync(first, id);
        (waiting.Ticket.InCharge, waiting.Ticket.IsSecondLook, waiting.Ticket.State).ShouldBe((null, true, TicketState.Open));
        (await first.TryAsync($"{Desk}/give", new GiveTicket(id, firstId))).ShouldBe([TicketErrorCodes.DecidedFirst]);
        var (second, secondId) = SignInMember(app);
        await app.UseAsync(async services =>
        {
            await services.GetRequiredService<TicketWatch>().RunOnceAsync(Token);
            return true;
        });
        (await ReadAsync(second, id)).Ticket.InCharge.ShouldBe(secondId);
        (await second.TryAsync($"{Desk}/name", new ChangeSupportName("Rafi"))).ShouldBeEmpty();
        (await second.TryAsync($"{Desk}/answer", new AnswerTicket(id, Guid.CreateVersion7(), "You get money back."))).ShouldBeEmpty();
        (await SeeOwnAsync(customer, id)).Ticket.CanAskAgain.ShouldBeFalse();
        (await AgainAsync(customer, id)).ShouldBe([TicketErrorCodes.NoSecondLook]);
    }

    [Fact]
    public async Task Nobody_answers_about_their_own_ride()
    {
        var rides = new PretendRides();
        await using var app = new SupportApp(containers) { Rides = rides, Heard = new HeardEvents() };
        var (member, memberId) = SignInMember(app);
        rides.OtherId = memberId;

        var asked = await AskAsync(app.SignIn(), rides.TripId, "rude");

        asked.Ticket.InCharge.ShouldBeNull();
        (await ReadAsync(member, asked.Ticket.Id)).Ticket.InCharge.ShouldBeNull();
        (await member.TryAsync($"{Desk}/give", new GiveTicket(asked.Ticket.Id, memberId))).ShouldBe([TicketErrorCodes.OwnCase]);
        await DutyTests.LeaveAsync(app, memberId);
        (await member.TryAsync($"{Desk}/give", new GiveTicket(asked.Ticket.Id, memberId))).ShouldBeEmpty();
    }

    [Fact]
    public async Task The_safety_line_is_open_during_the_ride_and_for_a_while_after_it()
    {
        var rides = new PretendRides();
        await using var app = new SupportApp(containers) { Rides = rides };
        var customer = app.SignIn();
        var path = $"/safety-line/{rides.TripId}";
        (await customer.SeeAsync<SafetyLine>(path)).ShouldBe(new SafetyLine(true, null, null));
        await app.UseAsync(async services =>
        {
            await services.GetRequiredService<IKnownSettings>().KeepAsync(
                new SettingValueChanged("support", SupportSettings.SafetyLineNumber, "+8801000000009", 2), Token);
            return true;
        });
        (await customer.SeeAsync<SafetyLine>(path)).ShouldBe(new SafetyLine(true, "+8801000000009", null));
        rides.EndedAt = app.Clock.GetUtcNow();

        app.Clock.Move(TimeSpan.FromMinutes(29));
        (await customer.SeeAsync<SafetyLine>(path)).ShouldBe(new SafetyLine(true, "+8801000000009", rides.EndedAt.Value.AddMinutes(30)));
        app.Clock.Move(TimeSpan.FromMinutes(1));

        (await customer.SeeAsync<SafetyLine>(path)).ShouldBe(new SafetyLine(false, null, rides.EndedAt.Value.AddMinutes(30)));
        (await customer.TrySeeAsync($"/safety-line/{Guid.NewGuid()}")).ShouldBe([TicketErrorCodes.UnknownRide]);
        rides.IsOff = true;
        (await customer.SeeAsync<SafetyLine>(path)).IsOpen.ShouldBeTrue();
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "", false)]
    [InlineData(HttpStatusCode.InternalServerError, "", true)]
    [InlineData(HttpStatusCode.OK, "no facts", true)]
    public async Task A_lost_ride_service_never_loses_a_complaint(HttpStatusCode code, string body, bool isKnown)
    {
        using var service = new PretendService(() => new HttpResponseMessage(code) { Content = new StringContent(body, null, "application/json") });
        using var client = new HttpClient(service, false) { BaseAddress = new Uri("http://rides.test") };

        var answer = await new RidesTellFacts(client, NullLogger<RidesTellFacts>.Instance).AskAsync(Guid.NewGuid(), Guid.NewGuid(), Token);

        answer.ShouldBe(new AskedFacts(isKnown, null));
    }

    [Fact]
    public async Task The_facts_come_over_as_they_are()
    {
        var at = DateTimeOffset.UnixEpoch;
        var facts = new TripFacts(
            Guid.NewGuid(), true, null, "Closed", "Bike", at, at, null, at, at, [new FactPlace(10, 11, "Gate")], new FactPlace(12, 13, null), 7,
            "Arrived", 1000, 1100, [new FactPrice("Start", 5000)], 5000, 7000, "Cash", true, false);
        using var service = new PretendService(() => new HttpResponseMessage { Content = JsonContent.Create(facts) });
        using var client = new HttpClient(service, false) { BaseAddress = new Uri("http://rides.test") };

        var read = (await new RidesTellFacts(client, NullLogger<RidesTellFacts>.Instance).AskAsync(facts.TripId, Guid.NewGuid(), Token)).Facts!;

        read.Booked.ShouldBe([new RidePlace(10, 11, "Gate")]);
        read.Price.ShouldBe([new RidePrice("Start", 5000)]);
        (read.IsRider, read.Left, read.LeftMetresAway, read.DrivenMetres, read.ToPayPaisa, read.CustomerSaysPaid, read.RiderSaysPaid)
            .ShouldBe((true, new RidePlace(12, 13, null), 7, 1100, 7000, true, false));
    }

    private static StartTicket Start(Guid trip, string complaint) =>
        new(Guid.CreateVersion7(), TicketKind.Ride, "Something went wrong.", false, new RideQuestion(trip, complaint));

    private static Task<OwnTicket> AskAsync(HttpClient person, Guid trip, string complaint) =>
        person.DoAsync<OwnTicket>(Own, Start(trip, complaint));

    private static Task<string[]> TryAskAsync(HttpClient person, Guid trip, string complaint) => person.TryAsync(Own, Start(trip, complaint));

    private static Task<string[]> AgainAsync(HttpClient person, Guid id) =>
        person.TryAsync($"{Own}/look-again", new AskSecondLook(id, Guid.CreateVersion7(), "Please look again."));

    private static Task<OwnTicket> SeeOwnAsync(HttpClient person, Guid id) => person.SeeAsync<OwnTicket>($"{Own}/{id}");

    private static Task<TicketForTeam> ReadAsync(HttpClient member, Guid id) => member.SeeAsync<TicketForTeam>($"{Desk}/{id}");

    private static (HttpClient Client, Guid Account) SignInMember(SupportApp app)
    {
        var client = app.CreateClient();
        return (client, app.SignedIn.Add(client, [Permissions.AnswerTickets]));
    }

    private sealed class PretendRides : IRideFacts
    {
        public Guid TripId { get; } = Guid.CreateVersion7();

        public Guid Second { get; } = Guid.CreateVersion7();

        public Guid OtherId { get; set; } = Guid.CreateVersion7();

        public bool IsRider { get; init; }

        public bool IsOff { get; set; }

        public DateTimeOffset? EndedAt { get; set; }

        public Task<AskedFacts> AskAsync(Guid tripId, Guid accountId, CancellationToken cancellationToken) => Task.FromResult(
            IsOff ? new AskedFacts(true, null)
            : tripId != TripId && tripId != Second ? new AskedFacts(false, null)
            : new AskedFacts(true, new RideFacts(
                IsRider, OtherId, "Closed", "Bike", DateTimeOffset.UnixEpoch, null, null, null, EndedAt, [], null, 300, null, 1000, null, [], 5000, 5000,
                "Cash", false, false)));
    }

    private sealed class PretendService(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answer());
    }
}
