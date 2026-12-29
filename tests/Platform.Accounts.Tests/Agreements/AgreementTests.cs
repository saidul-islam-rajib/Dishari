using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Platform.Accounts.Application.Agreements;
using Platform.Accounts.Application.Memberships;
using Platform.Accounts.Contracts.Events;
using Platform.Accounts.Domain.Agreements;
using Platform.Accounts.Domain.Memberships;
using Platform.Accounts.Tests.Running;
using Platform.Application;
using Platform.ServiceDefaults.Http;
using Platform.Testing;

namespace Platform.Accounts.Tests.Agreements;

public sealed class AgreementTests(AccountsApp app, Containers containers) : IClassFixture<AccountsApp>
{
    private const string Path = "/account/agreements";
    private const string Location = "location";
    private const string RiderTerms = "rider-terms";

    private static readonly DateTimeOffset _morning = DateTimeOffset.UtcNow.AddHours(-3);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_text_is_public_and_readable()
    {
        using var client = app.CreateClient();
        using var response = await client.GetAsync("/agreements?language=xx", Token);
        var agreements = await response.ReadAsync<AgreementView[]>();

        agreements.ShouldAllBe(agreement => agreement.Title.Length > 0 && agreement.Body.Length > 0 && agreement.Version > 0);
        agreements.Select(agreement => agreement.Key).ShouldBeUnique();
        agreements.ShouldContain(agreement => agreement.Kind == AgreementKind.Consent && agreement.Key == Location);
        response.Headers.ETag.ShouldNotBeNull();
    }

    [Fact]
    public async Task Every_user_type_has_its_own_terms()
    {
        await app.UseAsync(services =>
        {
            var agreements = services.GetRequiredService<IAgreements>().All;
            var types = services.GetRequiredService<IUserTypes>().All.Select(type => type.Key).ToArray();
            types.ShouldAllBe(type => agreements.Count(agreement =>
                agreement.Kind == AgreementKind.Terms && agreement.Types.Contains(type)) == 1);
            agreements.SelectMany(agreement => agreement.Types).ShouldAllBe(type => types.Contains(type));
            return Task.FromResult(true);
        });
    }

    [Fact]
    public async Task The_rules_for_filming_belong_to_a_right_and_stop_no_user_type()
    {
        using var client = app.CreateClient();
        using var response = await client.GetAsync("/agreements", Token);
        var rules = (await response.ReadAsync<AgreementView[]>()).Single(agreement => agreement.Permission is not null);
        (rules.Key, rules.Kind, rules.Permission).ShouldBe(("filming-rules", AgreementKind.Terms, "rides.record"));

        await app.UseAsync(services =>
        {
            var agreement = services.GetRequiredService<IAgreements>().All.Single(known => known.Key == rules.Key);
            services.GetRequiredService<IUserTypes>().All.ShouldAllBe(type => !agreement.IsNeededFor(type.Key));
            return Task.FromResult(true);
        });

        var staff = await app.SignUpAsync();
        await AnswerAsync(staff, Create(rules.Key, accepted: true, _morning));
        (await ReadAsync(staff, rules.Key)).Accepted.ShouldBeTrue();
    }

    [Fact]
    public async Task Nothing_is_accepted_before_a_yes_and_a_no_stops_it()
    {
        var karim = await app.SignUpAsync();
        var first = await ReadAsync(karim, Location);
        (first.Accepted, first.NeedsAnswer, first.AnsweredAt).ShouldBe((false, true, null));

        await AnswerAsync(karim, Create(Location, accepted: false, _morning));
        var refused = await ReadAsync(karim, Location);
        (refused.Accepted, refused.NeedsAnswer).ShouldBe((false, false));

        await AnswerAsync(karim, Create(Location, accepted: true, _morning.AddHours(1)));
        var accepted = await ReadAsync(karim, Location);
        accepted.Accepted.ShouldBeTrue();
        accepted.AnsweredAt!.Value.ShouldBe(_morning.AddHours(1), TimeSpan.FromMilliseconds(1));

        await AnswerAsync(karim, Create(Location, accepted: false, _morning.AddHours(2)));
        (await ReadAsync(karim, Location)).Accepted.ShouldBeFalse();
        (await CountAsync(karim)).ShouldBe(3);
    }

