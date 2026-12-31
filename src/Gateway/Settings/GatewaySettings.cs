using System.Net;
using System.Net.Http.Headers;
using Platform.Application;
using Platform.ServiceDefaults.SignIn;
using Platform.Settings.Contracts;

namespace Platform.Gateway;

internal static class GatewaySettingKeys
{
    public const string WindowSeconds = "gateway.window_seconds";
    public const string PhoneRequests = "gateway.phone_requests";
    public const string GuestRequests = "gateway.guest_requests";
    public const string AddressMinutes = "gateway.address_minutes";
    public const string PeopleMinutes = "gateway.people_minutes";
    public const string PeopleRecords = "gateway.people_records";
    public const string LowestAndroid = "apps.lowest_android";
    public const string LowestIos = "apps.lowest_ios";
    public const string Paused = "apps.paused";
}

internal sealed partial class GatewaySettings(
    HttpClient client,
    GatewayOptions options,
    IConfiguration configuration,
    TimeProvider clock,
    ILogger<GatewaySettings> logger) : BackgroundService, ISettings
{
    private readonly Dictionary<string, string> _defaults =
        SettingDeclarations.ReadFrom(typeof(GatewaySettings).Assembly).ToDictionary(setting => setting.Key, setting => setting.Default);

    private volatile SettingValues? _latest;
    private EntityTagHeaderValue? _tag;

    public Task<SettingValues> ReadAsync(CancellationToken cancellationToken) =>
        Task.FromResult(_latest ?? new SettingValues(_defaults));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.RefreshSettingsAfter!.Value, clock);

        do
        {
            await RefreshAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get, new Uri(configuration.FindService(options.SettingsService), options.SettingsPath));

            if (_tag is not null)
            {
                request.Headers.IfNoneMatch.Add(_tag);
            }

            using var response = await client.SendAsync(request, cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotModified)
            {
                return;
            }

            response.EnsureSuccessStatusCode();
            var values = new Dictionary<string, string>(_defaults);

            foreach (var (key, value) in (await response.Content
                .ReadFromJsonAsync<Dictionary<string, string>>(cancellationToken))!)
            {
                values[key] = value;
            }

            _latest = new SettingValues(values);
            _tag = response.Headers.ETag;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogFailure(exception);
        }
    }

    [LoggerMessage(LogLevel.Warning, "The settings could not be read, so the last known ones stay")]
    private partial void LogFailure(Exception exception);
}
