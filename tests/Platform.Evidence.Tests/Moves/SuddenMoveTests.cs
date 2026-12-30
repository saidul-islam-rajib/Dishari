using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Moves;
using Platform.Evidence.Domain.Misuse;
using Platform.Evidence.Domain.Moves;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Evidence.Tests.Misuse;
using Platform.Evidence.Tests.Reports;
using Platform.Evidence.Tests.Running;
using Platform.Testing;

namespace Platform.Evidence.Tests.Moves;

public sealed class SuddenMoveTests(Containers containers)
{
    private const double Latitude = 23.9099999;
    private const double Longitude = 90.3799999;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Three_riders_at_one_place_put_it_before_the_team_and_one_rider_never_does()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);
        using var first = app.SignIn(out var rider);

        for (var time = 0; time < 5; time++)
        {
            await SendAsync(app, first, time);
        }

        using var second = app.SignIn(out _);
        await SendAsync(app, second, 10, kind: MoveKind.Swerving);
        (await ListAsync(staff)).Items.ShouldBeEmpty();

        using var third = app.SignIn(out _);
        await SendAsync(app, third, -10);
        var shown = (await ListAsync(staff)).Items.ShouldHaveSingleItem();
        (shown.Riders, shown.Brakes, shown.Swerves, shown.Direction).ShouldBe((3, 6, 1, 90));
        JsonSerializer.Serialize(shown).ShouldNotContain(rider.ToString());
    }

    [Fact]
    public async Task Other_directions_and_far_places_are_not_counted_together()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);

        foreach (var (metres, direction) in new[] { (0, 90), (0, 270), (100, 90) })
        {
            using var phone = app.SignIn(out _);
            await SendAsync(app, phone, metres, direction);
        }

        (await ListAsync(staff)).Items.ShouldBeEmpty();
        (await CountAsync<SuddenPlace>(app)).ShouldBe(3);
        using var unsure = app.SignIn(out _);
        await SendAsync(app, unsure, 0, direction: null);
        (await CountAsync<SuddenPlace>(app)).ShouldBe(3);
    }

    [Fact]
    public async Task A_place_with_a_reported_danger_is_not_kept()
    {
        await using var app = await StartAsync();
        using var phone = app.SignIn(out _);
        (await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()) with { Place = At(5) })).EnsureSuccessStatusCode();

        await SendAsync(app, phone, 0);
        (await CountAsync<SuddenMove>(app)).ShouldBe(0);
        await SendAsync(app, phone, 100);
        (await CountAsync<SuddenMove>(app)).ShouldBe(1);
    }

    [Fact]
    public async Task A_closed_place_rests_and_can_come_back_later()
    {
        await using var app = await StartAsync();
        await app.SetAsync(EvidenceSettings.MoveRidersNeeded, "1");
        using var staff = SignInStaff(app);
        using var phone = app.SignIn(out _);
        await SendAsync(app, phone, 0);
        var place = (await ListAsync(staff)).Items.Single();

        (await CloseAsync(staff, place.Id, "")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CloseAsync(staff, place.Id)).EnsureSuccessStatusCode();
        (await (await CloseAsync(staff, place.Id)).ReadCodesAsync()).ShouldBe([MoveErrorCodes.NotWaiting]);
        (await (await CloseAsync(staff, Guid.NewGuid())).ReadCodesAsync()).ShouldBe([MoveErrorCodes.UnknownPlace]);
        await SendAsync(app, phone, 0);
        (await ListAsync(staff)).Items.ShouldBeEmpty();

        app.Clock.Move(TimeSpan.FromDays(31));
        await SendAsync(app, phone, 0);
        (await ListAsync(staff)).Items.Single().Id.ShouldNotBe(place.Id);
    }

    [Fact]
    public async Task The_list_comes_in_pages_and_only_for_reviewers()
    {
        await using var app = await StartAsync();
        await app.SetAsync(EvidenceSettings.MoveRidersNeeded, "1");
        using var staff = SignInStaff(app);
        using var phone = app.SignIn(out _);
        await SendAsync(app, phone, 0);
        await SendAsync(app, phone, 100);

        var first = await ListAsync(staff, "?size=1");
        first.HasMore.ShouldBeTrue();
        var second = await ListAsync(staff, $"?size=1&after={first.Items.Single().Id}");
        (second.HasMore, second.Items.Single().Id == first.Items.Single().Id).ShouldBe((false, false));
        (await phone.GetAsync("/admin/sudden-places", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CloseAsync(phone, second.Items.Single().Id)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Wrong_moves_are_refused_and_the_same_one_counts_once()
    {
        await using var app = await StartAsync();
        await app.SetAsync(EvidenceSettings.MovesADay, "2");
        using var guest = app.CreateClient();
        using var phone = app.SignIn(out _);
        var good = Create(app, 0);

        (await PostAsync(guest, good)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        foreach (var wrong in new[]
        {
            good with { Id = Guid.Empty },
            good with { Kind = (MoveKind)9 },
            good with { Place = null },
            good with { Place = new PlaceInput(null, null) },
            good with { Place = new PlaceInput(0, 0) },
            good with { Direction = 360 },
            good with { Hour = null },
            good with { Hour = app.Clock.GetUtcNow().AddDays(-100) },
        })
        {
            (await PostAsync(phone, wrong)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        (await PostAsync(phone, good)).EnsureSuccessStatusCode();
        (await PostAsync(phone, good)).EnsureSuccessStatusCode();
        (await PostAsync(phone, Create(app, 0))).EnsureSuccessStatusCode();
        (await (await PostAsync(phone, Create(app, 0))).ReadCodesAsync()).ShouldBe([MoveErrorCodes.TooMany]);
        (await CountAsync<SuddenMove>(app)).ShouldBe(2);
    }

    [Fact]
    public async Task A_blocked_rider_sends_nothing()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);
        using var phone = app.SignIn(out var rider);
        await staff.StepAsync(rider, StepKind.Block, serious: true);

        (await PostAsync(phone, Create(app, 0))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_rider_who_leaves_and_old_moves_are_forgotten()
    {
        await using var app = await StartAsync();
        using var phone = app.SignIn(out var rider);
        using var other = app.SignIn(out _);
        await SendAsync(app, phone, 0);
        await SendAsync(app, other, 0);

        await app.LeaveAsync(rider);
        (await CountAsync<SuddenMove>(app)).ShouldBe(1);

        await ForgetAsync(app, app.Clock.GetUtcNow().AddDays(-1));
        (await CountAsync<SuddenPlace>(app)).ShouldBe(1);
        await ForgetAsync(app, app.Clock.GetUtcNow());
        (await CountAsync<SuddenMove>(app), await CountAsync<SuddenPlace>(app)).ShouldBe((0, 0));
    }

    [Fact]
    public async Task What_the_phone_sends_is_understood()
    {
        await using var app = await StartAsync();
        var sample = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "phone-samples", "sudden-move.json"), Token);

        var read = JsonSerializer.Deserialize<SendSuddenMove>(sample, Responses.Format)!;
        read.ShouldBe(new SendSuddenMove(
            read.Id, MoveKind.Swerving, new PlaceInput(23.8, 90.4), 359, new DateTimeOffset(2026, 12, 28, 6, 0, 0, TimeSpan.Zero)));
    }

    private async Task<EvidenceApp> StartAsync()
    {
        var app = new EvidenceApp(containers);
        await app.UseAsync(async services =>
        {
            var context = services.GetRequiredService<EvidenceContext>();
            await context.Set<SuddenMove>().ExecuteDeleteAsync(Token);
            return await context.Set<SuddenPlace>().ExecuteDeleteAsync(Token);
        });
        return app;
    }

    private static HttpClient SignInStaff(EvidenceApp app) =>
        app.SignIn(out _, Permissions.ReviewReports, Permissions.ManageRiders);

    private static PlaceInput At(double north) => new(Latitude + (north / Place.MetresPerDegree), Longitude);

    private static SendSuddenMove Create(EvidenceApp app, double north, int? direction = 90, MoveKind kind = MoveKind.Braking) =>
        new(Guid.CreateVersion7(), kind, At(north), direction, app.Clock.GetUtcNow());

    private static async Task SendAsync(
        EvidenceApp app, HttpClient phone, double north, int? direction = 90, MoveKind kind = MoveKind.Braking) =>
        (await PostAsync(phone, Create(app, north, direction, kind))).EnsureSuccessStatusCode();

    private static Task<HttpResponseMessage> PostAsync(HttpClient phone, SendSuddenMove move) =>
        phone.PostAsJsonAsync("/sudden-moves", move, Token);

    private static async Task<Page<SuddenPlaceView>> ListAsync(HttpClient staff, string query = "") =>
        await (await staff.GetAsync($"/admin/sudden-places{query}", Token)).ReadAsync<Page<SuddenPlaceView>>();

    private static Task<HttpResponseMessage> CloseAsync(HttpClient staff, Guid id, string reason = "A traffic light") =>
        staff.PostAsJsonAsync("/admin/sudden-places/close", new CloseSuddenPlace(id, reason), Token);

    private static Task<int> CountAsync<T>(EvidenceApp app)
        where T : class =>
        app.UseAsync(services => services.GetRequiredService<EvidenceContext>().Set<T>().CountAsync(Token));

    private static Task<bool> ForgetAsync(EvidenceApp app, DateTimeOffset before) => app.UseAsync(async services =>
    {
        await services.GetRequiredService<IMoveStore>().ForgetBeforeAsync(before, Token);
        return true;
    });
}
