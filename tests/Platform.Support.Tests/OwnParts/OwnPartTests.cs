using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.ServiceDefaults.Http;
using Platform.Support.Application.Tickets;
using Platform.Support.Domain.Tickets;
using Platform.Support.Infrastructure.Persistence;
using Platform.Support.Tests.Alerts;
using Platform.Support.Tests.Running;
using Platform.Testing;

namespace Platform.Support.Tests.OwnParts;

public sealed class OwnPartTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_person_gets_their_own_words_alerts_and_contacts_and_nobody_elses()
    {
        await using var app = new SupportApp(containers);
        var (rider, account) = AlertTests.SignIn(app);
        var (other, _) = AlertTests.SignIn(app);
        await AlertTests.AddContactAsync(app, account, "Karim", "+8801722222222");
        (await AlertTests.RaiseAsync(rider, AlertTests.Alert(app))).EnsureSuccessStatusCode();
        (await rider.PostAsJsonAsync(
            "/tickets", new StartTicket(Guid.CreateVersion7(), TicketKind.App, "My own words", false), Responses.Format, Token))
            .EnsureSuccessStatusCode();

        var parts = await ReadAsync(rider);

        parts.GetProperty("questions")[0].GetProperty("messages")[0].GetProperty("text").GetString().ShouldBe("My own words");
        parts.GetProperty("emergencyAlerts").GetArrayLength().ShouldBe(1);
        parts.GetProperty("emergencyContacts")[0].GetProperty("number").GetString().ShouldBe("+8801722222222");
        (await ReadAsync(other)).EnumerateObject().ShouldAllBe(part => part.Value.GetArrayLength() == 0);
    }

    [Fact]
    public async Task A_guest_gets_nothing()
    {
        await using var app = new SupportApp(containers);
        using var guest = app.CreateClient();

        (await guest.GetAsync(OwnPartEndpoints.Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Every_table_that_names_a_person_is_part_of_the_download()
    {
        await using var app = new SupportApp(containers);

        var missing = await app.UseAsync(services => Task.FromResult(PersonalFields.FindMissing(
            services.GetRequiredService<SupportContext>().Model.GetEntityTypes().Select(entity => entity.ClrType),
            services.GetRequiredService<IOwnParts>().Entities)));

        missing.ShouldBeEmpty();
    }

    private static async Task<JsonElement> ReadAsync(HttpClient client) =>
        (await (await client.GetAsync(OwnPartEndpoints.Path, Token)).ReadAsync<JsonElement>()).GetProperty("parts");
}
