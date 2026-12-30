using Platform.Testing;

namespace Platform.Deploy.Checks;

public sealed class MonitoringChecks(DeployedPlatform platform)
{
    private static readonly string[] _parts = ["accounts", "database", "evidence", "identity", "kafka", "live", "payments", "places", "redis", "rides", "storage", "support", "talk", "tracking", "vision"];
    private static readonly string[] _untouched = ["dashboard", "gateway"];
    private static readonly TimeSpan _limit = TimeSpan.FromMinutes(5);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_stopped_part_sends_an_alert_and_its_return_sends_another()
    {
        (await Eventually.IsTrueAsync(async () => await CountRunningAsync() == _parts.Length + _untouched.Length, Token, _limit)).ShouldBeTrue();

        await platform.ComposeAsync(["stop", "--timeout", "5", .. _parts]);
        (await Eventually.IsTrueAsync(() => HaveAllAsync("firing"), Token, _limit)).ShouldBeTrue();

        await platform.ComposeAsync(["start", .. _parts]);
        (await Eventually.IsTrueAsync(() => HaveAllAsync("resolved"), Token, _limit)).ShouldBeTrue();
        _untouched.ShouldAllBe(part => !platform.Alerts.Has("PartStopped", "firing", part));
    }

    [Fact]
    public async Task The_services_send_their_numbers_and_the_board_shows_them()
    {
        using var client = new HttpClient();
        (await Eventually.IsTrueAsync(
            async () =>
            {
                await client.GetAsync(new Uri(platform.Gateway, "/api/accounts/settings"), Token);
                return (await platform.AskMetricsAsync("sum by (job) (http_server_request_duration_seconds_count)"))
                    .Contains("Accounts", StringComparison.OrdinalIgnoreCase);
            },
            Token,
            _limit)).ShouldBeTrue();

        (await client.GetStringAsync(new Uri(platform.Charts, "/api/health"), Token)).ShouldContain("ok");
    }

    private Task<bool> HaveAllAsync(string status) =>
        Task.FromResult(_parts.All(part => platform.Alerts.Has("PartStopped", status, $"{part} has")));

    private async Task<int> CountRunningAsync() =>
        (await platform.AskMetricsAsync("probe_success == 1")).Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
}
