using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Domain;
using Platform.Messages;
using Platform.Persistence;
using Platform.Rides.Contracts.Events;
using Platform.Support.Application.Contacts;
using Platform.Support.Application.Sharing;
using Platform.Support.Contracts.Events;
using Platform.Support.Domain.Contacts;
using Platform.Support.Domain.Sharing;
using Platform.Support.Infrastructure.Contacts;
using Platform.Support.Infrastructure.Persistence;
using Platform.Support.Infrastructure.Sharing;
using Platform.Support.Tests.Running;
using Platform.Testing;

namespace Platform.Support.Tests.Sharing;

public sealed partial class RideSharingTests(Containers containers)
{
    private const string Path = "/ride-sharing";
    private const string Sister = "+8801722222222";
    private static readonly DateTimeOffset _night = new(2027, 1, 1, 16, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _noon = new(2027, 1, 1, 6, 0, 0, TimeSpan.Zero);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(21, 6, 21, true)]
    [InlineData(21, 6, 2, true)]
    [InlineData(21, 6, 6, false)]
    [InlineData(21, 6, 20, false)]
    [InlineData(9, 17, 9, true)]
    [InlineData(9, 17, 17, false)]
    [InlineData(5, 5, 12, true)]
    public void Hours_can_go_past_midnight(int from, int to, int hour, bool expected) =>
        new ShareHours(from, to).Contains(hour).ShouldBe(expected);

    [Fact]
    public async Task Nobody_is_asked_twice_and_nothing_is_shared_before_a_yes()
    {
        await using var app = Open(out var heard);
        using var customer = SignIn(app, out var account);

        var first = await customer.SeeAsync<ShareChoiceView>(Path);
        (first.WasAsked, first.FromHour, first.ToHour, first.ContactIds.Count).ShouldBe((false, 21, 6, 0));
        await StartAsync(app, account, _night);
        await ChooseAsync(customer, new ChooseSharing(false, false, 21, 6, null, "en"));

        (await customer.SeeAsync<ShareChoiceView>(Path)).WasAsked.ShouldBeTrue();
        await StartAsync(app, account, _night);
        heard.Of<TripShareWanted>().ShouldBeEmpty();
    }

    [Fact]
    public async Task A_night_ride_reaches_the_chosen_person_with_a_link_that_only_they_know()
    {
        await using var app = Open(out var heard);
        using var customer = SignIn(app, out var account);
        var sister = await AddContactAsync(app, customer);
        await ChooseAsync(customer, new ChooseSharing(true, false, 21, 6, [sister], "en"));

        await StartAsync(app, account, _noon);
        heard.Of<TripShareWanted>().ShouldBeEmpty();
        var trip = await StartAsync(app, account, _night);
        await StartAsync(app, account, _night, trip);

        var wanted = heard.Of<TripShareWanted>().ShouldHaveSingleItem();
        (wanted.TripId, wanted.AccountId).ShouldBe((trip, account));
        await SendAsync(app, wanted.ShareId);
        await SendAsync(app, wanted.ShareId);
        var text = app.Services.GetRequiredService<PretendInbox>().Messages.Where(message => message.Text.Contains(SupportApp.RidePage, StringComparison.Ordinal))
            .ShouldHaveSingleItem().Text;
        Convert.ToBase64String(LinkCode.Hash(Link().Match(text).Groups[1].Value)).ShouldBe(wanted.CodeHash);
        text.ShouldContain(SupportApp.StopPage);
        (await app.UseAsync(services => services.GetRequiredService<SupportContext>().Set<ShareMessage>().AsNoTracking().SingleAsync(Token)))
            .CodeContent.ShouldBeEmpty();
    }

