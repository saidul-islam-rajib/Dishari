using Platform.Application;
using Platform.Identity.Application.Checks;
using Platform.Identity.Application.People;
using Platform.Identity.Application.Riders;
using Platform.Identity.Contracts.Events;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.People;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Domain.Rules;
using Platform.Identity.Tests.Checks;
using Platform.Identity.Tests.Papers;
using Platform.Identity.Tests.Riders;
using Platform.Identity.Tests.Running;
using Platform.Testing;

namespace Platform.Identity.Tests.People;

public sealed class PersonTests(Containers containers)
{
    internal const string Path = "/person";
    internal const string Prove = $"{Path}/national-id";

    [Fact]
    public async Task A_customer_is_checked_without_a_rider_account()
    {
        await using var app = new IdentityApp(containers) { Heard = new HeardEvents() };
        using var team = CheckTests.Team(app);
        using var customer = RiderTests.SignIn(app);
        (await customer.SeeAsync<OwnPerson>(Path)).ShouldBe(new OwnPerson(null, false, null));
        var request = await RequestAsync(customer);

        var sent = await customer.DoAsync<OwnPerson>(Prove, request);
        (sent.Name, sent.IsChecked, sent.NationalId!.State).ShouldBe(("Salma Khatun", false, PaperState.Waiting));
        (await customer.DoAsync<OwnPerson>(Prove, request)).NationalId!.Id.ShouldBe(request.Id);
        (await customer.TryAsync(Prove, await RequestAsync(customer))).ShouldBe([RiderErrorCodes.BeingChecked]);

        var row = (await team.SeeAsync<IReadOnlyList<CheckRow>>(CheckTests.Path)).ShouldHaveSingleItem();
        (row.Name, row.State, row.Vehicle, row.City, row.Papers).ShouldBe(("Salma Khatun", null, null, null, 1));
        var person = await CheckTests.OpenAsync(team, row.AccountId);
        person.Rider.ShouldBeNull();
        (await team.TryAsync($"{CheckTests.RiderPath}/approve", new ApproveRider(row.AccountId))).ShouldBe([RiderErrorCodes.WrongState]);
        await CheckTests.AcceptAllAsync(team, person);

        (await customer.SeeAsync<OwnPerson>(Path)).IsChecked.ShouldBeTrue();
        app.Heard!.Of<PersonChecked>().ShouldHaveSingleItem().ShouldBe(new PersonChecked(row.AccountId, true, null, 1));
        app.Heard.Of<RiderProfileChanged>().ShouldBeEmpty();
    }

    [Fact]
    public async Task A_refused_national_id_can_be_sent_again_with_another_name()
    {
        await using var app = new IdentityApp(containers);
        using var team = CheckTests.Team(app);
        using var customer = RiderTests.SignIn(app);
        await customer.DoAsync<OwnPerson>(Prove, await RequestAsync(customer));
        var person = await CheckTests.OpenFirstAsync(team);

        await team.DoAsync<PersonForTeam>(
            $"{CheckTests.Path}/refuse", new RefusePaper(person.AccountId, person.Papers[0].Id, "not_matching", null));

        (await customer.SeeAsync<OwnPerson>(Path)).NationalId!.Refusal!.Reason.ShouldBe("not_matching");
        (await team.SeeAsync<IReadOnlyList<CheckRow>>(CheckTests.Path)).ShouldBeEmpty();
        app.Clock.Move(TimeSpan.FromMinutes(1));
        var again = await customer.DoAsync<OwnPerson>(Prove, (await RequestAsync(customer)) with { Name = "Salma Begum" });
        (again.Name, again.NationalId!.State).ShouldBe(("Salma Begum", PaperState.Waiting));
    }

    [Fact]
    public async Task The_same_number_on_a_second_account_is_refused()
    {
        await using var app = new IdentityApp(containers);
        using var team = CheckTests.Team(app);
        using var first = RiderTests.SignIn(app);
        using var second = RiderTests.SignIn(app);
        await first.DoAsync<OwnPerson>(Prove, await RequestAsync(first));
        await CheckTests.AcceptAllAsync(team, await CheckTests.OpenFirstAsync(team));

        (await second.TryAsync(Prove, await RequestAsync(second))).ShouldBe([PaperErrorCodes.UsedElsewhere]);
        (await second.TryAsync(Prove, (await RequestAsync(second)) with { Number = "৯৮৭৬৫৪৩২১০" })).ShouldBe([PaperErrorCodes.UsedElsewhere]);
        (await second.TryAsync(Prove, (await RequestAsync(second)) with { Number = "1111111111" })).ShouldBeEmpty();
    }