    [Fact]
    public async Task An_offline_answer_sent_later_does_not_replace_a_newer_one()
    {
        var karim = await app.SignUpAsync();
        await AnswerAsync(karim, Create(Location, accepted: false, _morning.AddHours(1)));

        var late = Create(Location, accepted: true, _morning);
        await AnswerAsync(karim, late);
        await AnswerAsync(karim, late, late);

        (await ReadAsync(karim, Location)).Accepted.ShouldBeFalse();
        (await CountAsync(karim)).ShouldBe(2);
    }

    [Fact]
    public async Task A_phone_clock_in_the_future_cannot_block_later_answers()
    {
        var karim = await app.SignUpAsync();
        await AnswerAsync(karim, Create(Location, accepted: true, DateTimeOffset.UtcNow.AddYears(1)));

        await AnswerAsync(karim, Create(Location, accepted: false, DateTimeOffset.UtcNow.AddYears(1)));

        var answer = await ReadAsync(karim, Location);
        answer.Accepted.ShouldBeFalse();
        answer.AnsweredAt!.Value.ShouldBeLessThan(DateTimeOffset.UtcNow.AddMinutes(1));
    }

    [Fact]
    public async Task A_new_version_is_asked_again_and_the_old_answer_stays()
    {
        var texts = new ChangedAgreements();
        await using var own = new AccountsApp(containers)
        {
            Customise = services => services.Replace(ServiceDescriptor.Singleton<IAgreements>(texts)),
        };
        var mitu = await own.SignUpAsync();
        await AnswerAsync(mitu, Create(RiderTerms, accepted: true, _morning));
        (await ReadAsync(mitu, RiderTerms)).Accepted.ShouldBeTrue();

        texts.Version = 2;

        var asked = await ReadAsync(mitu, RiderTerms);
        (asked.CurrentVersion, asked.AnsweredVersion, asked.Accepted, asked.NeedsAnswer).ShouldBe((2, 1, false, true));
        await AnswerAsync(mitu, Create(RiderTerms, accepted: true, _morning.AddHours(1)));
        (await ReadAsync(mitu, RiderTerms)).NeedsAnswer.ShouldBeTrue();
        await AnswerAsync(mitu, Create(RiderTerms, accepted: true, _morning.AddHours(2), version: 2));
        (await ReadAsync(mitu, RiderTerms)).Accepted.ShouldBeTrue();
        (await CountAsync(mitu, own)).ShouldBe(3);
    }

    [Fact]
    public async Task A_user_type_opens_only_after_its_rules_are_accepted()
    {
        var person = await app.SignUpAsync();

        var response = await person.Client.SendAsync(HttpMethod.Post, "/account/types", new AskForType("rider"));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var body = JsonSerializer.Deserialize<ErrorResponse>(await response.Content.ReadAsStringAsync(Token), AccountsApp.Format)!;
        body.Errors.ShouldHaveSingleItem().Code.ShouldBe(AgreementErrorCodes.Needed);
        var missing = body.Errors[0].Details["agreements"].ToString()!;
        missing.ShouldContain(RiderTerms);
        missing.ShouldContain("limits");
        missing.ShouldNotContain(Location);
        missing.ShouldNotContain("passenger-terms");
        (await (await person.Client.SendAsync(HttpMethod.Put, "/account/types/current", new SwitchType("passenger"))).ReadCodesAsync())
            .ShouldBe([AgreementErrorCodes.Needed]);
        (await (await person.Client.SendAsync(HttpMethod.Put, "/account/types/current", new SwitchType("rider"))).ReadCodesAsync())
            .ShouldBe([MembershipErrorCodes.NotApproved]);
    }

