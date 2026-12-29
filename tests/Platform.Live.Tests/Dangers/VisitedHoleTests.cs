using Microsoft.Extensions.DependencyInjection;
using Platform.Evidence.Contracts.Events;
using Platform.Live.Domain.Dangers;
using Platform.Live.Infrastructure.Dangers;
using Platform.Live.Tests.Running;
using Platform.Testing;

namespace Platform.Live.Tests.Dangers;

public sealed class VisitedHoleTests(Containers containers)
{
    private const double MetresToDegrees = 1 / 111_195.0;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_visit_marks_the_hole_once()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());
        var visit = See(app, hole, metresAway: 15);

        await KeepAsync(app, visit);
        await KeepAsync(app, visit);

        var visited = await team.ReadDangerAsync(hole.Id);
        (visited.Confirmation, visited.State, visited.Warns, visited.Version).ShouldBe(
            (DangerConfirmation.Visited, DangerState.Active, true, hole.Version + 1));
        visited.ConfirmedAt.ShouldBe(visit.SeenAt, TimeSpan.FromMilliseconds(1));
        var last = (await team.ReadHistoryAsync(hole.Id))[0];
        (last.Kind, last.ChangedBy).ShouldBe((DangerChangeKind.Visited, visit.VisitedBy));
    }

    [Theory]
    [InlineData(100, 5)]
    [InlineData(21, 5)]
    [InlineData(5, 21)]
    public async Task Someone_too_far_away_or_unsure_of_the_place_has_not_visited(double metresAway, double accuracy)
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());

        await KeepAsync(app, See(app, hole, metresAway, accuracy));
        await KeepAsync(app, See(app, hole, metresAway, accuracy, repaired: true));

        var same = await team.ReadDangerAsync(hole.Id);
        (same.Version, same.State, same.Confirmation).ShouldBe((hole.Version, hole.State, hole.Confirmation));
    }

    [Fact]
    public async Task Only_a_visit_closes_an_open_manhole()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var manhole = await team.AddAsync(DangerSamples.Other("open_manhole"));
        (await team.RepairAsync(manhole)).IsSuccessStatusCode.ShouldBeFalse();

        await KeepAsync(app, See(app, manhole, 3, repaired: true));

        var closed = await team.ReadDangerAsync(manhole.Id);
        (closed.State, closed.Warns, closed.Confirmation).ShouldBe((DangerState.Repaired, false, DangerConfirmation.Visited));
    }

    [Fact]
    public async Task An_old_visit_that_arrives_late_closes_nothing()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var hole = await team.ReadDangerAsync((await team.AddAsync(DangerSamples.Hole())).Id);
        var late = See(app, hole, 3, repaired: true) with { SeenAt = hole.ConfirmedAt.AddHours(-1) };

        await KeepAsync(app, late);
        (await team.ReadDangerAsync(hole.Id)).State.ShouldBe(DangerState.Active);

        await KeepAsync(app, late with { Repaired = false });
        var visited = await team.ReadDangerAsync(hole.Id);
        (visited.Confirmation, visited.ConfirmedAt).ShouldBe((DangerConfirmation.Visited, hole.ConfirmedAt));
    }

    [Fact]
    public async Task A_repaired_or_unknown_hole_stays_as_it_is()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());
        await team.RepairAsync(hole);
        var repaired = await team.ReadDangerAsync(hole.Id);

        await KeepAsync(app, See(app, hole, 3));
        await KeepAsync(app, See(app, hole, 3) with { HoleId = Guid.CreateVersion7() });

        (await team.ReadDangerAsync(hole.Id)).Version.ShouldBe(repaired.Version);
    }

    [Fact]
    public async Task A_visit_to_a_merged_hole_counts_for_the_hole_that_was_kept()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var kept = await team.AddAsync(DangerSamples.Hole());
        var other = await team.AddAsync(DangerSamples.Hole(kept.Details.Place.Latitude + (4 * MetresToDegrees)));
        (await team.MergeAsync(kept, other)).IsSuccessStatusCode.ShouldBeTrue();

        await KeepAsync(app, See(app, other, 1));

        (await team.ReadDangerAsync(kept.Id)).Confirmation.ShouldBe(DangerConfirmation.Visited);
    }

    private static HoleVisited See(
        LiveApp app, Application.Dangers.DangerView hole, double metresAway, double accuracy = 5, bool repaired = false) => new(
        Guid.CreateVersion7(),
        hole.Id,
        repaired,
        hole.Details.Place.Latitude + (metresAway * MetresToDegrees),
        hole.Details.Place.Longitude,
        accuracy,
        DateTimeOffset.FromUnixTimeMilliseconds(app.Clock.GetUtcNow().AddMinutes(1).ToUnixTimeMilliseconds()),
        Guid.NewGuid());

    private static Task KeepAsync(LiveApp app, HoleVisited visit) =>
        new HoleVisitedConsumer(app.Services.GetRequiredService<IServiceScopeFactory>()).HandleAsync(visit, Token);
}
