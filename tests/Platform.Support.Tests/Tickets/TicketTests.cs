using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Persistence;
using Platform.Support.Application.Access;
using Platform.Support.Application.Alerts;
using Platform.Support.Application.Tickets;
using Platform.Support.Contracts.Events;
using Platform.Support.Domain.Tickets;
using Platform.Support.Infrastructure.Persistence;
using Platform.Support.Infrastructure.Tickets;
using Platform.Support.Tests.Alerts;
using Platform.Support.Tests.Running;
using Platform.Testing;

namespace Platform.Support.Tests.Tickets;

public sealed class TicketTests(Containers containers)
{
    private const string Own = "/tickets";
    private const string Desk = "/admin/tickets";
    private const string Number = "+8801711111111";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_question_reaches_a_named_person_and_the_answer_comes_back()
    {
        var heard = new HeardEvents();
        await using var app = new SupportApp(containers) { Heard = heard };
        var (member, memberId) = SignInMember(app);
        var rider = SignInRider(app);
        await DoAsync(member, $"{Desk}/name", new ChangeSupportName(" Mina "));

        var asked = await AskAsync(rider, wantsCall: true);

        asked.Ticket.State.ShouldBe(TicketState.Open);
        asked.Ticket.InCharge.ShouldBe("Mina");
        asked.Ticket.Number.ShouldBeGreaterThan(1000);
        asked.Ticket.AnswerBy!.Value.ShouldBeGreaterThan(app.Clock.GetUtcNow());
        asked.Messages.Single().Text.ShouldBe("The map is wrong.");
        var seen = await ReadAsync(member, asked.Ticket.Id);
        seen.Ticket.InCharge.ShouldBe(memberId);
        seen.PhoneNumber.ShouldBe(Number);
        seen.Steps.Single().Kind.ShouldBe(TicketStepKind.Given);

        app.Clock.Move(TimeSpan.FromMinutes(1));
        await DoAsync(member, $"{Desk}/call", new NoteTicketCall(asked.Ticket.Id));
        var answer = new AnswerTicket(asked.Ticket.Id, Guid.CreateVersion7(), " Thank you, it is fixed. ");
        await DoAsync(member, $"{Desk}/answer", answer);
        await DoAsync(member, $"{Desk}/answer", answer);

        heard.Of<TicketAnswered>().ShouldHaveSingleItem().TicketId.ShouldBe(asked.Ticket.Id);
        var own = await ReadOwnAsync(rider, asked.Ticket.Id);
        own.Ticket.State.ShouldBe(TicketState.Answered);
        own.Ticket.AnswerBy.ShouldBeNull();
        own.Messages.Select(message => (message.IsFromTeam, message.Name, message.Text)).ShouldBe(
            [(false, null, "The map is wrong."), (true, "Mina", "Thank you, it is fixed.")]);
        (await ReadAsync(member, asked.Ticket.Id)).Steps[^1].Kind.ShouldBe(TicketStepKind.Called);
        var listed = (await rider.GetFromJsonAsync<OwnTicket[]>(Own, Responses.Format, Token))!.Single();
        listed.Ticket.ShouldBe(own.Ticket);
        listed.Messages.ShouldBe(own.Messages);
    }

    [Fact]
    public async Task Sending_the_same_question_again_changes_nothing()
    {
        await using var app = new SupportApp(containers);
        SignInMember(app);
        var rider = SignInRider(app);
        var start = Start();

        var first = await (await SendAsync(rider, Own, start)).ReadAsync<OwnTicket>();
        var second = await (await SendAsync(rider, Own, start)).ReadAsync<OwnTicket>();
        var write = new WriteToSupport(start.Id, Guid.CreateVersion7(), "One more thing");
        await DoAsync(rider, $"{Own}/write", write);
        await DoAsync(rider, $"{Own}/write", write);

        second.Ticket.Number.ShouldBe(first.Ticket.Number);
        (await ReadOwnAsync(rider, start.Id)).Messages.Count.ShouldBe(2);
        (await CodesAsync(SignInRider(app), Own, start)).ShouldBe([TicketErrorCodes.Unknown]);
        var other = await AskAsync(rider);
        (await CodesAsync(rider, $"{Own}/write", write with { Id = other.Ticket.Id })).ShouldBe([TicketErrorCodes.Unknown]);
    }

