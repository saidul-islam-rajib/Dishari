using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Identity.Application.Access;
using Platform.Identity.Application.Rules;
using Platform.Identity.Domain.Rules;
using Platform.Identity.Tests.Running;
using Platform.Testing;

namespace Platform.Identity.Tests.Rules;

public sealed class RuleTests(Containers containers)
{
    private const string TeamPath = "/admin/paper-rules";

    [Fact]
    public async Task The_list_of_the_file_is_used_until_an_admin_changes_it()
    {
        await using var app = new IdentityApp(containers);
        using var admin = app.SignIn(Permissions.ViewRules, Permissions.ChangeRules);
        using var guest = app.CreateClient();
        var first = await guest.SeeAsync<JoinInfo>("/join");
        first.Cities.ShouldBe(["Dhaka"]);
        first.Proof.ShouldBe("national_id");
        first.Refusals.ShouldContain(refusal => refusal.Key == "other" && refusal.NeedsNote);
        first.Vehicles.Select(vehicle => vehicle.Vehicle).ShouldBe(["Motorbike", "Scooter", "Cng", "Car"]);
        Needs(first, "Motorbike").ShouldNotContain(need => need.Paper == "fitness");
        Needs(first, "Car").ShouldContain(need => need.Paper == "fitness");
        PaperNeed[] papers = [new("face"), new("insurance", new DateOnly(2027, 3, 1))];

        var saved = await admin.DoAsync<CurrentNeeds>(TeamPath, Change(papers));

        saved.Version.ShouldBe(1);
        Needs(await guest.SeeAsync<JoinInfo>("/join"), "Motorbike").ShouldBe(papers);
        (await admin.SeeAsync<PaperRules>(TeamPath)).Vehicles.Select(vehicle => vehicle.Version).ShouldBe([1, 0, 0, 0]);
        (await admin.DoAsync<CurrentNeeds>(TeamPath, Change([new("face")], 1))).Version.ShouldBe(2);
    }

    [Fact]
    public async Task Of_two_admins_at_once_the_second_is_told()
    {
        await using var app = new IdentityApp(containers);
        using var admin = app.SignIn(Permissions.ViewRules, Permissions.ChangeRules);
        await admin.DoAsync<CurrentNeeds>(TeamPath, Change([new("face")]));

        (await admin.TryAsync(TeamPath, Change([]))).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await admin.TryAsync(TeamPath, Change([], 2))).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
    }

    [Fact]
    public async Task A_vehicle_that_is_not_offered_is_hidden_from_new_riders_only()
    {
        await using var app = new IdentityApp(containers);
        using var admin = app.SignIn(Permissions.ViewRules, Permissions.ChangeRules);
        await admin.DoAsync<CurrentNeeds>(TeamPath, Change([]) with { IsOffered = false });

        (await admin.SeeAsync<JoinInfo>("/join")).Vehicles.ShouldNotContain(vehicle => vehicle.Vehicle == "Motorbike");
        (await admin.SeeAsync<PaperRules>(TeamPath)).Vehicles.ShouldContain(vehicle => vehicle.Needs.Vehicle == "Motorbike");
    }

    [Fact]
    public async Task Wrong_lists_are_refused()
    {
        await using var app = new IdentityApp(containers);
        using var admin = app.SignIn(Permissions.ViewRules, Permissions.ChangeRules);
        var change = Change([new("face")]);

        (await admin.TryAsync(TeamPath, change with { Vehicle = "Boat" })).ShouldBe([RuleErrorCodes.UnknownVehicle]);
        (await admin.TryAsync(TeamPath, change with { Vehicle = null })).ShouldBe([RuleErrorCodes.UnknownVehicle]);
        (await admin.TryAsync(TeamPath, change with { Papers = null })).ShouldBe([RequestErrorCodes.Required]);
        (await admin.TryAsync(TeamPath, change with { Papers = [new("passport")] })).ShouldBe([RuleErrorCodes.UnknownPaper]);
        (await admin.TryAsync(TeamPath, change with { Papers = [null] })).ShouldBe([RuleErrorCodes.UnknownPaper]);
        (await admin.TryAsync(TeamPath, change with { Papers = [new("face"), new("face")] })).ShouldBe([RequestErrorCodes.WrongFormat]);
        (await admin.TryAsync(TeamPath, change with { Seats = 0 })).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await admin.TryAsync(TeamPath, change with { Seats = 61 })).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await admin.TryAsync(TeamPath, change with { Reason = " " })).ShouldBe([RequestErrorCodes.Required]);
    }

    [Fact]
    public async Task Only_people_with_the_right_see_and_change_the_lists()
    {
        await using var app = new IdentityApp(containers);
        using var viewer = app.SignIn(Permissions.ViewRules);
        using var rider = app.SignIn();

        (await viewer.TryAsync(TeamPath, Change([]))).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await rider.TrySeeAsync(TeamPath)).ShouldBe([RequestErrorCodes.NotAllowed]);
    }

    [Fact]
    public async Task Every_kind_of_paper_in_the_file_is_complete()
    {
        await using var app = new IdentityApp(containers);
        var catalog = app.Services.GetRequiredService<IPaperCatalog>();

        catalog.Papers.Select(paper => paper.Key).ShouldBeUnique();
        catalog.Papers.ShouldAllBe(paper => paper.Pictures.Count > 0 && paper.Pictures.Distinct().Count() == paper.Pictures.Count);
        catalog.Papers.ShouldAllBe(paper => paper.Texts.ContainsKey("en"));
        catalog.Papers.Where(paper => paper.OneAccount).ShouldAllBe(paper => paper.Number != null);
        catalog.Vehicles.SelectMany(vehicle => vehicle.Papers).ShouldAllBe(need => catalog.Find(need.Paper) != null);
        catalog.Find(null).ShouldBeNull();
    }

    [Theory]
    [InlineData("national_id", "1234567890", true)]
    [InlineData("national_id", "1234567890123", true)]
    [InlineData("national_id", "12345678901234567", true)]
    [InlineData("national_id", "123456789", false)]
    [InlineData("national_id", "12345678901", false)]
    [InlineData("driving_licence", "DK0012345CL0001", true)]
    [InlineData("registration", "ঢাকা মেট্রো-ল ২১", true)]
    [InlineData("driving_licence", "AB", false)]
    public async Task Numbers_have_the_form_of_their_paper(string paper, string number, bool expected)
    {
        await using var app = new IdentityApp(containers);
        var pattern = app.Services.GetRequiredService<IPaperCatalog>().Find(paper)!.Number!;

        Regex.IsMatch(number, pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)).ShouldBe(expected);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("2027-01-10", true)]
    [InlineData("2027-01-11", false)]
    public void A_paper_is_needed_from_its_day(string? from, bool expected) =>
        new PaperNeed("fitness", from is null ? null : DateOnly.Parse(from, null)).IsNeeded(new DateOnly(2027, 1, 10)).ShouldBe(expected);

    private static IReadOnlyList<PaperNeed> Needs(JoinInfo info, string vehicle) =>
        info.Vehicles.Single(known => known.Vehicle == vehicle).Papers;

    private static ChangePaperRule Change(IReadOnlyList<PaperNeed> papers, int version = 0) => new()
    {
        Vehicle = "Motorbike",
        Seats = 1,
        IsOffered = true,
        Papers = papers,
        Version = version,
        Reason = "Test",
    };
}
