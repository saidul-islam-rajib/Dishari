using System.Net.Http.Json;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Live.Application.Access;
using Platform.Live.Application.Dangers;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Application.HoleMap;
using Platform.Live.Domain.Dangers;
using Platform.Live.Domain.DangerTypes;
using Platform.Live.Infrastructure.DangerTypes;
using Platform.Live.Tests.Dangers;
using Platform.Live.Tests.Running;
using Platform.Testing;

namespace Platform.Live.Tests.HoleMap;

public sealed class WaterOverHoleTests(Containers containers)
{
    private const string Stronger = "water_over_hole";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_stronger_warning_comes_and_goes_with_the_water()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());
        (await ReadTypesAsync(app)).ShouldBe(["pothole"]);

        var water = await team.AddAsync(DangerSamples.Other("water", 23.7801));
        (await ReadTypesAsync(app)).ShouldBe(["water", Stronger]);
        (await team.ReadDangerAsync(hole.Id)).Details.Type.ShouldBe("pothole");

        await (await team.RepairAsync(water)).ReadAsync<DangerView>();
        (await ReadTypesAsync(app)).ShouldBe(["pothole"]);
    }

    [Fact]
    public async Task A_hole_repaired_under_water_leaves_the_water_alone()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());
        await team.AddAsync(DangerSamples.Other("water"));

        await (await team.RepairAsync(hole)).ReadAsync<DangerView>();

        (await ReadTypesAsync(app)).ShouldBe(["water"]);
    }

    [Fact]
    public async Task Water_beside_a_hole_or_on_another_road_changes_nothing()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        await team.AddAsync(DangerSamples.Hole());
        await team.AddAsync(DangerSamples.Hole(depth: 2) with { Height = RoadHeight.Below });
        await team.AddAsync(DangerSamples.Other("water", 23.7803));
        await team.AddAsync(DangerSamples.Other("water") with { Height = RoadHeight.Raised });
        await team.AddAsync(DangerSamples.Other("water") with { Direction = 270 });
        await team.AddAsync(DangerSamples.Other("water") with { Road = RoadKind.ServiceLane });

        (await ReadTypesAsync(app)).ShouldBe(["pothole", "water", "water", "water", "water"]);
    }

    [Fact]
    public async Task Without_the_stronger_type_the_hole_keeps_its_own_warning()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignIn(Permissions.ChangeDangers, Permissions.ChangeDangerTypes);
        await team.AddAsync(DangerSamples.Hole());
        await team.AddAsync(DangerSamples.Other("water"));

        await (await team.PutAsJsonAsync(
            "/admin/danger-types", new ChangeDangerType(Stronger, false, null, null, 0, "Test"), Token))
            .ReadAsync<DangerTypeForTeam>();

        (await ReadTypesAsync(app)).ShouldBe(["pothole", "water"]);
    }

    [Fact]
    public void The_stronger_type_must_exist_and_have_no_place_of_its_own()
    {
        var water = Create("water") with { OverHole = "other" };

        Should.Throw<InvalidOperationException>(() => new DangerTypeFile([water], DangerTypeFile.ReadWords()))
            .Message.ShouldContain(DangerTypeErrorCodes.WrongOverHole);
        Should.Throw<InvalidOperationException>(
            () => new DangerTypeFile([water, Create("other") with { Placed = true }], DangerTypeFile.ReadWords()));
        new DangerTypeFile([water, Create("other")], DangerTypeFile.ReadWords()).All.Count.ShouldBe(2);
    }

    private static DangerTypeDefinition Create(string key) => new()
    {
        Key = key,
        Texts = new Dictionary<string, DangerText> { ["en"] = new("Name", "Danger ahead") },
    };

    private static async Task<string[]> ReadTypesAsync(LiveApp app)
    {
        using var phone = app.CreateClient();
        var index = await (await phone.GetAsync("/hole-map", Token)).ReadAsync<HoleMapIndex>();
        var keys = string.Join(',', index.Cells.Select(cell => cell.Key));
        var cells = await (await phone.GetAsync($"/hole-map/cells?keys={keys}", Token)).ReadAsync<MapCellCopy[]>();
        return [.. cells.SelectMany(cell => cell.Dangers).Select(danger => danger.Type).Order(StringComparer.Ordinal)];
    }
}