    [Fact]
    public async Task New_tickets_go_to_the_person_on_duty_with_the_fewest_open_ones()
    {
        await using var app = new SupportApp(containers);
        var (first, firstId) = SignInMember(app, Permissions.AnswerAlerts);
        var (second, secondId) = SignInMember(app, Permissions.AnswerAlerts);
        var (_, awayId) = SignInMember(app);
        await DoAsync(first, "/admin/duty/begin", new BeginDuty("en"));
        await DoAsync(second, "/admin/duty/begin", new BeginDuty("en"));
        var rider = SignInRider(app);

        for (var count = 0; count < 4; count++)
        {
            await AskAsync(rider);
        }

        var members = await first.GetFromJsonAsync<TicketMember[]>($"{Desk}/members", Responses.Format, Token);
        members!.ToDictionary(member => member.AccountId, member => (member.Open, member.IsOnDuty)).ShouldBe(
            new Dictionary<Guid, (int, bool)> { [firstId] = (2, true), [secondId] = (2, true), [awayId] = (0, false) },
            ignoreOrder: true);
    }

    [Fact]
    public async Task Without_anybody_on_duty_a_ticket_still_has_a_person_and_moves_when_the_right_is_lost()
    {
        await using var app = new SupportApp(containers);
        var rider = SignInRider(app);
        var lonely = await AskAsync(rider);
        await WatchAsync(app);
        (await ReadPersonAsync(app, lonely.Ticket.Id)).ShouldBeNull();

        var (_, firstId) = SignInMember(app);
        await WatchAsync(app);
        (await ReadPersonAsync(app, lonely.Ticket.Id)).ShouldBe(firstId);
        (await ReadPersonAsync(app, (await AskAsync(rider)).Ticket.Id)).ShouldBe(firstId);

        app.SignedIn.Change(firstId);
        var (second, secondId) = SignInMember(app);
        await WatchAsync(app);
        await WatchAsync(app);

        var moved = await ReadAsync(second, lonely.Ticket.Id);
        moved.Ticket.InCharge.ShouldBe(secondId);
        moved.Steps.Select(step => step.To).ShouldBe([firstId, secondId]);
    }

    [Fact]
    public async Task A_late_ticket_goes_to_a_senior_once()
    {
        await using var app = new SupportApp(containers);
        var (member, _) = SignInMember(app);
        var rider = SignInRider(app);
        var asked = await AskAsync(rider);
        var hurt = await AskAsync(rider, TicketKind.Hurt);
        var (senior, seniorId) = SignInMember(app, Permissions.LeadTickets);

        app.Clock.Move(TimeSpan.FromMinutes(31));
        await WatchAsync(app);
        (await ReadAsync(senior, asked.Ticket.Id)).Ticket.IsLate.ShouldBeFalse();
        var late = await ReadAsync(senior, hurt.Ticket.Id);
        late.Ticket.IsLate.ShouldBeTrue();
        late.Ticket.InCharge.ShouldBe(seniorId);
        late.Steps[^1].Kind.ShouldBe(TicketStepKind.PassedOnLate);

        app.Clock.Move(TimeSpan.FromDays(2));
        await WatchAsync(app);
        await WatchAsync(app);
        var both = await member.GetFromJsonAsync<TicketRow[]>(Desk, Responses.Format, Token);
        both!.Select(ticket => (ticket.Id, ticket.IsLate, ticket.InCharge)).ShouldBe(
            [(hurt.Ticket.Id, true, seniorId), (asked.Ticket.Id, true, seniorId)]);
        (await ReadAsync(senior, hurt.Ticket.Id)).Steps.Count(step => step.Kind == TicketStepKind.PassedOnLate).ShouldBe(1);
    }

    [Fact]
    public async Task A_late_ticket_without_a_senior_stays_with_its_person()
    {
        await using var app = new SupportApp(containers);
        var (member, memberId) = SignInMember(app);
        var asked = await AskAsync(SignInRider(app));
        app.Clock.Move(TimeSpan.FromDays(2));
        await WatchAsync(app);

        var late = await ReadAsync(member, asked.Ticket.Id);
        late.Ticket.InCharge.ShouldBe(memberId);
        late.Steps[^1].Kind.ShouldBe(TicketStepKind.PassedOnLate);
    }