    [Theory]
    [InlineData(null, 1, AgreementErrorCodes.Unknown)]
    [InlineData("other", 1, AgreementErrorCodes.Unknown)]
    [InlineData(Location, 0, AgreementErrorCodes.UnknownVersion)]
    [InlineData(Location, 99, AgreementErrorCodes.UnknownVersion)]
    public async Task A_wrong_answer_saves_nothing(string? key, int version, string code)
    {
        var person = await app.SignUpAsync();
        GiveAnswers request = new(
        [
            Create(Location, accepted: true, _morning),
            new GivenAnswer(Guid.CreateVersion7(), key, version, Accepted: true, "en", _morning),
        ]);

        (await (await person.Client.SendAsync(HttpMethod.Post, Path, request)).ReadCodesAsync()).ShouldBe([code]);
        (await CountAsync(person)).ShouldBe(0);
    }

    [Fact]
    public async Task Empty_and_oversized_requests_are_refused()
    {
        var person = await app.SignUpAsync();
        var valid = Create(Location, accepted: true, _morning);
        var cases = new (GiveAnswers Request, string[] Codes)[]
        {
            (new GiveAnswers(null), [RequestErrorCodes.Required]),
            (new GiveAnswers([]), [RequestErrorCodes.Required]),
            (new GiveAnswers([.. Enumerable.Repeat(valid, 101)]), [RequestErrorCodes.TooLong]),
            (new GiveAnswers([valid with { AnswerId = Guid.Empty }]), [RequestErrorCodes.Required]),
            (new GiveAnswers([valid with { Language = null }]), [RequestErrorCodes.Required]),
            (new GiveAnswers([valid with { Language = new string('a', 21) }]), [RequestErrorCodes.TooLong]),
        };

        foreach (var (request, codes) in cases)
        {
            (await (await person.Client.SendAsync(HttpMethod.Post, Path, request)).ReadCodesAsync()).ShouldBe(codes);
        }
    }

    [Fact]
    public async Task A_guest_answers_after_signing_in()
    {
        using var client = app.CreateClient();

        (await client.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.SendAsync(HttpMethod.Post, Path, new GiveAnswers([Create(Location, true, _morning)])))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Other_services_hear_only_real_changes()
    {
        var heard = new HeardEvents();
        await using var own = new AccountsApp(containers)
        {
            Customise = services => services.Replace(ServiceDescriptor.Scoped<IEventPublisher>(_ => heard)),
        };
        var karim = await own.SignUpAsync();
        heard.Consents.Clear();

        await AnswerAsync(karim, Create(Location, accepted: true, _morning.AddHours(1)));
        await AnswerAsync(karim, Create(Location, accepted: false, _morning));

        var consent = heard.Consents.ShouldHaveSingleItem();
        (consent.AccountId, consent.Key, consent.Version, consent.Accepted).ShouldBe((karim.Account, Location, 1, true));
    }

    private static GivenAnswer Create(string key, bool accepted, DateTimeOffset at, int version = 1) =>
        new(Guid.CreateVersion7(), key, version, accepted, "en", at);

    private static async Task AnswerAsync(Person person, params GivenAnswer[] answers) =>
        (await person.Client.SendAsync(HttpMethod.Post, Path, new GiveAnswers(answers))).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);

    private static async Task<OwnAnswer> ReadAsync(Person person, string key) =>
        (await (await person.Client.GetAsync(Path, Token)).ReadAsync<OwnAnswer[]>()).Single(answer => answer.Key == key);

    private async Task<int> CountAsync(Person person, AccountsApp? from = null) =>
        await (from ?? app).UseAsync(async services => (await services.GetRequiredService<IAnswerStore>()
            .ListAsync(new Domain.Accounts.AccountId(person.Account), Token)).Count);

    private sealed class ChangedAgreements : IAgreements
    {
        public int Version { get; set; } = 1;

        public IReadOnlyList<Agreement> All => [new Agreement(RiderTerms, AgreementKind.Terms, Version, ["rider"])];

        public AgreementText Read(string key, string? language) => new(key, key);
    }

    private sealed class HeardEvents : IEventPublisher
    {
        public List<ConsentChanged> Consents { get; } = [];

        public Task PublishAsync<TEvent>(TEvent @event, string key)
            where TEvent : class
        {
            if (@event is ConsentChanged consent)
            {
                Consents.Add(consent);
            }

            return Task.CompletedTask;
        }
    }
}
