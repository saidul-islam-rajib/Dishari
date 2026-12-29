using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Evidence.Contracts.Events;
using Platform.Live.Application.Dangers;
using Platform.Live.Infrastructure.Dangers;
using Platform.Live.Tests.Running;
using Platform.Testing;

namespace Platform.Live.Tests.Dangers;

public sealed class WrongWarningTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_doubted_hole_is_checked_again_and_goes_on_warning()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());
        app.Clock.Move(TimeSpan.FromHours(1));
        var first = Guid.NewGuid();
        var since = app.Clock.GetUtcNow();

        await DoubtAsync(app, hole.Id, first, since);
        await DoubtAsync(app, hole.Id, first, since);
        app.Clock.Move(TimeSpan.FromHours(1));
        await DoubtAsync(app, hole.Id, Guid.NewGuid());

        (await team.ReadRechecksAsync()).ShouldBe([hole.Id]);
        var doubted = await team.ReadDangerAsync(hole.Id);
        (doubted.WrongWarnings, doubted.Warns, doubted.Version).ShouldBe((2, true, hole.Version));
        doubted.RecheckAt!.Value.ShouldBe(since, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task A_person_who_looked_settles_it_until_a_later_warning_is_wrong_too()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());
        app.Clock.Move(TimeSpan.FromHours(1));
        var before = app.Clock.GetUtcNow();
        var rider = Guid.NewGuid();
        await DoubtAsync(app, hole.Id, rider);
        app.Clock.Move(TimeSpan.FromHours(1));

        await (await team.ConfirmAsync(hole)).ReadAsync<DangerView>();
        await DoubtAsync(app, hole.Id, Guid.NewGuid(), before);
        (await team.ReadRechecksAsync()).ShouldBeEmpty();
        (await team.ReadDangerAsync(hole.Id)).WrongWarnings.ShouldBe(0);

        app.Clock.Move(TimeSpan.FromHours(1));
        await DoubtAsync(app, hole.Id, rider);
        (await team.ReadDangerAsync(hole.Id)).WrongWarnings.ShouldBe(1);
    }

    [Fact]
    public async Task A_repaired_or_unknown_hole_needs_no_look()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var hole = await team.AddAsync(DangerSamples.Hole());
        await (await team.RepairAsync(hole)).ReadAsync<DangerView>();
        app.Clock.Move(TimeSpan.FromHours(1));

        await DoubtAsync(app, hole.Id, Guid.NewGuid());
        await DoubtAsync(app, Guid.NewGuid(), Guid.NewGuid());

        (await team.ReadRechecksAsync()).ShouldBeEmpty();
        (await team.ReadDangerAsync(hole.Id)).WrongWarnings.ShouldBe(0);
    }

    [Fact]
    public async Task A_doubt_about_a_merged_hole_goes_to_the_hole_that_stayed()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var kept = await team.AddAsync(DangerSamples.Hole());
        var gone = await team.AddAsync(DangerSamples.Hole());
        await (await team.MergeAsync(kept, gone)).ReadAsync<DangerView>();
        app.Clock.Move(TimeSpan.FromHours(1));

        await DoubtAsync(app, gone.Id, Guid.NewGuid());

        (await team.ReadRechecksAsync()).ShouldBe([kept.Id]);
    }

    private static Task DoubtAsync(LiveApp app, Guid hole, Guid doubt, DateTimeOffset? warnedAt = null) =>
        new WarningDoubtedConsumer(app.Services.GetRequiredService<IServiceScopeFactory>())
            .HandleAsync(new WarningDoubted(hole, doubt, warnedAt ?? app.Clock.GetUtcNow()), Token);
}
