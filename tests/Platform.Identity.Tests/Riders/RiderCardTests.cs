using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Identity.Application.Checks;
using Platform.Identity.Application.Riders;
using Platform.Identity.Application.Rules;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Tests.Checks;
using Platform.Identity.Tests.Papers;
using Platform.Identity.Tests.Running;
using Platform.Testing;

namespace Platform.Identity.Tests.Riders;

public sealed class RiderCardTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_customer_sees_first_name_face_and_vehicle_and_nothing_else()
    {
        await using var app = new IdentityApp(containers);
        var (rider, team, account) = await CheckTests.ApprovedAsync(app);
        using var _ = rider;
        using var __ = team;
        using var customer = app.SignIn();

        var card = await customer.SeeAsync<RiderCard>($"/riders/{account}");
        var written = (await customer.SeeAsync<JsonElement>($"/riders/{account}")).GetRawText();

        (card.FirstName, card.Vehicle.Kind, card.RiderSince).ShouldBe(("Jamal", "Motorbike", StandingTests.Today(app)));
        written.ShouldNotContain("Uddin");
        written.ShouldNotContain("21-4587");
        written.ShouldNotContain("+880");
        (await customer.GetByteArrayAsync($"/riders/{account}/face", Token)).ShouldBe(PaperTests.Picture("face Front"));
    }

    [Fact]
    public async Task A_rider_who_waits_for_approval_has_no_card()
    {
        await using var app = new IdentityApp(containers);
        using var team = CheckTests.Team(app);
        using var rider = await CheckTests.SentAsync(app);
        using var customer = app.SignIn();
        var account = (await CheckTests.OpenFirstAsync(team)).AccountId;

        await ShouldHaveNoCardAsync(customer, account);
    }

    [Fact]
    public async Task A_stopped_rider_and_an_unknown_account_have_no_card()
    {
        await using var app = new IdentityApp(containers);
        var (rider, team, account) = await CheckTests.ApprovedAsync(app);
        using var _ = rider;
        using var __ = team;
        using var customer = app.SignIn();
        await team.DoAsync<PersonForTeam>($"{CheckTests.RiderPath}/stop", new StopRider(account, "Complaints"));

        await ShouldHaveNoCardAsync(customer, account);
        await ShouldHaveNoCardAsync(customer, Guid.NewGuid());
    }

    [Fact]
    public async Task A_guest_sees_no_rider()
    {
        await using var app = new IdentityApp(containers);
        using var guest = app.CreateClient();

        foreach (var path in new[] { $"/riders/{Guid.NewGuid()}", $"/riders/{Guid.NewGuid()}/face" })
        {
            (await guest.GetAsync(path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }
    }

    [Theory]
    [InlineData("Jamal Uddin", "Jamal")]
    [InlineData("Md. Jamal Uddin", "Jamal")]
    [InlineData("MOHAMMAD Karim", "Karim")]
    [InlineData("Md", "Md")]
    [InlineData("", "")]
    public async Task Titles_are_not_first_names(string name, string first)
    {
        await using var app = new IdentityApp(containers);

        app.Services.GetRequiredService<IPaperCatalog>().FirstNameOf(name).ShouldBe(first);
    }

    internal static async Task ShouldHaveNoCardAsync(HttpClient customer, Guid account)
    {
        (await customer.TrySeeAsync($"/riders/{account}")).ShouldBe([RiderErrorCodes.NotFound]);
        (await customer.TrySeeAsync($"/riders/{account}/face")).ShouldBe([RiderErrorCodes.NotFound]);
    }
}
