using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Live.Application.Corrections;
using Platform.Live.Domain.Corrections;
using Platform.Live.Infrastructure.Corrections;
using Platform.Live.Infrastructure.Persistence;
using Platform.Live.Tests.Running;
using Platform.ServiceDefaults.Http;
using Platform.Testing;

namespace Platform.Live.Tests.OwnParts;

public sealed class OwnPartTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_person_gets_their_corrections_and_after_leaving_nothing_names_them()
    {
        await using var app = new LiveApp(containers);
        using var rider = app.CreateClient();
        var account = app.SignedIn.Add(rider);
        using var other = app.SignIn();
        await CorrectAsync(rider, "My own words");
        await CorrectAsync(other, "Other words");

        (await ReadAsync(rider)).ShouldHaveSingleItem().GetProperty("note").GetString().ShouldBe("My own words");

        await new LeavingConsumer(app.Services.GetRequiredService<IServiceScopeFactory>())
            .HandleAsync(new AccountDeleted(account, app.Clock.GetUtcNow()), Token);
        (await ReadAsync(rider)).ShouldBeEmpty();
        (await ReadAsync(other)).Length.ShouldBe(1);
        (await app.UseAsync(services => services.GetRequiredService<LiveContext>().Set<PlaceCorrection>()
            .Select(correction => correction.Note).ToListAsync(Token))).ShouldBe([null, "Other words"], ignoreOrder: true);
    }

    [Fact]
    public async Task Every_table_that_names_a_person_is_part_of_the_download()
    {
        await using var app = new LiveApp(containers);

        var missing = await app.UseAsync(services => Task.FromResult(PersonalFields.FindMissing(
            services.GetRequiredService<LiveContext>().Model.GetEntityTypes().Select(entity => entity.ClrType),
            services.GetRequiredService<IOwnParts>().Entities)));

        missing.ShouldBeEmpty();
    }

    private static async Task CorrectAsync(HttpClient client, string note) =>
        (await client.PostAsJsonAsync(
            "/corrections",
            new SendCorrection(Guid.CreateVersion7(), CorrectedThing.NewLandmark, null, "Invented gate", 23.78, 90.4, false, note),
            Responses.Format,
            Token)).EnsureSuccessStatusCode();

    private static async Task<JsonElement[]> ReadAsync(HttpClient client) =>
    [
        .. (await (await client.GetAsync(OwnPartEndpoints.Path, Token)).ReadAsync<JsonElement>())
            .GetProperty("parts").GetProperty("placeCorrections").EnumerateArray(),
    ];
}
