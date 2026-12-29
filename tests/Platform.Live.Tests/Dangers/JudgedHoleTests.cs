using Confluent.Kafka;
using Microsoft.Extensions.DependencyInjection;
using Platform.Dangers;
using Platform.Evidence.Contracts.Events;
using Platform.Live.Domain.Dangers;
using Platform.Live.Infrastructure.Dangers;
using Platform.Live.Tests.Running;
using Platform.Testing;
using Wolverine;

namespace Platform.Live.Tests.Dangers;

public sealed class JudgedHoleTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_approved_hole_warns_and_shows_who_approved_it()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var approved = Create(app);

        await KeepAsync(app, approved);
        await KeepAsync(app, approved);

        var hole = await team.ReadDangerAsync(approved.HoleId);
        (hole.Warns, hole.State, hole.Confirmation, hole.AddedBy, hole.Version).ShouldBe(
            (true, DangerState.Active, DangerConfirmation.ApprovedFromEvidence, approved.DecidedBy, 1));
        hole.Details.Lane.ShouldBe(RoadLane.Right);
        hole.Details.Size.ShouldBe(new DangerSize(12, 60, null, false));
        hole.ConfirmedAt.ShouldBe(approved.SeenAt, TimeSpan.FromMilliseconds(1));
        (await team.ReadHistoryAsync(approved.HoleId)).ShouldHaveSingleItem().Reason.ShouldBe("Deep");
    }

    [Fact]
    public async Task A_hole_that_riders_confirmed_shows_that_nobody_checked_it()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var confirmed = Create(app) with { DecidedBy = null };

        await KeepAsync(app, confirmed);
        var hole = await team.ReadDangerAsync(confirmed.HoleId);
        (hole.Warns, hole.Confirmation, hole.AddedBy).ShouldBe((true, DangerConfirmation.RiderConfirmed, null));
        (await team.ReadHistoryAsync(confirmed.HoleId)).ShouldHaveSingleItem().ChangedBy.ShouldBeNull();

        await KeepAsync(app, confirmed with { Number = 2, Approved = false });
        await KeepAsync(app, confirmed with { Number = 3, DecidedBy = Guid.NewGuid() });
        (await team.ReadDangerAsync(confirmed.HoleId)).Confirmation.ShouldBe(DangerConfirmation.ApprovedFromEvidence);
    }

    [Fact]
    public async Task An_undone_approval_stops_the_warning_and_a_new_one_brings_it_back()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var approved = Create(app);
        await KeepAsync(app, approved);

        await KeepAsync(app, approved with { Number = 2, Approved = false });
        await KeepAsync(app, approved);
        var hole = await team.ReadDangerAsync(approved.HoleId);
        (hole.Warns, hole.State).ShouldBe((false, DangerState.Removed));

        await KeepAsync(app, approved with { Number = 3 });
        hole = await team.ReadDangerAsync(approved.HoleId);
        (hole.Warns, hole.State, hole.Version).ShouldBe((true, DangerState.Active, 3));
    }

    [Fact]
    public async Task An_undo_that_arrives_first_keeps_the_hole_away()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var approved = Create(app);

        await KeepAsync(app, approved with { Number = 2, Approved = false });
        await KeepAsync(app, approved);

        (await team.GetAsync($"{DangerSamples.Path}/{approved.HoleId}", Token)).IsSuccessStatusCode.ShouldBeFalse();
    }

    [Fact]
    public async Task An_undo_after_the_repair_leaves_the_repaired_hole_as_it_is()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var approved = Create(app);
        await KeepAsync(app, approved);
        await team.RepairAsync(await team.ReadDangerAsync(approved.HoleId));

        await KeepAsync(app, approved with { Number = 2, Approved = false });
        await KeepAsync(app, approved with { Number = 3 });

        var hole = await team.ReadDangerAsync(approved.HoleId);
        (hole.State, hole.Version).ShouldBe((DangerState.Repaired, 2));
    }

    [Fact]
    public async Task A_road_block_seen_long_ago_doesnt_warn_any_more()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignInTeam();
        var approved = Create(app);
        var block = approved with
        {
            SeenAt = app.Clock.GetUtcNow().AddHours(-2),
            Details = approved.Details with { Type = "road_block", Size = null },
        };

        await KeepAsync(app, block);

        var shown = await team.ReadDangerAsync(block.HoleId);
        (shown.Warns, shown.Ended).ShouldBe((false, true));
    }

    [Fact]
    public async Task A_hole_that_breaks_the_rules_is_refused_loudly()
    {
        await using var app = new LiveApp(containers);
        var approved = Create(app);

        (await Should.ThrowAsync<InvalidOperationException>(
            () => KeepAsync(app, approved with { Details = approved.Details with { Size = null } })))
            .Message.ShouldContain(DangerErrorCodes.SizeNeeded);
        await KeepAsync(app, approved);
    }

    [Fact]
    public async Task The_decision_comes_through_kafka_and_the_state_goes_back()
    {
        await using var kafka = await Containers.StartKafkaAsync(Token);
        await using var app = new LiveApp(containers) { Kafka = kafka.GetBootstrapAddress() };
        using var team = app.SignInTeam();
        var approved = Create(app);
        await app.UseAsync(async services =>
        {
            await services.GetRequiredService<IMessageBus>()
                .PublishAsync(approved, new DeliveryOptions { PartitionKey = approved.HoleId.ToString() });
            return true;
        });

        (await Eventually.IsTrueAsync(
            async () => (await team.GetAsync($"{DangerSamples.Path}/{approved.HoleId}", Token)).IsSuccessStatusCode, Token)).ShouldBeTrue();

        using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = app.Kafka,
            GroupId = Guid.NewGuid().ToString(),
            AutoOffsetReset = AutoOffsetReset.Earliest,
        }).Build();
        consumer.Subscribe("live.events");
        string? told;

        do
        {
            told = consumer.Consume(TimeSpan.FromSeconds(30))?.Message.Value;
        }
        while (told is not null && !told.Contains(approved.HoleId.ToString(), StringComparison.Ordinal));

        told.ShouldBe($$"""{"holeId":"{{approved.HoleId}}","version":1,"active":true,"mergedInto":null}""");
    }

    private static HoleDecided Create(LiveApp app) => new(
        Guid.CreateVersion7(),
        1,
        Approved: true,
        new HoleDetails
        {
            Type = "pothole",
            Latitude = 23.78,
            Longitude = 90.4,
            Direction = 90,
            Lane = nameof(RoadLane.Right),
            Road = nameof(RoadKind.Main),
            Height = nameof(RoadHeight.Ground),
            Size = new HoleSize(12, 60, null, false),
            Source = nameof(DangerSource.Rider),
        },
        app.Clock.GetUtcNow().AddMinutes(-5),
        Guid.NewGuid(),
        app.Clock.GetUtcNow(),
        "Deep");

    private static Task KeepAsync(LiveApp app, HoleDecided decided) =>
        new HoleDecidedConsumer(app.Services.GetRequiredService<IServiceScopeFactory>()).HandleAsync(decided, Token);
}
