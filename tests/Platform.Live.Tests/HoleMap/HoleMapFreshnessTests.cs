using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Platform.Application;
using Platform.Dangers.Catalog;
using Platform.Domain;
using Platform.Live.Application;
using Platform.Live.Application.Access;
using Platform.Live.Application.Conditions;
using Platform.Live.Application.Dangers;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Application.HoleMap;
using Platform.Live.Application.Roads;
using Platform.Live.Domain.Conditions;
using Platform.Live.Domain.Dangers;
using Platform.Live.Domain.DangerTypes;
using Platform.Live.Domain.Roads;
using Platform.Live.Infrastructure.Dangers;
using Platform.Live.Infrastructure.DangerTypes;
using Platform.Live.Tests.Dangers;
using Platform.Live.Tests.Running;
using Platform.Testing;

namespace Platform.Live.Tests.HoleMap;

public sealed class HoleMapFreshnessTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_switched_off_type_leaves_open_phones_at_their_next_check()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignIn(Permissions.ViewDangers, Permissions.ChangeDangers, Permissions.ChangeDangerTypes);
        using var client = app.CreateClient();
        var breaker = await team.AddAsync(DangerSamples.Other("speed_breaker"));
        var hole = await team.AddAsync(DangerSamples.Hole());
        var phone = new PretendPhone(client);
        await phone.SyncAsync();
        phone.Dangers.ShouldBe([breaker.Id, hole.Id], ignoreOrder: true);

        await SwitchAsync(team, "speed_breaker", on: false, version: 0);
        (await phone.SyncAsync()).ShouldBeTrue();
        phone.Dangers.ShouldBe([hole.Id]);

        await SwitchAsync(team, "speed_breaker", on: true, version: 1);
        await phone.SyncAsync();
        phone.Dangers.ShouldBe([breaker.Id, hole.Id], ignoreOrder: true);
    }

    [Fact]
    public async Task A_type_without_places_also_tells_phones_that_types_changed()
    {
        await using var app = new LiveApp(containers);
        using var team = app.SignIn(Permissions.ChangeDangerTypes);
        using var client = app.CreateClient();
        var phone = new PretendPhone(client);
        await phone.SyncAsync();

        await SwitchAsync(team, "too_fast", on: false, version: 0);

        (await phone.SyncAsync()).ShouldBeTrue();
        phone.CellsLoaded.ShouldBe(0);
    }

    [Fact]
    public async Task A_restarted_server_gives_the_same_versions_so_phones_load_nothing_again()
    {
        var database = containers.NewDatabase();
        string? tag;

        await using (var before = new LiveApp(containers) { Database = database })
        {
            using var team = before.SignInTeam();
            await team.AddAsync(DangerSamples.Hole());
            await team.AddAsync(DangerSamples.Hole(23.7801));
            using var client = before.CreateClient();
            tag = (await client.GetAsync("/hole-map", Token)).Headers.ETag!.ToString();
        }

        await using var after = new LiveApp(containers) { Database = database };
        using var again = after.CreateClient();
        again.DefaultRequestHeaders.TryAddWithoutValidation("If-None-Match", tag);
        (await again.GetAsync("/hole-map", Token)).StatusCode.ShouldBe(HttpStatusCode.NotModified);
    }

    [Fact]
    public async Task Many_phones_at_the_same_moment_build_the_map_only_a_few_times()
    {
        var clock = new MovableClock();
        var store = Substitute.For<IDangerStore>();
        store.ListActiveAsync(default, Token).ReturnsForAnyArgs(async _ =>
        {
            await Task.Delay(50, Token);
            return (IReadOnlyList<Danger>)[];
        });
        await using var services = CreateServices(store, clock);
        using var reader = new HoleMapReader(
            services.GetRequiredService<IServiceScopeFactory>(), new HoleMapOptions(TimeSpan.FromSeconds(5)), clock);

        await Task.WhenAll(Enumerable.Range(0, 500).Select(_ => Task.Run(() => reader.ReadAsync(Token), Token)));

        store.ReceivedCalls().Count().ShouldBeInRange(1, 2);
    }

    [Fact]
    public async Task A_failed_build_is_tried_again_by_the_next_phone()
    {
        var clock = new MovableClock();
        var store = Substitute.For<IDangerStore>();
        store.ListActiveAsync(default, Token).ReturnsForAnyArgs(
            _ => throw new InvalidOperationException("off"),
            _ => Task.FromResult<IReadOnlyList<Danger>>([]));
        await using var services = CreateServices(store, clock);
        using var reader = new HoleMapReader(
            services.GetRequiredService<IServiceScopeFactory>(), new HoleMapOptions(TimeSpan.FromSeconds(5)), clock);

        await Should.ThrowAsync<InvalidOperationException>(() => reader.ReadAsync(Token));
        (await reader.ReadAsync(Token)).Index.Cells.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_open_app_always_asks_within_a_minute()
    {
        await using var app = new LiveApp(containers);
        var seconds = await app.UseAsync(async services =>
            (await services.GetRequiredService<ISettings>().ReadAsync(Token)).WholeNumber(LiveSettings.HoleMapRefreshSeconds));

        seconds.ShouldBeLessThan(60);
    }

    private static ServiceProvider CreateServices(IDangerStore store, TimeProvider clock)
    {
        var types = Substitute.For<IDangerTypeStore>();
        types.ReadAsync(Token).ReturnsForAnyArgs(new Dictionary<string, DangerType>());
        var roads = Substitute.For<IRoadStore>();
        roads.ListAsync(Token).ReturnsForAnyArgs(Array.Empty<RoadLine>());
        var landmarks = Substitute.For<ILandmarkStore>();
        landmarks.ListAsync(Token).ReturnsForAnyArgs(Array.Empty<Landmark>());
        var conditions = Substitute.For<IConditionStore>();
        conditions.ReadAsync(Token).ReturnsForAnyArgs(new Dictionary<string, Condition>());
        var settings = Substitute.For<ISettings>();
        settings.ReadAsync(Token).ReturnsForAnyArgs(
            new SettingValues(new Dictionary<string, string> { [LiveSettings.SeriousDepthCm] = "5" }));
        return new ServiceCollection()
            .AddSingleton(store)
            .AddSingleton(roads)
            .AddSingleton(landmarks)
            .AddSingleton(types)
            .AddSingleton(conditions)
            .AddSingleton(settings)
            .AddSingleton(clock)
            .AddSingleton<IDangerTypeCatalog>(new DangerTypeFile())
            .AddSingleton<IIdentifierSource, TimeOrderedIdentifierSource>()
            .AddSingleton(DangerRuleFile.Read())
            .AddScoped<DangerTypeReader>()
            .AddScoped<HoleMapBuilder>()
            .BuildServiceProvider();
    }

    private static async Task SwitchAsync(HttpClient team, string type, bool on, int version) =>
        await (await team.PutAsJsonAsync(
            "/admin/danger-types", new ChangeDangerType(type, on, null, null, version, "Test"), Token))
            .ReadAsync<DangerTypeForTeam>();
}
