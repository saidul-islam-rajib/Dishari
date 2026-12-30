using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Evidence.Tests.Reports;
using Platform.Evidence.Tests.Running;
using Platform.ServiceDefaults.Http;
using Platform.Testing;

namespace Platform.Evidence.Tests.OwnParts;

public sealed class OwnPartTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_person_gets_their_reports_and_after_leaving_nothing()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out var account);
        using var other = app.SignIn(out _);
        (await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()))).EnsureSuccessStatusCode();

        var parts = await ReadAsync(phone);
        parts.GetProperty("reports")[0].GetProperty("note").GetString().ShouldBe("Beside the drain");
        parts.GetRawText().ShouldNotContain("signs", Case.Insensitive);
        (await ReadAsync(other)).EnumerateObject().ShouldAllBe(part => part.Value.GetArrayLength() == 0);

        await app.LeaveAsync(account);
        (await ReadAsync(phone)).EnumerateObject().ShouldAllBe(part => part.Value.GetArrayLength() == 0);
    }

    [Fact]
    public async Task Every_table_that_names_a_person_is_part_of_the_download()
    {
        await using var app = new EvidenceApp(containers);

        var missing = await app.UseAsync(services => Task.FromResult(PersonalFields.FindMissing(
            services.GetRequiredService<EvidenceContext>().Model.GetEntityTypes().Select(entity => entity.ClrType),
            services.GetRequiredService<IOwnParts>().Entities)));

        missing.ShouldBeEmpty();
    }

    private static async Task<JsonElement> ReadAsync(HttpClient client) =>
        (await (await client.GetAsync(OwnPartEndpoints.Path, Token)).ReadAsync<JsonElement>()).GetProperty("parts");
}