    [Fact]
    public async Task A_closed_ticket_opens_again_when_the_rider_writes_and_only_for_some_days()
    {
        await using var app = new SupportApp(containers);
        var (member, memberId) = SignInMember(app);
        var rider = SignInRider(app);
        var id = (await AskAsync(rider)).Ticket.Id;
        await DoAsync(member, $"{Desk}/close", new CloseTicket(id));
        (await ReadOwnAsync(rider, id)).Ticket.State.ShouldBe(TicketState.Closed);

        app.Clock.Move(TimeSpan.FromDays(29));
        await DoAsync(rider, $"{Own}/write", new WriteToSupport(id, Guid.CreateVersion7(), "It is back"));
        var again = await ReadAsync(member, id);
        again.Ticket.State.ShouldBe(TicketState.Open);
        again.Ticket.InCharge.ShouldBe(memberId);
        again.Ticket.IsLate.ShouldBeFalse();
        again.Steps[^1].ShouldSatisfyAllConditions(
            step => step.Kind.ShouldBe(TicketStepKind.OpenedAgain), step => step.IsByRider.ShouldBeTrue());

        await DoAsync(rider, $"{Own}/close", new CloseOwnTicket(id));
        await DoAsync(rider, $"{Own}/close", new CloseOwnTicket(id));
        (await ReadAsync(member, id)).Steps.Count(step => step.Kind == TicketStepKind.Closed).ShouldBe(2);
        app.Clock.Move(TimeSpan.FromDays(31));
        (await ReadOwnAsync(rider, id)).Ticket.CanGoOn.ShouldBeFalse();
        (await CodesAsync(rider, $"{Own}/write", new WriteToSupport(id, Guid.CreateVersion7(), "Hello")))
            .ShouldBe([TicketErrorCodes.Closed]);
    }

