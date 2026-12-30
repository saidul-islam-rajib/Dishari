using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Application.Visits;
using Platform.Evidence.Contracts.Events;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Domain.Visits;
using Platform.Evidence.Infrastructure.Checks;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;
using Platform.Testing;
using Platform.Vision.Contracts.Events;

namespace Platform.Evidence.Tests.Visits;

public sealed class VisitTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_visit_counts_once_its_live_photo_is_checked()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out var account, Permissions.VisitHoles, Permissions.ReviewReports);
        await app.LearnAsync(new AgeChanged(account, null, HasGuardian: false, 1));
        var visit = Draw(app);

        (await SendAsync(staff, visit)).Proven.ShouldBeFalse();
        var file = new SampleFile().Named(visit.Files![0]);
        await file.SendAsync(staff);
        ReadVisited(app, visit.HoleId).ShouldBeEmpty();
        (await ReadVisitsAsync(staff, visit.HoleId)).ShouldBeEmpty();

        await CheckAsync(app, file.Id);
        await CheckAsync(app, file.Id);

        var told = ReadVisited(app, visit.HoleId).ShouldHaveSingleItem();
        (told.VisitId, told.VisitedBy, told.Repaired, told.AccuracyMetres).ShouldBe((visit.Id, account, false, 6d));
        var seen = (await ReadVisitsAsync(staff, visit.HoleId)).ShouldHaveSingleItem();
        (seen.Id, seen.VisitorId, seen.File.State).ShouldBe((visit.Id, account, UploadState.Checked));
        (await SendAsync(staff, visit)).Proven.ShouldBeTrue();
    }

    [Fact]
    public async Task A_photo_that_was_checked_first_proves_the_visit_at_once()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = await app.SignInAsync(Permissions.VisitHoles);
        var visit = Draw(app) with { Result = VisitResult.Repaired };
        await new SampleFile().Named(visit.Files![0]).SendAsync(staff);
        await CheckAsync(app, visit.Files[0]);

        (await SendAsync(staff, visit)).Proven.ShouldBeTrue();
        ReadVisited(app, visit.HoleId).ShouldHaveSingleItem().Repaired.ShouldBeTrue();
    }

    [Fact]
    public async Task A_photo_or_video_that_is_not_the_visitors_live_picture_proves_nothing()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = await app.SignInAsync(Permissions.VisitHoles);
        using var other = await app.SignInAsync(Permissions.VisitHoles);
        var ofOther = Draw(app);
        var video = Draw(app);
        await new SampleFile().Named(ofOther.Files![0]).SendAsync(other);
        await new SampleFile(contentType: "video/mp4").Named(video.Files![0]).SendAsync(staff);
        await SendAsync(staff, ofOther);
        await SendAsync(staff, video);

        await CheckAsync(app, ofOther.Files[0]);
        await CheckAsync(app, video.Files[0]);

        ReadVisited(app, ofOther.HoleId).ShouldBeEmpty();
        ReadVisited(app, video.HoleId).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_visit_that_can_not_be_true_is_refused()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = await app.SignInAsync(Permissions.VisitHoles);
        var good = Draw(app);
        (SendVisit Visit, string Code)[] wrong =
        [
            (good with { Pretended = true }, VisitErrorCodes.Pretended),
            (good with { AccuracyMetres = 5000 }, ReportErrorCodes.PlaceUnsure),
            (good with { AccuracyMetres = -1 }, ReportErrorCodes.PlaceUnsure),
            (good with { Place = new PlaceInput(91, 90.4) }, ReportErrorCodes.PlaceUnsure),
            (good with { Files = [] }, VisitErrorCodes.OnePicture),
            (good with { Files = null }, VisitErrorCodes.OnePicture),
            (good with { Files = [Guid.NewGuid(), Guid.NewGuid()] }, VisitErrorCodes.OnePicture),
            (good with { Place = null }, RequestErrorCodes.Required),
            (good with { AccuracyMetres = null }, RequestErrorCodes.Required),
            (good with { SeenAt = null }, RequestErrorCodes.Required),
            (good with { HoleId = Guid.Empty }, RequestErrorCodes.Required),
        ];

        foreach (var (visit, code) in wrong)
        {
            await ShouldFailAsync(await PostAsync(staff, visit), HttpStatusCode.BadRequest, code);
        }

        (await PostAsync(staff, good with { SeenAt = app.Clock.GetUtcNow().AddDays(2) })).IsSuccessStatusCode.ShouldBeFalse();
    }

    [Fact]
    public async Task Only_the_team_visits_and_a_photo_counts_for_one_visit()
    {
        await using var app = new EvidenceApp(containers);
        using var rider = await app.SignInAsync();
        using var staff = await app.SignInAsync(Permissions.VisitHoles);
        using var other = await app.SignInAsync(Permissions.VisitHoles);
        var visit = Draw(app);
        (await PostAsync(rider, visit)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await staff.GetAsync(PathOf(visit.HoleId), Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await SendAsync(staff, visit);

        await ShouldFailAsync(await PostAsync(other, visit), HttpStatusCode.Conflict, VisitErrorCodes.AlreadyThere);
        await ShouldFailAsync(
            await PostAsync(staff, Draw(app) with { Files = visit.Files }), HttpStatusCode.Conflict, ReportErrorCodes.FileUsed);
    }

    [Fact]
    public async Task Visits_come_newest_first_and_leave_with_their_visitor()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out var account, Permissions.VisitHoles, Permissions.ReviewReports);
        await app.LearnAsync(new AgeChanged(account, null, HasGuardian: false, 1));
        var first = Draw(app);
        var second = Draw(app) with { HoleId = first.HoleId, SeenAt = first.SeenAt!.Value.AddMinutes(2) };

        foreach (var visit in new[] { first, second })
        {
            await new SampleFile().Named(visit.Files![0]).SendAsync(staff);
            await SendAsync(staff, visit);
            await CheckAsync(app, visit.Files[0]);
        }

        (await ReadVisitsAsync(staff, first.HoleId)).Select(visit => visit.Id).ShouldBe([second.Id, first.Id]);
        (await ReadVisitsAsync(staff, first.HoleId, $"?after={second.Id}&size=1")).Select(visit => visit.Id).ShouldBe([first.Id]);
        (await ReadFilesAsync(staff, first.HoleId)).Select(file => file.Id).ShouldBe([second.Files![0], first.Files![0]], ignoreOrder: true);
        (await ReadFilesAsync(staff, Guid.CreateVersion7())).ShouldBeEmpty();
        using var visitor = await app.SignInAsync(Permissions.VisitHoles);
        (await visitor.GetAsync($"/admin/holes/{first.HoleId}/files", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await app.LeaveAsync(account);
        using var reviewer = await app.SignInAsync(Permissions.ReviewReports);
        (await ReadVisitsAsync(reviewer, first.HoleId)).ShouldBeEmpty();
    }

    private static SendVisit Draw(EvidenceApp app) => new()
    {
        Id = Guid.CreateVersion7(),
        HoleId = Guid.CreateVersion7(),
        Result = VisitResult.Found,
        Place = new PlaceInput(23.78, 90.4),
        AccuracyMetres = 6,
        SeenAt = app.Clock.GetUtcNow().AddMinutes(-5),
        Files = [Guid.CreateVersion7()],
    };

    private static async Task<ReportFileView[]> ReadFilesAsync(HttpClient staff, Guid hole) =>
        await (await staff.GetAsync($"/admin/holes/{hole}/files", Token)).ReadAsync<ReportFileView[]>();

    private static string PathOf(Guid hole) => $"/admin/holes/{hole}/visits";

    private static Task<HttpResponseMessage> PostAsync(HttpClient staff, SendVisit visit) =>
        staff.PostAsJsonAsync("/visits", visit, Responses.Format, Token);

    private static async Task<VisitKept> SendAsync(HttpClient staff, SendVisit visit) =>
        await (await PostAsync(staff, visit)).ReadAsync<VisitKept>();

    private static async Task<IReadOnlyList<VisitView>> ReadVisitsAsync(HttpClient staff, Guid hole, string query = "") =>
        (await (await staff.GetAsync(PathOf(hole) + query, Token)).ReadAsync<Page<VisitView>>()).Items;

    private static HoleVisited[] ReadVisited(EvidenceApp app, Guid hole) =>
    [
        .. app.ReadAbout(hole)
            .Where(sent => sent.Name == typeof(HoleVisited).FullName)
            .Select(sent => JsonSerializer.Deserialize<HoleVisited>(sent.Body, JsonSerializerOptions.Web)!),
    ];

    private static async Task ShouldFailAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.ShouldBe(status);
        (await response.ReadCodesAsync()).ShouldContain(code);
    }

    private static Task CheckAsync(EvidenceApp app, Guid file) => app.UseAsync(async services =>
    {
        await new CheckedFileConsumer(services.GetRequiredService<ICheckResults>(), services.GetRequiredService<IServiceScopeFactory>())
            .HandleAsync(new FileChecked(file, "image/jpeg", 7, "vision 1"), Token);
        return true;
    });
}