    [Fact]
    public async Task Two_accounts_accepted_at_the_same_moment_can_not_share_a_number()
    {
        await using var app = new IdentityApp(containers);
        using var team = CheckTests.Team(app);
        using var first = RiderTests.SignIn(app);
        using var second = RiderTests.SignIn(app);
        await first.DoAsync<OwnPerson>(Prove, await RequestAsync(first));
        await second.DoAsync<OwnPerson>(Prove, await RequestAsync(second));
        var rows = await team.SeeAsync<IReadOnlyList<CheckRow>>(CheckTests.Path);
        var one = await CheckTests.OpenAsync(team, rows[0].AccountId);
        var two = await CheckTests.OpenAsync(team, rows[1].AccountId);

        var answers = await Task.WhenAll(new[] { one, two }.Select(person =>
            team.TryAsync($"{CheckTests.Path}/accept", new AcceptPaper(person.AccountId, person.Papers[0].Id, null))));

        answers.Count(codes => codes.Length == 0).ShouldBe(1);
        answers.Single(codes => codes.Length > 0).ShouldHaveSingleItem()
            .ShouldBeOneOf(PaperErrorCodes.HeldElsewhere, RequestErrorCodes.ChangedMeanwhile);
    }

    [Fact]
    public async Task Wrong_requests_are_refused()
    {
        await using var app = new IdentityApp(containers);
        using var unproven = app.SignIn();
        using var guest = app.CreateClient();
        using var customer = RiderTests.SignIn(app);
        var good = await RequestAsync(customer);

        (await guest.TryAsync(Prove, good)).ShouldBe([RequestErrorCodes.SignInRequired]);
        (await unproven.TryAsync(Prove, good)).ShouldBe([RiderErrorCodes.NumberNeeded]);
        (await customer.TryAsync(Prove, good with { Name = "123" })).ShouldBe([RequestErrorCodes.WrongFormat]);
        (await customer.TryAsync(Prove, good with { Name = null })).ShouldBe([RequestErrorCodes.Required]);
        (await customer.TryAsync(Prove, good with { Number = "12" })).ShouldBe([PaperErrorCodes.WrongNumber]);
        (await customer.TryAsync(Prove, good with { Pictures = [good.Pictures![0]] })).ShouldBe([PaperErrorCodes.WrongPictures]);
        (await customer.SeeAsync<OwnPerson>(Path)).ShouldBe(new OwnPerson(null, false, null));
    }

    [Fact]
    public async Task A_checked_customer_who_becomes_a_rider_need_not_send_the_national_id_again()
    {
        await using var app = new IdentityApp(containers);
        using var team = CheckTests.Team(app);
        using var customer = RiderTests.SignIn(app);
        await customer.DoAsync<OwnPerson>(Prove, await RequestAsync(customer));
        await CheckTests.AcceptAllAsync(team, await CheckTests.OpenFirstAsync(team));

        (await customer.TryAsync(RiderTests.Path, new SaveRider("Dhaka", "Somebody Else", null))).ShouldBe([PersonErrorCodes.NameFixed]);
        await customer.DoAsync<OwnRider>(RiderTests.Path, new SaveRider("Dhaka", "Salma Khatun", null));
        (await customer.DoAsync<OwnRider>(RiderTests.Vehicles, RiderTests.Bike())).Steps
            .Single(step => step.Paper == "national_id").State.ShouldBe(StepState.Accepted);
    }

    internal static async Task<ProvePerson> RequestAsync(HttpClient customer) => new()
    {
        Id = Guid.CreateVersion7(),
        Name = "Salma Khatun",
        Number = "9876543210",
        Pictures =
        [
            new(PaperSide.Front, await PaperTests.KeepAsync(customer, PaperTests.Picture("id front"))),
            new(PaperSide.Back, await PaperTests.KeepAsync(customer, PaperTests.Picture("id back"))),
        ],
    };
}