    [Fact]
    public async Task Every_ride_can_be_shared_and_a_contact_who_said_no_gets_nothing()
    {
        await using var app = Open(out var heard);
        using var customer = SignIn(app, out var account);
        var sister = await AddContactAsync(app, customer);
        await ChooseAsync(customer, new ChooseSharing(true, true, 21, 6, [sister], "en"));
        await StartAsync(app, account, _noon);
        var share = heard.Of<TripShareWanted>().ShouldHaveSingleItem();

        await app.UseAsync(async services =>
        {
            await services.GetRequiredService<SupportContext>().Set<EmergencyContact>()
                .ExecuteUpdateAsync(change => change.SetProperty(contact => contact.State, ContactState.Stopped), Token);
            return true;
        });
        await SendAsync(app, share.ShareId);
        await StartAsync(app, account, _noon);

        heard.Of<TripShareWanted>().Count.ShouldBe(1);
        app.Services.GetRequiredService<PretendInbox>().Messages.ShouldNotContain(message => message.Text.Contains(SupportApp.RidePage, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Only_people_who_agreed_can_be_chosen()
    {
        await using var app = Open(out _);
        using var customer = SignIn(app, out _);
        using var guest = app.CreateClient();
        var wish = new ChooseSharing(true, false, 21, 6, [Guid.CreateVersion7()], "en");

        (await TryAsync(customer, wish)).ShouldBe([ShareChoiceErrorCodes.NotAgreed]);
        (await TryAsync(customer, wish with { ContactIds = [.. Enumerable.Range(0, 4).Select(_ => Guid.CreateVersion7())] }))
            .ShouldBe([ShareChoiceErrorCodes.TooMany]);
        (await TryAsync(customer, wish with { ContactIds = null })).ShouldBe([RequestErrorCodes.Required]);
        (await TryAsync(customer, wish with { FromHour = 24, IsOn = false })).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await TryAsync(customer, wish with { ToHour = -1, IsOn = false })).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await TryAsync(guest, wish)).ShouldBe([RequestErrorCodes.SignInRequired]);
    }

    [Fact]
    public async Task Old_records_and_deleted_people_are_forgotten()
    {
        await using var app = Open(out _);
        using var customer = SignIn(app, out var account);
        var sister = await AddContactAsync(app, customer);
        await ChooseAsync(customer, new ChooseSharing(true, true, 21, 6, [sister], "en"));
        await StartAsync(app, account, _noon);

        app.Clock.Move(TimeSpan.FromDays(31));
        await app.UseAsync(async services =>
        {
            foreach (var cleaner in services.GetServices<ICleaner>())
            {
                await cleaner.CleanAsync(Token);
            }

            return true;
        });
        (await app.UseAsync(services => services.GetRequiredService<SupportContext>().Set<ShareMessage>().CountAsync(Token))).ShouldBe(0);

        await HearAsync<LeavingConsumer, AccountDeleted>(app, new AccountDeleted(account, app.Clock.GetUtcNow()));
        (await app.UseAsync(services => services.GetRequiredService<SupportContext>().Set<ShareChoice>().CountAsync(Token))).ShouldBe(0);
    }

    [GeneratedRegex("/ride#(\\w+)")]
    private static partial Regex Link();

    private static HttpClient SignIn(SupportApp app, out Guid account)
    {
        var client = app.CreateClient();
        account = app.SignedIn.Add(client);
        PretendSignIn.GiveNumber(client, "+8801711111111");
        return client;
    }

    private static async Task<Guid> AddContactAsync(SupportApp app, HttpClient customer)
    {
        var id = Guid.CreateVersion7();
        await customer.DoAsync<ContactView>("/contacts", new AskContact(id, "Sister", Sister, "en"));
        await app.UseAsync(async services =>
        {
            await services.GetRequiredService<SupportContext>().Set<EmergencyContact>()
                .ExecuteUpdateAsync(change => change.SetProperty(contact => contact.State, ContactState.Agreed), Token);
            return true;
        });
        return id;
    }

    private static async Task ChooseAsync(HttpClient customer, ChooseSharing wish) => (await TryAsync(customer, wish)).ShouldBeEmpty();

    private static async Task<string[]> TryAsync(HttpClient customer, ChooseSharing wish)
    {
        using var answer = await customer.PutAsJsonAsync(Path, wish, Token);
        return answer.StatusCode == HttpStatusCode.OK ? [] : [.. await answer.ReadCodesAsync()];
    }

    private static async Task<Guid> StartAsync(SupportApp app, Guid customer, DateTimeOffset at, Guid? tripId = null)
    {
        var trip = tripId ?? Guid.CreateVersion7();
        await HearAsync<RideStartedConsumer, TripStarted>(app, new TripStarted(trip, customer, Guid.CreateVersion7(), at));
        return trip;
    }

    private static Task SendAsync(SupportApp app, Guid message) =>
        HearAsync<ShareMessageConsumer, ShareMessageAsked>(app, new ShareMessageAsked(message));

    private static Task HearAsync<TConsumer, TEvent>(SupportApp app, TEvent message)
        where TConsumer : IEventConsumer<TEvent>
        where TEvent : class =>
        app.UseAsync(services => services.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async token =>
            {
                await ActivatorUtilities.CreateInstance<TConsumer>(services).HandleAsync(message, token);
                return Result.Success(true);
            },
            keepChangesOnFailure: false,
            Token));

    private SupportApp Open(out HeardEvents heard)
    {
        heard = new HeardEvents();
        return new SupportApp(containers) { Heard = heard };
    }
}
