using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Platform.Dangers;
using Platform.Live.Application.Access;
using Platform.Live.Application.Conditions;
using Platform.Live.Application.HoleMap;
using Platform.Live.Application.Roads;
using Platform.Live.Domain.Roads;
using Platform.Live.Tests.Dangers;
using Platform.Live.Tests.Roads;
using Platform.Live.Tests.Running;
using Platform.Testing;

namespace Platform.Live.Tests.HoleMap;

public sealed class PhoneAgreementTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_answers_have_exactly_the_form_the_phone_apps_are_tested_with()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignIn(
            Permissions.ViewDangers, Permissions.ChangeDangers, Permissions.ChangeRoads, Permissions.ChangeConditions);
        using var phone = app.CreateClient();
        await team.AddAsync(DangerSamples.Hole() with { Lane = RoadLane.Left });
        await team.AddAsync(DangerSamples.Other("road_block"));
        await team.LearnAsync(RoadSamples.Ride(RoadSamples.North()) with { Kept = new KeptLane(3, 1) });
        var road = (await team.ReadLinesAsync()).Single();
        (await team.PostAsJsonAsync(
            $"{RoadSamples.Lines}/name", new NameRoadLine(road.Id, road.Version, "Invented Road", "Test"), Token))
            .EnsureSuccessStatusCode();
        (await team.PutAsJsonAsync(
            RoadSamples.Landmarks,
            new SaveLandmark(Guid.CreateVersion7(), "Invented Tower", RoadSamples.Start.Latitude, RoadSamples.Start.Longitude, 0, "Test"),
            Token)).EnsureSuccessStatusCode();
        await (await team.PutAsJsonAsync("/admin/conditions", new SwitchCondition("rain", true, null, 0, "Test"), Token))
            .ReadAsync<ConditionView>();

        var index = await phone.GetStringAsync("/hole-map", Token);
        var keys = JsonSerializer.Deserialize<HoleMapIndex>(index, Responses.Format)!.Cells.Select(cell => cell.Key);
        var cells = await phone.GetStringAsync($"/hole-map/cells?keys={string.Join(',', keys)}", Token);

        FormOf(index).ShouldBe(FormOf(ReadSample("hole-map")));
        FormOf(cells).ShouldBe(FormOf(ReadSample("cells")));
        FormOf(await phone.GetStringAsync("/danger-types", Token)).ShouldBe(FormOf(ReadSample("danger-types")));
    }

    [Fact]
    public async Task The_counts_a_phone_sends_are_accepted_and_every_number_is_known()
    {
        await using var app = new LiveApp(containers);
        using var phone = app.CreateClient();
        using var body = new StringContent(ReadSample("ride-report"), Encoding.UTF8, "application/json");

        (await phone.PostAsync("/ride-reports", body, Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        FormOf(JsonSerializer.Serialize(
                JsonSerializer.Deserialize<Application.Rides.SendRideReport>(ReadSample("ride-report"), Responses.Format), Responses.Format))
            .ShouldBe(FormOf(ReadSample("ride-report")));
    }

    private static string ReadSample(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "phone-samples", $"{name}.json"));

    private static string[] FormOf(string json)
    {
        using var document = JsonDocument.Parse(json);
        return [.. PathsOf(document.RootElement, string.Empty).Distinct().Order(StringComparer.Ordinal)];
    }

    private static IEnumerable<string> PathsOf(JsonElement element, string path) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().SelectMany(part => PathsOf(part.Value, $"{path}.{part.Name}")),
        JsonValueKind.Array => element.EnumerateArray().SelectMany(part => PathsOf(part, $"{path}[]")).Prepend($"{path}[]"),
        JsonValueKind.True or JsonValueKind.False => [$"{path}: switch"],
        _ => [$"{path}: {element.ValueKind}"],
    };
}
