using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Application;
using Platform.Identity.Application;
using Platform.Identity.Tests.Running;
using Platform.Settings;

namespace Platform.Identity.Tests;

public sealed class StartTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_service_starts_on_an_empty_server_and_is_ready()
    {
        await using var app = new IdentityApp(containers);
        using var client = app.CreateClient();

        (await client.GetAsync("/health/ready", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetStringAsync("/version", Token)).ShouldContain("source");
    }

    [Fact]
    public async Task A_lost_database_is_reported_as_not_ready()
    {
        await using var app = new IdentityApp(containers);
        using var client = app.CreateClient();
        var name = new NpgsqlConnectionStringBuilder(app.Database).Database;
        await using var admin = new NpgsqlConnection(
            new NpgsqlConnectionStringBuilder(app.Database) { Database = "postgres" }.ConnectionString);
        await admin.OpenAsync(Token);
        await using var drop = new NpgsqlCommand($"DROP DATABASE \"{name}\" WITH (FORCE)", admin);
        await drop.ExecuteNonQueryAsync(Token);

        (await client.GetAsync("/health/ready", Token)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await client.GetAsync("/health/live", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_missing_connection_stops_the_start()
    {
        await using var app = new IdentityApp(containers) { Database = "Database=" };
        Should.Throw<Exception>(app.CreateClient);
    }

    [Fact]
    public async Task Settings_have_their_defaults_until_the_admin_changes_one()
    {
        await using var app = new IdentityApp(containers);
        (await ReadDaysAsync(app)).ShouldBe(30);

        await app.UseAsync(async services =>
        {
            await services.GetRequiredService<IKnownSettings>().KeepAsync(
                new SettingValueChanged("identity", IdentitySettings.RemindDays, "14", 2), Token);
            return true;
        });

        (await ReadDaysAsync(app)).ShouldBe(14);
    }

    private static Task<int> ReadDaysAsync(IdentityApp app) => app.UseAsync(async services =>
        (await services.GetRequiredService<ISettings>().ReadAsync(Token)).WholeNumber(IdentitySettings.RemindDays));

    [Fact]
    public async Task Without_its_own_keys_the_service_does_not_start()
    {
        await using var app = new IdentityApp(containers) { Key = string.Empty };
        Should.Throw<Exception>(app.CreateClient);
    }
}
