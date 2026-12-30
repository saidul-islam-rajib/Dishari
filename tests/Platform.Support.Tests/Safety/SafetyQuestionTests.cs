using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Domain;
using Platform.Persistence;
using Platform.Rides.Contracts.Events;
using Platform.Support.Application.Access;
using Platform.Support.Application.Alerts;
using Platform.Support.Application.Safety;
using Platform.Support.Domain.Alerts;
using Platform.Support.Domain.Safety;
using Platform.Support.Infrastructure.Contacts;
using Platform.Support.Infrastructure.Persistence;
using Platform.Support.Infrastructure.Safety;
using Platform.Support.Tests.Running;
using Platform.Testing;
using Platform.Tracking.Contracts.Events;

namespace Platform.Support.Tests.Safety;

public sealed class SafetyQuestionTests(Containers containers)
{
    private const string Path = "/safety-question";
    private const string Desk = "/admin/alerts";
    private const string Number = "+8801711111111";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Both_are_asked_once_and_an_okay_of_the_customer_ends_it()
    {
        await using var app = new SupportApp(containers);
        using var ride = await AskedAsync(app);
        await ride.HearAsync<UnusualTripConsumer, TripLooksUnusual>(ride.Doubt);

        (await QuestionsAsync(app)).ShouldBe(2);
        var question = (await ReadAsync(ride.Customer))!;
        (question.TripId, question.Reason, question.AnswerBy - question.AskedAt).ShouldBe((ride.Doubt.TripId, SafetyReason.LongStop, TimeSpan.FromSeconds(120)));
        (await ReadAsync(ride.Rider)).ShouldNotBeNull().Id.ShouldNotBe(question.Id);
        await AnswerAsync(ride.Customer, question.Id, SafetyAnswer.Okay);

        (await ReadAsync(ride.Customer)).ShouldBeNull();
        await WaitAsync(app, 300);
        (await ride.Team.SeeAsync<AlertRow[]>(Desk)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_silent_customer_reaches_the_team_with_the_place(bool wasSeen)
    {
        await using var app = new SupportApp(containers);
        using var ride = await AskedAsync(app);
        var question = (await ReadAsync(ride.Customer))!;
        await AnswerAsync(ride.Rider, (await ReadAsync(ride.Rider))!.Id, SafetyAnswer.Okay);

        if (wasSeen)
        {
            (await ride.Customer.TryAsync($"{Path}/seen", new SeeSafetyQuestion(question.Id))).ShouldBeEmpty();
        }

        await WaitAsync(app, 100);
        (await ride.Team.SeeAsync<AlertRow[]>(Desk)).ShouldBeEmpty();
        await WaitAsync(app, 30);
        await WaitAsync(app, 30);

        var row = (await ride.Team.SeeAsync<AlertRow[]>(Desk)).ShouldHaveSingleItem();
        (row.Id, row.Source, row.State).ShouldBe((question.Id, AlertSource.Ride, AlertState.Open));
        var alert = await TakeAsync(ride.Team, row.Id);
        (alert.Place!.Latitude, alert.Number).ShouldBe((ride.Doubt.Latitude, wasSeen ? Number : null));
        (alert.Question!.IsCustomer, alert.Question.SeenAt is not null, alert.Question.Answer).ShouldBe((true, wasSeen, null));
        await AnswerAsync(ride.Customer, question.Id, SafetyAnswer.Okay);
        (await ride.Team.SeeAsync<AlertForTeam>($"{Desk}/{row.Id}")).Question!.Answer.ShouldBe(SafetyAnswer.Okay);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Whoever_says_that_something_is_wrong_gets_the_team_at_once(bool isCustomer)
    {
        await using var app = new SupportApp(containers);
        using var ride = await AskedAsync(app);
        var person = isCustomer ? ride.Customer : ride.Rider;
        var question = (await ReadAsync(person))!;

        await AnswerAsync(person, question.Id, SafetyAnswer.NotOkay);
        await AnswerAsync(person, question.Id, SafetyAnswer.NotOkay);

        (await ride.Team.SeeAsync<AlertRow[]>(Desk)).ShouldHaveSingleItem().Id.ShouldBe(question.Id);
        var alert = await TakeAsync(ride.Team, question.Id);
        (alert.Number, alert.Question!.IsCustomer, alert.Question.Answer).ShouldBe((Number, isCustomer, SafetyAnswer.NotOkay));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_ride_that_ended_where_it_should_asks_no_more(bool isEarly)
    {
        await using var app = new SupportApp(containers);
        using var ride = await AskedAsync(app);

        await ride.HearAsync<RideFinishedConsumer, TripFinished>(
            new TripFinished(ride.Doubt.TripId, ride.Doubt.CustomerId, ride.Doubt.RiderId, 1000, isEarly, app.Clock.GetUtcNow()));
        await WaitAsync(app, 130);

        (await ReadAsync(ride.Customer) is not null).ShouldBe(isEarly);
        (await ride.Team.SeeAsync<AlertRow[]>(Desk)).Length.ShouldBe(isEarly ? 1 : 0);
    }

    [Fact]
    public async Task Nobody_answers_for_somebody_else_and_no_phone_invents_such_an_alert()
    {
        await using var app = new SupportApp(containers);
        using var ride = await AskedAsync(app);
        using var guest = app.CreateClient();
        var question = (await ReadAsync(ride.Customer))!;
        var answer = new AnswerSafetyQuestion(question.Id, SafetyAnswer.Okay, "en");

        (await ride.Rider.TryAsync($"{Path}/answer", answer)).ShouldBe([SafetyErrorCodes.Unknown]);
        (await ride.Rider.TryAsync($"{Path}/seen", new SeeSafetyQuestion(question.Id))).ShouldBe([SafetyErrorCodes.Unknown]);
        (await ride.Customer.TryAsync($"{Path}/answer", answer with { Language = null })).ShouldNotBeEmpty();
        (await guest.TryAsync($"{Path}/answer", answer)).ShouldBe([RequestErrorCodes.SignInRequired]);
        (await guest.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ride.Customer.TryAsync("/alerts", new RaiseAlert(Guid.CreateVersion7(), AlertSource.Ride, app.Clock.GetUtcNow(), null, "en", null)))
            .ShouldBe([RequestErrorCodes.WrongFormat]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Old_questions_and_those_of_deleted_people_are_deleted(bool isOld)
    {
        await using var app = new SupportApp(containers);
        using var ride = await AskedAsync(app);

        if (isOld)
        {
            app.Clock.Move(TimeSpan.FromDays(91));
            await app.UseAsync(async services =>
            {
                foreach (var cleaner in services.GetServices<ICleaner>())
                {
                    await cleaner.CleanAsync(Token);
                }

                return true;
            });
        }
        else
        {
            await ride.HearAsync<LeavingConsumer, AccountDeleted>(new AccountDeleted(ride.Doubt.CustomerId, app.Clock.GetUtcNow()));
        }

        (await QuestionsAsync(app)).ShouldBe(isOld ? 0 : 1);
    }

    private static async Task<SafetyQuestionView?> ReadAsync(HttpClient person) => (await person.SeeAsync<OpenSafetyQuestion>(Path)).Question;

    private static async Task AnswerAsync(HttpClient person, Guid id, SafetyAnswer answer) =>
        (await person.TryAsync($"{Path}/answer", new AnswerSafetyQuestion(id, answer, "en"))).ShouldBeEmpty();

    private static async Task<AlertForTeam> TakeAsync(HttpClient team, Guid id)
    {
        (await team.TryAsync($"{Desk}/take", new TakeAlert(id, TakesOver: false))).ShouldBeEmpty();
        return await team.SeeAsync<AlertForTeam>($"{Desk}/{id}");
    }

    private static async Task WaitAsync(SupportApp app, int seconds)
    {
        app.Clock.Move(TimeSpan.FromSeconds(seconds));
        await app.UseAsync(async services =>
        {
            await services.GetRequiredService<SafetySilence>().LookAsync(Token);
            return true;
        });
    }

    private static Task<int> QuestionsAsync(SupportApp app) =>
        app.UseAsync(services => services.GetRequiredService<SupportContext>().Set<SafetyQuestion>().CountAsync(Token));

    private static async Task<AskedRide> AskedAsync(SupportApp app)
    {
        var ride = new AskedRide(app);
        await ride.HearAsync<UnusualTripConsumer, TripLooksUnusual>(ride.Doubt);
        return ride;
    }

    private sealed class AskedRide : IDisposable
    {
        private readonly SupportApp _app;

        public AskedRide(SupportApp app)
        {
            _app = app;
            (Customer, Rider, Team) = (app.CreateClient(), app.CreateClient(), app.CreateClient());
            app.SignedIn.Add(Team, Permissions.AnswerAlerts);
            Doubt = new TripLooksUnusual(
                Guid.CreateVersion7(),
                Guid.CreateVersion7(),
                app.SignedIn.Add(Customer),
                app.SignedIn.Add(Rider),
                TripDoubt.LongStop,
                23.02,
                90,
                5,
                app.Clock.GetUtcNow());
            PretendSignIn.GiveNumber(Customer, Number);
            PretendSignIn.GiveNumber(Rider, Number);
        }

        public HttpClient Customer { get; }

        public HttpClient Rider { get; }

        public HttpClient Team { get; }

        public TripLooksUnusual Doubt { get; }

        public Task HearAsync<TConsumer, TEvent>(TEvent message)
            where TConsumer : IEventConsumer<TEvent>
            where TEvent : class =>
            _app.UseAsync(services => services.GetRequiredService<IUnitOfWork>().ExecuteAsync(
                async token =>
                {
                    await ActivatorUtilities.CreateInstance<TConsumer>(services).HandleAsync(message, token);
                    return Result.Success(true);
                },
                keepChangesOnFailure: false,
                Token));

        public void Dispose()
        {
            Customer.Dispose();
            Rider.Dispose();
            Team.Dispose();
        }
    }
}
