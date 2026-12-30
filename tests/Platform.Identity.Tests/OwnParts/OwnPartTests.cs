using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Identity.Application.Riders;
using Platform.Identity.Infrastructure.Persistence;
using Platform.Identity.Tests.Riders;
using Platform.Identity.Tests.Running;
using Platform.ServiceDefaults.Http;
using Platform.Testing;

namespace Platform.Identity.Tests.OwnParts;

public sealed class OwnPartTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_person_gets_their_own_rider_account_and_nobody_elses()
    {
        await using var app = new IdentityApp(containers);
        using var rider = await RiderTests.OpenAsync(app);
        using var other = app.SignIn();
        await rider.DoAsync<OwnRider>(RiderTests.Vehicles, RiderTests.Bike());

        var parts = await ReadAsync(rider);

        parts.GetProperty("riderAccount")[0].GetProperty("name").GetString().ShouldBe("Jamal Uddin");
        parts.GetProperty("vehicles")[0].GetProperty("plate").GetString().ShouldBe("Dhaka Metro LA 21-4587");
        (await ReadAsync(other)).EnumerateObject().ShouldAllBe(part => part.Value.GetArrayLength() == 0);
    }

    [Fact]
    public async Task A_guest_gets_nothing()
    {
        await using var app = new IdentityApp(containers);
        using var guest = app.CreateClient();

        (await guest.GetAsync(OwnPartEndpoints.Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Every_table_that_names_a_person_is_part_of_the_download()
    {
        await using var app = new IdentityApp(containers);

        var missing = await app.UseAsync(services => Task.FromResult(PersonalFields.FindMissing(
            services.GetRequiredService<IdentityContext>().Model.GetEntityTypes().Select(entity => entity.ClrType),
            services.GetRequiredService<IOwnParts>().Entities)));

        missing.ShouldBeEmpty();
    }

    private static async Task<JsonElement> ReadAsync(HttpClient client) =>
        (await client.SeeAsync<JsonElement>(OwnPartEndpoints.Path)).GetProperty("parts");
}
