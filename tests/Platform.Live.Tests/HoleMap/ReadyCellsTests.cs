using System.Text.Json;
using System.Text.Json.Serialization;
using Platform.Dangers;
using Platform.Live.Api.HoleMap;
using Platform.Live.Application.HoleMap;
using Platform.Live.Domain.Roads;

namespace Platform.Live.Tests.HoleMap;

public sealed class ReadyCellsTests
{
    private static readonly JsonSerializerOptions _plain = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly JsonSerializerOptions _ready = new(_plain) { Converters = { new ReadyCells() } };

    [Fact]
    public void A_ready_cell_reads_the_same_as_a_plain_one_each_time()
    {
        MapCellCopy[] cells = [Cell("a", "Farmgate"), Cell("b", "\"কারওয়ান\" <বাজার>"), Cell("c")];
        var expected = JsonSerializer.Serialize(cells, _plain);

        JsonSerializer.Serialize(cells, _ready).ShouldBe(expected);
        JsonSerializer.Serialize(cells, _ready).ShouldBe(expected);
    }

    [Fact]
    public void A_changed_cell_never_gets_the_old_answer()
    {
        var old = Cell("a", "Farmgate");
        JsonSerializer.Serialize(old, _ready);
        var changed = Cell("a", "Shahbag");

        JsonSerializer.Serialize(changed, _ready).ShouldBe(JsonSerializer.Serialize(changed, _plain));
        JsonSerializer.Serialize(old with { Key = "z" }, _ready).ShouldContain("\"z\"");
    }

    [Fact]
    public void Many_askers_at_once_get_the_same_answer()
    {
        var cell = Cell("a", "Farmgate");
        var expected = JsonSerializer.Serialize(cell, _plain);

        Enumerable.Range(0, 200).AsParallel()
            .Select(_ => JsonSerializer.Serialize(cell, _ready))
            .ShouldAllBe(answer => answer == expected);
    }

    [Fact]
    public void A_ready_cell_can_be_read_back()
    {
        var text = JsonSerializer.Serialize(Cell("a", "Farmgate"), _ready);

        var cell = JsonSerializer.Deserialize<MapCellCopy>(text, _ready).ShouldNotBeNull();

        cell.Landmarks.ShouldHaveSingleItem().Name.ShouldBe("Farmgate");
        cell.Dangers.ShouldHaveSingleItem().Road.ShouldBe(RoadKind.Alley);
    }

    private static MapCellCopy Cell(string key, params string[] names) =>
        MapCellCopy.Create(
            key,
            [new DangerForPhone(Guid.CreateVersion7(), "pothole", 23.7, 90.4, 90, null, RoadKind.Alley, default, false, 12, true, null)],
            [],
            names.Select(name => new LandmarkForPhone(Guid.CreateVersion7(), name, 23.7, 90.4)));
}