    [Fact]
    public async Task A_flood_is_stopped_and_the_next_day_works_again()
    {
        await using var app = new SupportApp(containers);
        var rider = SignInRider(app);
        var asked = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => SendAsync(rider, Own, Start())));

        asked.Count(answer => answer.IsSuccessStatusCode).ShouldBe(5);
        asked.Count(answer => answer.StatusCode == HttpStatusCode.TooManyRequests).ShouldBe(3);
        (await CodesAsync(rider, Own, Start())).ShouldBe([TicketErrorCodes.TooMany]);
        var id = (await rider.GetFromJsonAsync<OwnTicket[]>(Own, Responses.Format, Token))![0].Ticket.Id;

        for (var count = 0; count < 45; count++)
        {
            await DoAsync(rider, $"{Own}/write", new WriteToSupport(id, Guid.CreateVersion7(), "More"));
        }

        (await CodesAsync(rider, $"{Own}/write", new WriteToSupport(id, Guid.CreateVersion7(), "More")))
            .ShouldBe([TicketErrorCodes.TooManyMessages]);
        app.Clock.Move(TimeSpan.FromDays(1.1));
        await AskAsync(rider);
    }

    [Fact]
    public async Task Only_the_person_in_charge_answers_and_sees_the_number_until_it_is_given_on()
    {
        await using var app = new SupportApp(containers);
        var (first, firstId) = SignInMember(app);
        var rider = SignInRider(app);
        var id = (await AskAsync(rider, wantsCall: true)).Ticket.Id;
        var (second, secondId) = SignInMember(app);

        (await ReadAsync(second, id)).PhoneNumber.ShouldBeNull();
        (await CodesAsync(second, $"{Desk}/answer", new AnswerTicket(id, Guid.CreateVersion7(), "Hi"))).ShouldBe([TicketErrorCodes.NotYours]);
        (await CodesAsync(second, $"{Desk}/call", new NoteTicketCall(id))).ShouldBe([TicketErrorCodes.NotYours]);
        (await CodesAsync(second, $"{Desk}/close", new CloseTicket(id))).ShouldBe([TicketErrorCodes.NotYours]);
        (await CodesAsync(first, $"{Desk}/answer", new AnswerTicket(id, Guid.CreateVersion7(), "Hi"))).ShouldBe([TicketErrorCodes.NameNeeded]);
        (await CodesAsync(first, $"{Desk}/give", new GiveTicket(id, Guid.NewGuid()))).ShouldBe([TicketErrorCodes.UnknownMember]);

        await DoAsync(first, $"{Desk}/give", new GiveTicket(id, secondId));
        await DoAsync(first, $"{Desk}/give", new GiveTicket(id, secondId));

        var given = await ReadAsync(second, id);
        given.PhoneNumber.ShouldBe(Number);
        given.Steps.Count.ShouldBe(2);
        given.Steps[^1].ShouldSatisfyAllConditions(step => step.By.ShouldBe(firstId), step => step.To.ShouldBe(secondId));
        await DoAsync(second, $"{Desk}/close", new CloseTicket(id));
        (await ReadAsync(second, id)).PhoneNumber.ShouldBeNull();
        (await CodesAsync(second, $"{Desk}/give", new GiveTicket(id, firstId))).ShouldBe([TicketErrorCodes.Closed]);
        (await CodesAsync(second, $"{Desk}/close", new CloseTicket(id))).ShouldBe([TicketErrorCodes.Closed]);
    }

    [Fact]
    public async Task Wrong_requests_and_strangers_are_refused()
    {
        await using var app = new SupportApp(containers);
        var (member, _) = SignInMember(app);
        var rider = SignInRider(app);
        var id = (await AskAsync(rider)).Ticket.Id;
        var stranger = app.SignIn();
        var longest = new string('a', TicketText.Longest);

        (await CodesAsync(rider, Own, Start() with { Id = Guid.Empty })).ShouldBe([RequestErrorCodes.Required]);
        (await CodesAsync(rider, Own, Start() with { Kind = (TicketKind)99 })).ShouldBe([RequestErrorCodes.WrongFormat]);
        (await CodesAsync(rider, Own, Start() with { Text = " " })).ShouldBe([RequestErrorCodes.Required]);
        (await CodesAsync(rider, Own, Start() with { Text = longest + "a" })).ShouldBe([RequestErrorCodes.TooLong]);
        (await SendAsync(rider, Own, Start() with { Text = longest })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await CodesAsync(stranger, Own, Start() with { WantsCall = true })).ShouldBe([TicketErrorCodes.NumberNeeded]);
        (await CodesAsync(rider, $"{Own}/write", new WriteToSupport(id, Guid.Empty, "a"))).ShouldBe([RequestErrorCodes.Required]);
        (await CodesAsync(stranger, $"{Own}/write", new WriteToSupport(id, Guid.NewGuid(), "a"))).ShouldBe([TicketErrorCodes.Unknown]);
        (await CodesAsync(stranger, $"{Own}/close", new CloseOwnTicket(id))).ShouldBe([TicketErrorCodes.Unknown]);
        (await stranger.GetAsync($"{Own}/{id}", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await app.CreateClient().GetAsync(Own, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        await DoAsync(member, $"{Desk}/name", new ChangeSupportName("Mina"));
        await DoAsync(member, $"{Desk}/name", new ChangeSupportName("Mina R."));
        (await CodesAsync(member, $"{Desk}/name", new ChangeSupportName(" "))).ShouldBe([RequestErrorCodes.Required]);
        (await CodesAsync(member, $"{Desk}/name", new ChangeSupportName(new string('a', 61)))).ShouldBe([RequestErrorCodes.TooLong]);
        (await CodesAsync(member, $"{Desk}/answer", new AnswerTicket(id, Guid.Empty, "a"))).ShouldBe([RequestErrorCodes.Required]);
        (await CodesAsync(member, $"{Desk}/answer", new AnswerTicket(id, id, "a"))).ShouldBeEmpty();
        var other = (await AskAsync(rider)).Ticket.Id;
        (await CodesAsync(member, $"{Desk}/answer", new AnswerTicket(other, id, "a"))).ShouldBe([TicketErrorCodes.Unknown]);

        foreach (var (path, body) in new (string, object)[]
        {
            ("answer", new AnswerTicket(Guid.NewGuid(), Guid.NewGuid(), "a")),
            ("call", new NoteTicketCall(Guid.NewGuid())),
            ("close", new CloseTicket(Guid.NewGuid())),
            ("give", new GiveTicket(Guid.NewGuid(), Guid.NewGuid())),
        })
        {
            (await CodesAsync(member, $"{Desk}/{path}", body)).ShouldBe([TicketErrorCodes.Unknown]);
        }

        (await member.GetAsync($"{Desk}/{Guid.NewGuid()}", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        foreach (var path in (string[])[Desk, $"{Desk}/{id}", $"{Desk}/members"])
        {
            (await rider.GetAsync(path, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [Fact]
    public async Task Old_tickets_and_those_of_deleted_accounts_go_but_an_open_case_stays()
    {
        await using var app = new SupportApp(containers);
        var (member, memberId) = SignInMember(app);
        await DoAsync(member, $"{Desk}/name", new ChangeSupportName("Mina"));
        var rider = app.CreateClient();
        var account = app.SignedIn.Add(rider);
        var open = (await AskAsync(rider)).Ticket.Id;
        var closed = (await AskAsync(rider)).Ticket.Id;
        var old = (await AskAsync(SignInRider(app))).Ticket.Id;
        await DoAsync(member, $"{Desk}/close", new CloseTicket(closed));
        await DoAsync(member, $"{Desk}/close", new CloseTicket(old));

        await DutyTests.LeaveAsync(app, account);
        await DutyTests.LeaveAsync(app, memberId);
        (await member.GetAsync($"{Desk}/{closed}", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await CleanAsync();
        (await ReadAsync(member, open)).Ticket.State.ShouldBe(TicketState.Open);
        (await member.GetFromJsonAsync<TicketMember[]>($"{Desk}/members", Responses.Format, Token))!.Single().Name.ShouldBeNull();
        await DoAsync(member, $"{Desk}/close", new CloseTicket(open));
        await CleanAsync();
        (await member.GetAsync($"{Desk}/{open}", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(member, old)).Ticket.State.ShouldBe(TicketState.Closed);
        app.Clock.Move(TimeSpan.FromDays(366));
        await CleanAsync();
        (await member.GetAsync($"{Desk}/{old}", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        Task CleanAsync() => app.Services.GetRequiredService<CleaningService>().RunOnceAsync(Token);
    }

    private static StartTicket Start() => new(Guid.CreateVersion7(), TicketKind.App, " The map is wrong. ", WantsCall: false);

    private static async Task<OwnTicket> AskAsync(HttpClient rider, TicketKind kind = TicketKind.App, bool wantsCall = false) =>
        await (await SendAsync(rider, Own, Start() with { Kind = kind, WantsCall = wantsCall })).ReadAsync<OwnTicket>();

    private static HttpClient SignInRider(SupportApp app)
    {
        var client = app.SignIn();
        PretendSignIn.GiveNumber(client, Number);
        return client;
    }

    private static (HttpClient Client, Guid Account) SignInMember(SupportApp app, params string[] more)
    {
        var client = app.CreateClient();
        return (client, app.SignedIn.Add(client, [Permissions.AnswerTickets, .. more]));
    }

    private static Task WatchAsync(SupportApp app) => app.Services.GetRequiredService<TicketWatch>().RunOnceAsync(Token);

    private static Task<Guid?> ReadPersonAsync(SupportApp app, Guid id) => app.UseAsync(async services =>
        (await services.GetRequiredService<SupportContext>().Set<SupportTicket>().AsNoTracking()
            .SingleAsync(ticket => ticket.Id == new SupportTicketId(id), Token)).InCharge);

    private static async Task<TicketForTeam> ReadAsync(HttpClient member, Guid id) =>
        (await member.GetFromJsonAsync<TicketForTeam>($"{Desk}/{id}", Responses.Format, Token))!;

    private static async Task<OwnTicket> ReadOwnAsync(HttpClient rider, Guid id) =>
        (await rider.GetFromJsonAsync<OwnTicket>($"{Own}/{id}", Responses.Format, Token))!;

    private static async Task<string[]> CodesAsync(HttpClient client, string path, object body)
    {
        using var answer = await SendAsync(client, path, body);
        return answer.IsSuccessStatusCode ? [] : [.. await answer.ReadCodesAsync()];
    }

    private static async Task DoAsync(HttpClient client, string path, object body)
    {
        using var answer = await SendAsync(client, path, body);
        answer.IsSuccessStatusCode.ShouldBeTrue(await answer.Content.ReadAsStringAsync(Token));
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string path, object body) =>
        client.PostAsJsonAsync(path, body, Responses.Format, Token);
}
