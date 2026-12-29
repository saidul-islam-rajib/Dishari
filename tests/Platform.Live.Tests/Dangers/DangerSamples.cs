using System.Net.Http.Json;
using Platform.Application;
using Platform.Dangers;
using Platform.Dangers.Catalog;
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

    public static Task<HttpResponseMessage> RepairAsync(this HttpClient team, DangerView danger) =>
        team.PostAsJsonAsync($"{Path}/repair", new RepairDanger(danger.Id, danger.Version, "Test"), Token);

    public static Task<HttpResponseMessage> FillAsync(this HttpClient team, DangerView danger, bool filled = true) =>
        team.PostAsJsonAsync($"{Path}/fill", new FillDanger(danger.Id, danger.Version, filled, "Test"), Token);

    public static Task<HttpResponseMessage> ConfirmAsync(this HttpClient team, DangerView danger) =>
        team.PostAsJsonAsync($"{Path}/confirm", new ConfirmDanger(danger.Id, danger.Version, "Test"), Token);

    public static async Task<Guid[]> ReadRechecksAsync(this HttpClient team) =>
        [.. (await (await team.GetAsync($"{Path}/rechecks", Token)).ReadAsync<Page<DangerView>>()).Items.Select(danger => danger.Id)];

    public static Task<HttpResponseMessage> UndoAsync(this HttpClient team, DangerView danger) =>
        team.PostAsJsonAsync($"{Path}/undo", new UndoDangerChange(danger.Id, danger.Version, "Test"), Token);

    public static Task<HttpResponseMessage> MergeAsync(this HttpClient team, DangerView kept, params DangerView[] others) =>
        team.PostAsJsonAsync(
            $"{Path}/merge",
            new MergeDangers(kept.Id, kept.Version, [.. others.Select(other => new DangerAt(other.Id, other.Version))], "Test"),
            Token);

    public static Task<HttpResponseMessage> SplitAsync(this HttpClient team, DangerView danger, params DangerInput[] parts) =>
        team.PostAsJsonAsync($"{Path}/split", new SplitDanger(danger.Id, danger.Version, parts, "Test"), Responses.Format, Token);

    public static async Task<DangerChangeView[]> ReadHistoryAsync(this HttpClient team, Guid id) =>
        [.. (await (await team.GetAsync($"{Path}/{id}/history", Token)).ReadAsync<Page<DangerChangeView>>()).Items];

    public static async Task<DangerView> ReadDangerAsync(this HttpClient team, Guid id) =>
        await (await team.GetAsync($"{Path}/{id}", Token)).ReadAsync<DangerView>();
}
