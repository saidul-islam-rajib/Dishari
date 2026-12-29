using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Platform.Application;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Live.Application.Dangers;
using Platform.Live.Domain.Dangers;
using Platform.Live.Tests.Running;
using Platform.Testing;

namespace Platform.Live.Tests.Dangers;

public sealed class DangerHistoryTests(LiveApp app) : IClassFixture<LiveApp>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_change_shows_and_the_last_one_can_be_undone_once()
    {
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());
        var moved = await (await team.ChangeAsync(hole, DangerSamples.Hole(23.7805))).ReadAsync<DangerView>();

        var back = await (await team.UndoAsync(moved)).ReadAsync<DangerView>();
        back.Details.ShouldBe(hole.Details);
        back.Version.ShouldBe(3);

        (await (await team.UndoAsync(moved)).ReadCodesAsync()).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await (await team.UndoAsync(back)).ReadCodesAsync()).ShouldBe([DangerErrorCodes.NothingToUndo]);

        var history = await team.ReadHistoryAsync(hole.Id);
        history.Select(change => change.Kind)
            .ShouldBe([DangerChangeKind.Undone, DangerChangeKind.Changed, DangerChangeKind.Added]);
        history.ShouldAllBe(change => change.Reason == "Test");
        history[1].Facts.Details.Place.Latitude.ShouldBe(23.7805);
    }

    [Fact]
    public async Task Undoing_the_first_step_removes_the_danger_and_keeps_its_history()
    {
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());

        var removed = await (await team.UndoAsync(hole)).ReadAsync<DangerView>();

        removed.State.ShouldBe(DangerState.Removed);
        removed.Warns.ShouldBeFalse();
        (await team.ReadHistoryAsync(hole.Id)).Length.ShouldBe(2);
        (await (await team.ChangeAsync(removed, DangerSamples.Hole(23.79))).ReadCodesAsync()).ShouldBe([DangerErrorCodes.Closed]);
    }

    [Fact]
    public async Task Merged_holes_warn_once_with_the_worst_size_and_can_be_undone()
    {
        using var team = app.SignInTeam();
        var kept = await team.AddAsync(DangerSamples.Hole(depth: 3) with { Direction = 350 });
        var other = await team.AddAsync(DangerSamples.Hole(23.7801, depth: 12) with { Direction = 10, NearOtherRoad = true });
        kept.Warns.ShouldBeFalse();

        var merged = await (await team.MergeAsync(kept, other)).ReadAsync<DangerView>();
        merged.Warns.ShouldBeTrue();
        merged.Details.Size!.DepthCm.ShouldBe(12);
        merged.Details.NeedsRoadMatch.ShouldBeTrue();
        var gone = await team.ReadDangerAsync(other.Id);
        gone.State.ShouldBe(DangerState.Merged);
        gone.MergedInto.ShouldBe(kept.Id);
        gone.Warns.ShouldBeFalse();

        await (await team.UndoAsync(gone)).ReadAsync<DangerView>();
        (await team.ReadDangerAsync(kept.Id)).Details.ShouldBe(kept.Details);
        (await team.ReadDangerAsync(other.Id)).State.ShouldBe(DangerState.Active);
    }

    [Fact]
    public async Task A_merge_cant_be_undone_after_a_later_change()
    {
        using var team = app.SignInTeam();
        var kept = await team.AddAsync(DangerSamples.Hole());
        var other = await team.AddAsync(DangerSamples.Hole(23.7801));
        var merged = await (await team.MergeAsync(kept, other)).ReadAsync<DangerView>();
        await (await team.ChangeAsync(merged, DangerSamples.Hole(23.7802))).ReadAsync<DangerView>();

        (await (await team.UndoAsync(await team.ReadDangerAsync(other.Id))).ReadCodesAsync()).ShouldBe([DangerErrorCodes.ChangedLater]);
        (await team.ReadDangerAsync(other.Id)).State.ShouldBe(DangerState.Merged);
    }

    [Fact]
    public async Task Dangers_that_differ_are_never_merged()
    {
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());
        var both = await team.AddAsync(DangerSamples.Hole() with { Direction = null });
        var opposite = await team.AddAsync(DangerSamples.Hole() with { Direction = 270 });
        var raised = await team.AddAsync(DangerSamples.Hole() with { Height = RoadHeight.Raised });
        var lane = await team.AddAsync(DangerSamples.Hole() with { Road = RoadKind.ServiceLane });
        var far = await team.AddAsync(DangerSamples.Hole(23.7806));
        var patch = await team.AddAsync(DangerSamples.Hole() with { Type = "bad_patch" });

        (await CodesAsync(hole, patch)).ShouldBe([DangerErrorCodes.DifferentTypes]);
        (await CodesAsync(hole, opposite)).ShouldBe([DangerErrorCodes.DifferentDirections]);
        (await CodesAsync(hole, both)).ShouldBe([DangerErrorCodes.DifferentDirections]);
        (await CodesAsync(hole, raised)).ShouldBe([DangerErrorCodes.DifferentRoads]);
        (await CodesAsync(hole, lane)).ShouldBe([DangerErrorCodes.DifferentRoads]);
        (await CodesAsync(hole, far)).ShouldBe([DangerErrorCodes.TooFarApart]);
        (await CodesAsync(hole, hole)).ShouldBe([DangerErrorCodes.OthersNeeded]);
        (await CodesAsync(hole)).ShouldBe([DangerErrorCodes.OthersNeeded]);
        (await CodesAsync(hole, both with { Version = 9 })).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await CodesAsync(hole, both with { Id = Guid.NewGuid() })).ShouldBe([DangerErrorCodes.Unknown]);

        await (await team.MergeAsync(both, hole, opposite)).ReadAsync<DangerView>();
        (await CodesAsync(await team.ReadDangerAsync(both.Id), await team.ReadDangerAsync(hole.Id)))
            .ShouldBe([DangerErrorCodes.Closed]);

        async Task<string[]> CodesAsync(DangerView kept, params DangerView[] others) =>
            await (await team.MergeAsync(kept, others)).ReadCodesAsync();
    }

    [Fact]
    public async Task The_details_of_an_answer_can_be_sent_back_as_they_are()
    {
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());
        var answer = await team.GetFromJsonAsync<JsonElement>($"{DangerSamples.Path}/{hole.Id}", Token);
        var details = answer.GetProperty("details");

        var parts = await (await team.PostAsJsonAsync(
            $"{DangerSamples.Path}/split",
            new { hole.Id, hole.Version, parts = new[] { details, details }, reason = "Two holes" },
            Token)).ReadAsync<DangerView[]>();

        parts.Select(part => part.Details).ShouldBe([hole.Details, hole.Details]);
    }

    [Fact]
    public async Task A_split_hole_becomes_two_and_undo_joins_them_again()
    {
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());

        (await (await team.SplitAsync(hole, DangerSamples.Hole())).ReadCodesAsync()).ShouldBe([DangerErrorCodes.PartsNeeded]);
        (await (await team.SplitAsync(hole, DangerSamples.Hole(), DangerSamples.Hole(0, 0))).ReadCodesAsync())
            .ShouldBe([DangerErrorCodes.OutsideArea]);
        (await (await team.SplitAsync(hole, DangerSamples.Hole(), DangerSamples.Hole(depth: 9999))).ReadFieldsAsync())
            .ShouldBe(["parts[1].depthCm"]);
        (await (await team.SplitAsync(
            hole, DangerSamples.Hole(), DangerSamples.Hole() with { Place = new PlaceInput(null, 90.4) })).ReadFieldsAsync())
            .ShouldBe(["parts[1].place.latitude"]);

        var parts = await (await team.SplitAsync(hole, DangerSamples.Hole(), DangerSamples.Hole(23.7803)))
            .ReadAsync<DangerView[]>();
        parts.Length.ShouldBe(2);
        parts[0].Id.ShouldBe(hole.Id);
        parts.ShouldAllBe(part => part.Warns);

        await (await team.UndoAsync(parts[1])).ReadAsync<DangerView>();
        (await team.ReadDangerAsync(parts[1].Id)).State.ShouldBe(DangerState.Removed);
        var joined = await team.ReadDangerAsync(hole.Id);
        joined.State.ShouldBe(DangerState.Active);
        joined.Details.ShouldBe(hole.Details);
        (await (await team.SplitAsync(await team.ReadDangerAsync(parts[1].Id), DangerSamples.Hole(), DangerSamples.Hole(23.7803)))
            .ReadCodesAsync()).ShouldBe([DangerErrorCodes.Closed]);
    }

    [Fact]
    public async Task Too_many_at_once_are_refused()
    {
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());
        DangerView[] others = [.. Enumerable.Range(0, 20).Select(_ => hole with { Id = Guid.NewGuid() })];
        DangerInput[] parts = [.. Enumerable.Range(0, 21).Select(_ => DangerSamples.Hole())];

        (await (await team.MergeAsync(hole, others)).ReadCodesAsync()).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await (await team.SplitAsync(hole, parts)).ReadCodesAsync()).ShouldBe([RequestErrorCodes.OutOfRange]);
    }

    [Fact]
    public async Task The_history_of_an_unknown_danger_is_not_found()
    {
        using var team = app.SignInTeam();
        (await team.GetAsync($"{DangerSamples.Path}/{Guid.NewGuid()}/history", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
