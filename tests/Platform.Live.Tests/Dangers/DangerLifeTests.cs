using Platform.Application;
using Platform.Dangers;
using Platform.Live.Application.Dangers;
using Platform.Live.Domain.Dangers;
using Platform.Live.Tests.Running;
using Platform.Testing;

namespace Platform.Live.Tests.Dangers;

public sealed class DangerLifeTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_road_block_ends_alone_unless_it_is_confirmed_again()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var block = await team.AddAsync(DangerSamples.Other("road_block"));
        block.EndsAt.ShouldBe(block.AddedAt.AddMinutes(60));

        app.Clock.Move(TimeSpan.FromMinutes(50));
        var again = await (await team.ConfirmAsync(block)).ReadAsync<DangerView>();
        app.Clock.Move(TimeSpan.FromMinutes(59));
        (await team.ReadDangerAsync(block.Id)).Warns.ShouldBeTrue();

        app.Clock.Move(TimeSpan.FromMinutes(2));
        var ended = await team.ReadDangerAsync(block.Id);
        ended.Ended.ShouldBeTrue();
        ended.Warns.ShouldBeFalse();
        (await ListAsync(team, "")).ShouldBeEmpty();
        (await ListAsync(team, "?ended=true")).ShouldBe([block.Id]);

        (await (await team.ConfirmAsync(again)).ReadAsync<DangerView>()).Warns.ShouldBeTrue();
    }

    [Fact]
    public async Task A_hole_never_ends_or_asks_for_a_check_by_itself()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());

        app.Clock.Move(TimeSpan.FromDays(400));

        var later = await team.ReadDangerAsync(hole.Id);
        later.Warns.ShouldBeTrue();
        later.RecheckAt.ShouldBeNull();
        (await team.ReadRechecksAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Construction_asks_again_after_two_days()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var digging = await team.AddAsync(DangerSamples.Other("construction"));
        var slippery = await team.AddAsync(DangerSamples.Other("slippery"));
        digging.RecheckAt.ShouldBe(digging.AddedAt.AddHours(48));

        app.Clock.Move(TimeSpan.FromHours(47));
        (await team.ReadRechecksAsync()).ShouldBe([slippery.Id]);
        app.Clock.Move(TimeSpan.FromHours(1.1));
        (await team.ReadRechecksAsync()).ShouldBe([slippery.Id, digging.Id]);
        (await team.ReadDangerAsync(digging.Id)).Warns.ShouldBeTrue();

        await (await team.ConfirmAsync(digging)).ReadAsync<DangerView>();
        await (await team.RepairAsync(slippery)).ReadAsync<DangerView>();
        (await team.ReadRechecksAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_filled_hole_still_warns_and_is_checked_until_it_is_repaired()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());

        var filled = await (await team.FillAsync(hole)).ReadAsync<DangerView>();
        filled.Filled.ShouldBeTrue();
        filled.Warns.ShouldBeTrue();
        (await (await team.FillAsync(filled)).ReadCodesAsync()).ShouldBe([DangerErrorCodes.Unchanged]);

        app.Clock.Move(TimeSpan.FromHours(49));
        (await team.ReadRechecksAsync()).ShouldBe([hole.Id]);

        var open = await (await team.FillAsync(filled, filled: false)).ReadAsync<DangerView>();
        open.Filled.ShouldBeFalse();
        open.Warns.ShouldBeTrue();
        (await team.ReadRechecksAsync()).ShouldBeEmpty();
        (await team.ReadHistoryAsync(hole.Id)).Select(change => change.Kind)
            .ShouldBe([DangerChangeKind.WashedOut, DangerChangeKind.Filled, DangerChangeKind.Added]);
    }

    [Fact]
    public async Task A_repaired_hole_stops_warning_and_a_wrong_repair_is_undone()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());

        var repaired = await (await team.RepairAsync(hole)).ReadAsync<DangerView>();
        repaired.State.ShouldBe(DangerState.Repaired);
        repaired.Warns.ShouldBeFalse();
        (await (await team.RepairAsync(repaired)).ReadCodesAsync()).ShouldBe([DangerErrorCodes.Closed]);
        (await (await team.ConfirmAsync(repaired)).ReadCodesAsync()).ShouldBe([DangerErrorCodes.Closed]);
        (await (await team.FillAsync(repaired)).ReadCodesAsync()).ShouldBe([DangerErrorCodes.Closed]);
        (await ListAsync(team, "?state=Repaired")).ShouldBe([hole.Id]);

        (await (await team.UndoAsync(repaired)).ReadAsync<DangerView>()).Warns.ShouldBeTrue();
    }

    [Fact]
    public async Task An_open_manhole_cant_be_closed_or_renamed_without_a_visit()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var manhole = await team.AddAsync(DangerSamples.Other("open_manhole"));

        (await (await team.RepairAsync(manhole)).ReadCodesAsync()).ShouldBe([DangerErrorCodes.VisitNeeded]);
        (await (await team.ChangeAsync(manhole, DangerSamples.Other("bricks"))).ReadCodesAsync()).ShouldBe([DangerErrorCodes.VisitNeeded]);
        (await (await team.SplitAsync(manhole, DangerSamples.Other("bricks"), DangerSamples.Other("bricks"))).ReadCodesAsync())
            .ShouldBe([DangerErrorCodes.VisitNeeded]);
        (await (await team.FillAsync(manhole)).ReadCodesAsync()).ShouldBe([DangerErrorCodes.CantBeFilled]);

        app.Clock.Move(TimeSpan.FromDays(30));
        (await team.ReadDangerAsync(manhole.Id)).Warns.ShouldBeTrue();
    }

    [Fact]
    public async Task A_new_type_brings_its_own_end_time()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var other = await team.AddAsync(DangerSamples.Other("other"));

        var block = await (await team.ChangeAsync(other, DangerSamples.Other("road_block"))).ReadAsync<DangerView>();
        block.EndsAt.ShouldNotBeNull();
        (await (await team.ChangeAsync(block, DangerSamples.Other("bricks"))).ReadAsync<DangerView>()).EndsAt.ShouldBeNull();
    }

    private static async Task<Guid[]> ListAsync(HttpClient team, string query) =>
    [
        .. (await (await team.GetAsync($"{DangerSamples.Path}{query}", Token)).ReadAsync<Page<DangerView>>())
            .Items.Select(danger => danger.Id),
    ];
}
