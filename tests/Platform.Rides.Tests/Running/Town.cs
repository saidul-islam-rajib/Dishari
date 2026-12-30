using Microsoft.Extensions.DependencyInjection;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Dangers;
using Platform.Rides.Application;
using Platform.Rides.Application.Access;
using Platform.Rides.Application.Areas;
using Platform.Rides.Application.Prices;
using Platform.Rides.Domain.Prices;
using Platform.Settings;
using Platform.Testing;

namespace Platform.Rides.Tests.Running;

internal static class Town
{
    public const string Bike = "Bike";
    public const string Car = "Car";
    public const string Prices = "/admin/ride-prices";

    private static int _version = 1;

    public static Place Pickup { get; } = new(10.05, 10.05);

    public static Place Goal { get; } = new(10.07, 10.08);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static PriceDetails Details { get; } = new()
    {
        StartPaisa = 3_000,
        KilometrePaisa = 1_200,
        MinutePaisa = 50,
        LeastPaisa = 5_000,
        QuickPercent = 20,
        SaverPercent = 10,
        SaverWaitMinutes = 8,
    };

    public static HttpClient SignInTeam(this RidesApp app) => app.SignIn(
        Permissions.ViewAreas, Permissions.ChangeAreas, Permissions.PauseAreas, Permissions.ViewPrices, Permissions.ChangePrices, Permissions.RaisePrices);

    public static async Task<Guid> OpenAsync(RidesApp app, HttpClient team)
    {
        await SetAsync(app, RideSettings.AreOpen, "true");
        var area = await AddAreaAsync(team);
        await team.DoAsync<PriceForTeam>(Prices, new SavePrice(area, Bike, Details, 0, "Start"));
        return area;
    }

    public static async Task<Guid> AddAreaAsync(HttpClient team, params string[] kinds)
    {
        var area = new SaveArea
        {
            Id = Guid.CreateVersion7(),
            Name = "Invented town",
            Corners = Square(10, 0.1),
            Kinds = kinds.Length > 0 ? kinds : [Bike, Car],
            Reason = "Start",
        };
        await team.DoAsync<AreaForTeam>("/admin/ride-areas", area);
        return area.Id;
    }

    public static Task SetAsync(RidesApp app, string key, string value) => app.UseAsync(async services =>
    {
        await services.GetRequiredService<IKnownSettings>().KeepAsync(
            new SettingValueChanged("rides", key, value, Interlocked.Increment(ref _version)), Token);
        return true;
    });

    public static Place[] Square(double from, double size) =>
        [new(from, from), new(from, from + size), new(from + size, from + size), new(from + size, from)];
}
