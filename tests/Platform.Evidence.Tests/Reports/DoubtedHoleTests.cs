using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Misuse;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Domain.Misuse;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Trust;
using Platform.Evidence.Infrastructure.Reports;
using Platform.Evidence.Tests.Misuse;
using Platform.Evidence.Tests.Running;
using Platform.Live.Contracts.Events;
using Platform.Testing;

namespace Platform.Evidence.Tests.Reports;

public sealed class DoubtedHoleTests(Containers containers)
{
    private const double Latitude = 23.8599999;
    private const double Longitude = 90.4599999;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_live_hole_that_used_the_reports_is_listed()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);
        using var bad = app.SignIn(out var rider);
        using var good = app.SignIn(out _);
        var alone = await SendAsync(app, bad, 0);
        await SendAsync(app, good, 100);
        var helped = await SendAsync(app, bad, 100);
        var others = await SendAsync(app, good, 200);
        var rejected = await SendAsync(app, bad, 300);
        await DecideAllAsync(staff, rejected.Id);
        var waiting = await SendAsync(app, bad, 400);

        await staff.StepAsync(rider, StepKind.Block, serious: true);

        var listed = (await ReadAsync(staff)).Items;
        listed.Select(hole => (hole.Id, hole.Riders, hole.OtherRiders)).ShouldBe(
            [(alone.Id, 1, 0), (helped.JoinedTo!.Value, 2, 1)], ignoreOrder: true);
        listed.ShouldNotContain(hole => hole.Id == others.Id);
        listed.ShouldAllBe(hole => hole.MayDecide);
        var next = (await staff.TakeAsync()).Item!;
        (next.Report.Id, next.Signs.Contains(FraudSign.BlockedRider)).ShouldBe((waiting.Id, true));
        (await staff.ReadReportAsync(alone.Id)).Report.State.ShouldBe(ReportState.Approved);
    }

    [Fact]
    public async Task A_person_keeps_the_hole_or_takes_it_back()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);
        using var bad = app.SignIn(out var rider);
        var kept = await SendAsync(app, bad, 0);
        var taken = await SendAsync(app, bad, 100);
        await DecideAllAsync(staff);
        await staff.StepAsync(rider, StepKind.Block, serious: true);

        (await KeepAsync(staff, kept.Id, reason: " ")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await KeepAsync(staff, kept.Id)).IsSuccessStatusCode.ShouldBeTrue();
        (await (await KeepAsync(staff, kept.Id)).ReadCodesAsync()).ShouldBe([ReviewErrorCodes.NotDoubted]);
        (await (await KeepAsync(staff, Guid.NewGuid())).ReadCodesAsync()).ShouldBe([ReportErrorCodes.Unknown]);
        var left = (await ReadAsync(staff)).Items.ShouldHaveSingleItem();
        (await staff.UndoAsync(left.Id, left.Number)).IsSuccessStatusCode.ShouldBeTrue();
        (await ReadAsync(staff)).Items.ShouldBeEmpty();
        (await staff.TakeAsync()).Item!.Report.Id.ShouldBe(taken.Id);
    }

    [Fact]
    public async Task Without_reports_nothing_is_listed_and_a_lifted_block_clears_the_list()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);
        using var first = app.SignIn(out var one);
        using var second = app.SignIn(out var two);
        await staff.StepAsync(Guid.NewGuid(), StepKind.Block, serious: true);
        (await ReadAsync(staff)).Items.ShouldBeEmpty();

        await SendAsync(app, first, 0);
        await SendAsync(app, second, 0);
        await DecideAllAsync(staff);
        var blocks = new List<StepView>();

        foreach (var rider in new[] { one, two })
        {
            blocks.Add(await (await staff.StepAsync(rider, StepKind.Block, serious: true)).ReadAsync<StepView>());
        }

        await staff.LiftAsync(blocks[0].Id);
        (await ReadAsync(staff)).Items.ShouldHaveSingleItem().OtherRiders.ShouldBe(1);
        await staff.LiftAsync(blocks[1].Id);
        (await ReadAsync(staff)).Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_repaired_hole_needs_no_check_and_the_list_has_pages()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);
        using var bad = app.SignIn(out var rider);
        var gone = await SendAsync(app, bad, 0);
        await SendAsync(app, bad, 100);
        await SendAsync(app, bad, 200);
        await DecideAllAsync(staff);
        await staff.StepAsync(rider, StepKind.Block, serious: true);
        await new HoleStateConsumer(app.Services.GetRequiredService<IServiceScopeFactory>())
            .HandleAsync(new HoleStateChanged(gone.Id, 2, Active: false, MergedInto: null), Token);

        var page = await ReadAsync(staff, "?size=1");
        page.HasMore.ShouldBeTrue();
        var rest = await ReadAsync(staff, $"?size=1&after={page.Items.Single().Id}");
        rest.HasMore.ShouldBeFalse();
        new[] { page, rest }.SelectMany(part => part.Items).Select(hole => hole.Id).Distinct().Count().ShouldBe(2);
        rest.Items.ShouldNotContain(hole => hole.Id == gone.Id);
    }

    [Fact]
    public async Task Nobody_checks_a_hole_they_also_reported()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);
        using var member = SignInStaff(app);
        using var bad = app.SignIn(out var rider);
        var lead = await SendAsync(app, bad, 0);
        await SendAsync(app, member, 0);
        await DecideAllAsync(staff);
        await staff.StepAsync(rider, StepKind.Block, serious: true);
        (await ReadAsync(member)).Items.ShouldHaveSingleItem().MayDecide.ShouldBeFalse();
        (await (await KeepAsync(member, lead.Id)).ReadCodesAsync()).ShouldBe([ReviewErrorCodes.OwnReport]);
    }

    private async Task<EvidenceApp> StartAsync()
    {
        var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.SecondLookPercent, "0");
        await app.SetAsync(EvidenceSettings.FileWaitMinutes, "0");
        return app;
    }

    private static HttpClient SignInStaff(EvidenceApp app) =>
        app.SignIn(out _, Permissions.ReviewReports, Permissions.ManageRiders);

    private static async Task DecideAllAsync(HttpClient staff, Guid? rejected = null)
    {
        while ((await staff.TakeAsync()).Item is { } item)
        {
            var place = item.Report.Place;
            var answer = item.Report.Id == rejected
                ? await staff.DecideAsync(item.Report.Id, ReviewKind.Reject)
                : await staff.DecideAsync(item.Report.Id, ReviewKind.Approve, ReportSamples.Hole with
                {
                    Place = new PlaceInput(place.Latitude, place.Longitude),
                });
            answer.EnsureSuccessStatusCode();
        }
    }

    private static Task<HttpResponseMessage> KeepAsync(HttpClient staff, Guid id, string reason = "Seen again") =>
        staff.PostAsJsonAsync("/admin/reviews/doubted/keep", new KeepHole(id, reason), Token);

    private static async Task<Page<DoubtedHole>> ReadAsync(HttpClient staff, string query = "") =>
        await (await staff.GetAsync($"/admin/reviews/doubted{query}", Token)).ReadAsync<Page<DoubtedHole>>();

    private static async Task<ReportView> SendAsync(EvidenceApp app, HttpClient phone, double north) =>
        await (await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()) with
        {
            Place = new PlaceInput(Latitude + (north / Place.MetresPerDegree), Longitude),
        })).ReadAsync<ReportView>();
}
