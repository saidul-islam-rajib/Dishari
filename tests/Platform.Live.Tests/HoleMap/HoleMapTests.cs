using System.Net;
using Platform.Application;
using Platform.Dangers;
using Platform.Live.Application.Dangers;
using Platform.Live.Application.HoleMap;
using Platform.Live.Domain.Dangers;
using Platform.Live.Tests.Dangers;
using Platform.Live.Tests.Running;
using Platform.Testing;

namespace Platform.Live.Tests.HoleMap;

public sealed class HoleMapTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_old_copy_ends_the_same_as_a_new_one_and_loads_only_what_changed()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        using var client = app.CreateClient();
        var stays = await team.AddAsync(DangerSamples.Hole(23.71, 90.41));
        var moves = await team.AddAsync(DangerSamples.Hole(23.75, 90.41));
        var leaves = await team.AddAsync(DangerSamples.Hole(23.79, 90.41));
        var old = new PretendPhone(client);
        await old.SyncAsync();
        old.CellsLoaded.ShouldBe(3);
        (await old.SyncAsync()).ShouldBeFalse();

        await (await team.ChangeAsync(moves, DangerSamples.Hole(23.83, 90.41))).ReadAsync<DangerView>();
        await (await team.RepairAsync(leaves)).ReadAsync<DangerView>();
        var added = await team.AddAsync(DangerSamples.Hole(23.83, 90.41));

        (await old.SyncAsync()).ShouldBeTrue();
        old.CellsLoaded.ShouldBe(4);
        var fresh = new PretendPhone(client);
        await fresh.SyncAsync();
        old.Dangers.ShouldBe(fresh.Dangers);
        old.Dangers.ShouldBe([stays.Id, moves.Id, added.Id], ignoreOrder: true);
    }

    [Fact]
    public async Task Only_dangers_that_warn_reach_phones_and_nothing_about_the_team()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        using var client = app.CreateClient();
        await team.AddAsync(DangerSamples.Hole(depth: 2));
        var serious = await team.AddAsync(DangerSamples.Hole() with { Note = "A private note" });
        var block = await team.AddAsync(DangerSamples.Other("road_block"));
        var phone = new PretendPhone(client);
        await phone.SyncAsync();
        phone.Dangers.ShouldBe([serious.Id, block.Id], ignoreOrder: true);

        var index = await (await client.GetAsync("/hole-map", Token)).ReadAsync<HoleMapIndex>();
        var body = await client.GetStringAsync($"/hole-map/cells?keys={index.Cells.Single().Key}", Token);
        body.ShouldNotContain("private");
        body.ShouldNotContain("addedBy");
        index.Area.Count.ShouldBeGreaterThan(2);

        app.Clock.Move(TimeSpan.FromMinutes(61));
        await phone.SyncAsync();
        phone.Dangers.ShouldBe([serious.Id]);
    }

    [Fact]
    public async Task The_map_becomes_empty_when_the_last_danger_goes()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        using var client = app.CreateClient();
        var hole = await team.AddAsync(DangerSamples.Hole());
        var phone = new PretendPhone(client);
        await phone.SyncAsync();

        await (await team.RepairAsync(hole)).ReadAsync<DangerView>();
        await phone.SyncAsync();

        phone.Dangers.ShouldBeEmpty();
    }

    [Fact]
    public async Task Unknown_cells_are_left_out_and_too_many_or_none_are_refused()
    {
        await using var app = new LiveApp(containers);
        using var client = app.CreateClient();

        (await (await client.GetAsync("/hole-map/cells?keys=1_1,wrong,,", Token)).ReadAsync<MapCellCopy[]>()).ShouldBeEmpty();
        (await (await client.GetAsync("/hole-map/cells", Token)).ReadCodesAsync()).ShouldBe([RequestErrorCodes.Required]);
        var many = string.Join(',', Enumerable.Range(0, 51));
        (await (await client.GetAsync($"/hole-map/cells?keys={many}", Token)).ReadCodesAsync())
            .ShouldBe([RequestErrorCodes.OutOfRange]);
        (await client.GetAsync("/hole-map", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(23.78, 90.4, "1189_4520")]
    [InlineData(23.779999, 90.4, "1188_4520")]
    [InlineData(23.78, 90.399999, "1189_4519")]
    [InlineData(-0.01, -0.01, "-1_-1")]
    [InlineData(0, 0, "0_0")]
    public void A_place_on_an_edge_belongs_to_one_cell(double latitude, double longitude, string key) =>
        MapCell.KeyOf(new Place(latitude, longitude), 0.02).ShouldBe(key);

    [Fact]
    public void A_version_depends_on_the_content_and_not_on_the_order()
    {
        var first = Create(Guid.Parse("00000000-0000-0000-0000-000000000001"));
        var second = Create(Guid.Parse("00000000-0000-0000-0000-000000000002"));
        var version = MapCellCopy.Create("1_1", [first, second], [], []).Version;

        MapCellCopy.Create("1_1", [second, first], [], []).Version.ShouldBe(version);
        MapCellCopy.Create("1_1", [first, second with { Direction = 5 }], [], []).Version.ShouldNotBe(version);
        MapCellCopy.Create("1_1", [first, second with { Lane = null }], [], []).Version.ShouldNotBe(version);
        MapCellCopy.Create("1_1", [first, second], [], [new LandmarkForPhone(Guid.Empty, "Tower", 0, 0)]).Version
            .ShouldNotBe(version);
    }

    private static DangerForPhone Create(Guid id) =>
        new(id, "pothole", 23.78, 90.4, 90, RoadLane.Left, RoadKind.Main, RoadHeight.Ground, false, 8, false, null);
}
