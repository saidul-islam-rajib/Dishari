using System.Net.Http.Json;
using Platform.Live.Application.Access;
using Platform.Live.Application.Dangers;
using Platform.Live.Domain.Dangers;
using Platform.Live.Tests.Running;
using Platform.Testing;

namespace Platform.Live.Tests.Dangers;

internal static class DangerSamples
{
    public const string Path = "/admin/dangers";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static HttpClient SignInTeam(this LiveApp app) => app.SignIn(Permissions.ViewDangers, Permissions.ChangeDangers);

    public static DangerInput Hole(double latitude = 23.78, double longitude = 90.4, int? depth = 8) => new()
    {
        Type = "pothole",
        Place = new PlaceInput(latitude, longitude),
        Direction = 90,
        Size = new DangerSize(depth, 40, 60, false),
    };

    public static DangerInput Other(string type, double latitude = 23.78, double longitude = 90.4) => new()
    {
        Type = type,
        Place = new PlaceInput(latitude, longitude),
    };

    public static Task<HttpResponseMessage> TryAddAsync(this HttpClient team, DangerInput danger, Guid? id = null) =>
        team.PostAsJsonAsync(Path, new AddDanger(id ?? Guid.CreateVersion7(), danger, "Test"), Responses.Format, Token);

    public static async Task<DangerView> AddAsync(this HttpClient team, DangerInput danger) =>
        await (await team.TryAddAsync(danger)).ReadAsync<DangerView>();

    public static Task<HttpResponseMessage> ChangeAsync(this HttpClient team, DangerView danger, DangerInput input) =>
        team.PutAsJsonAsync(Path, new ChangeDanger(danger.Id, input, danger.Version, "Test"), Responses.Format, Token);

    public static async Task<DangerView> ReadDangerAsync(this HttpClient team, Guid id) =>
        await (await team.GetAsync($"{Path}/{id}", Token)).ReadAsync<DangerView>();
}
