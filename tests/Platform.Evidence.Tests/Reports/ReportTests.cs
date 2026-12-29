using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;
using Platform.Testing;

namespace Platform.Evidence.Tests.Reports;

public sealed class ReportTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_report_without_a_file_waits_and_arrives_only_once()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        var report = ReportSamples.Create(app.Clock.GetUtcNow());

        var first = await (await phone.SendAsync(report)).ReadAsync<ReportView>();
        app.Clock.Move(TimeSpan.FromDays(20));
        var again = await (await phone.SendAsync(report)).ReadAsync<ReportView>();

        (first.State, first.Type, first.Place, first.Note).ShouldBe(
            (ReportState.Waiting, "pothole", Place.Create(report.Place!.Latitude!.Value, 90.4001), "Beside the drain"));
        again.SentAt.ShouldBe(first.SentAt, TimeSpan.FromMilliseconds(1));
        (await ListAsync(phone)).Items.ShouldHaveSingleItem().Id.ShouldBe(report.Id);
    }

    [Fact]
    public async Task Two_copies_sent_at_once_become_one_report()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        var report = ReportSamples.Create(app.Clock.GetUtcNow());

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => phone.SendAsync(report)));

        answers.ShouldAllBe(answer => answer.IsSuccessStatusCode);
        (await ListAsync(phone)).Items.Count.ShouldBe(1);
    }

    [Fact]
    public async Task The_number_of_a_report_cant_be_used_for_another_one()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        using var other = app.SignIn(out _);
        var report = ReportSamples.Create(app.Clock.GetUtcNow());
        await phone.SendAsync(report);

        (await (await other.SendAsync(report)).ReadCodesAsync()).ShouldBe([ReportErrorCodes.AlreadyThere]);
        (await (await phone.SendAsync(report with { Direction = 91 })).ReadCodesAsync()).ShouldBe([ReportErrorCodes.AlreadyThere]);
        (await (await phone.SendAsync(report with { Files = [Guid.NewGuid()] })).ReadCodesAsync())
            .ShouldBe([ReportErrorCodes.AlreadyThere]);
    }

    [Fact]
    public async Task A_report_can_arrive_before_its_file_and_stays_when_the_file_is_refused()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        var file = new SampleFile();
        var report = ReportSamples.Create(app.Clock.GetUtcNow(), file.Id);

        (await (await phone.SendAsync(report)).ReadAsync<ReportView>()).Files
            .ShouldBe([new ReportFileView(file.Id, null, null, null, Hidden: false)]);
        await file.SendAsync(phone);
        await app.UseAsync(async services =>
        {
            var upload = await services.GetRequiredService<IUploadStore>().FindAsync(new UploadId(file.Id), Token);
            upload!.Refuse(UploadErrorCodes.Unreadable, "test");
            return await services.GetRequiredService<EvidenceContext>().SaveChangesAsync(Token);
        });

        var shown = (await ListAsync(phone)).Items.ShouldHaveSingleItem();
        shown.State.ShouldBe(ReportState.Waiting);
        shown.Files.ShouldBe(
            [new ReportFileView(file.Id, FileKind.Picture, UploadState.Leaving, UploadErrorCodes.Unreadable, Hidden: false)]);
    }

    [Fact]
    public async Task A_file_of_another_person_or_another_report_cant_be_used()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        using var other = await app.SignInAsync();
        var file = new SampleFile();
        await file.SendAsync(phone);
        var now = app.Clock.GetUtcNow();

        (await (await other.SendAsync(ReportSamples.Create(now, file.Id))).ReadCodesAsync()).ShouldBe([UploadErrorCodes.Unknown]);
        (await phone.SendAsync(ReportSamples.Create(now, file.Id, file.Id))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await (await phone.SendAsync(ReportSamples.Create(now, file.Id))).ReadCodesAsync()).ShouldBe([ReportErrorCodes.FileUsed]);
    }

    [Fact]
    public async Task A_file_that_was_named_first_by_someone_else_is_never_shown_to_them()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        using var other = await app.SignInAsync();
        var file = new SampleFile();
        await other.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow(), file.Id));
        await file.SendAsync(phone);

        (await ListAsync(other)).Items.ShouldHaveSingleItem().Files.ShouldHaveSingleItem().State.ShouldBeNull();
    }

    [Fact]
    public async Task A_wrong_report_is_refused_with_every_reason()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        var now = app.Clock.GetUtcNow();
        var good = ReportSamples.Create(now);

        await ShouldBeRefusedAsync(good with { Place = new PlaceInput(22.3569, 91.7832) }, DangerErrorCodes.OutsideArea);
        await ShouldBeRefusedAsync(good with { Place = new PlaceInput(91, 90.4) }, DangerErrorCodes.WrongPlace);
        await ShouldBeRefusedAsync(good with { Type = "unheard_of" }, DangerTypeErrorCodes.Unknown);
        await ShouldBeRefusedAsync(good with { Type = "water_over_hole" }, DangerErrorCodes.NotPlaced);
        await ShouldBeRefusedAsync(good with { Direction = 360 }, DangerErrorCodes.WrongDirection);
        await ShouldBeRefusedAsync(good with { Note = new string('a', 501) }, DangerErrorCodes.NoteTooLong);
        await ShouldBeRefusedAsync(good with { AccuracyMetres = 50.1 }, ReportErrorCodes.PlaceUnsure);
        await ShouldBeRefusedAsync(good with { AccuracyMetres = -1 }, ReportErrorCodes.PlaceUnsure);
        await ShouldBeRefusedAsync(good with { SeenAt = now.AddMinutes(6) }, ReportErrorCodes.WrongTime);
        await ShouldBeRefusedAsync(good with { SeenAt = now.AddDays(-14).AddMinutes(-1) }, ReportErrorCodes.WrongTime);
        await ShouldBeRefusedAsync(
            good with { Files = [.. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())] }, ReportErrorCodes.TooManyFiles);
        await ShouldBeRefusedAsync(
            good with { Direction = -1, AccuracyMetres = 80 }, DangerErrorCodes.WrongDirection, ReportErrorCodes.PlaceUnsure);
        await ShouldBeRefusedAsync(
            new SendReport(),
            RequestErrorCodes.Required, RequestErrorCodes.Required, RequestErrorCodes.Required, RequestErrorCodes.Required);
        await ShouldBeRefusedAsync(
            good with { Place = new PlaceInput(null, null) }, RequestErrorCodes.Required, RequestErrorCodes.Required);
        await ShouldBeRefusedAsync(good with { Files = [Guid.Empty] }, RequestErrorCodes.Required);
        (await ListAsync(phone)).Items.ShouldBeEmpty();

        async Task ShouldBeRefusedAsync(SendReport report, params string[] codes) =>
            (await (await phone.SendAsync(report)).ReadCodesAsync()).ShouldBe(codes);
    }

    [Theory]
    [InlineData(5, 50.0, 4, true)]
    [InlineData(-14 * 24 * 60, 0.0, 0, true)]
    [InlineData(0, null, 0, true)]
    [InlineData((-14 * 24 * 60) - 1, 0.0, 0, false)]
    [InlineData(6, 0.0, 0, false)]
    [InlineData(0, 50.1, 0, false)]
    [InlineData(0, double.NaN, 0, false)]
    [InlineData(0, 0.0, 5, false)]
    public void Each_limit_is_still_allowed_and_one_step_more_is_not(int minutes, double? accuracy, int files, bool allowed)
    {
        var now = DateTimeOffset.UnixEpoch.AddYears(50);
        var sighting = new Sighting
        {
            Type = "pothole",
            Latitude = 23.8,
            Longitude = 90.4,
            AccuracyMetres = accuracy,
            SeenAt = now.AddMinutes(minutes),
        };

        new ReportLimits(MostFiles: 4, LeastAccuracyMetres: 50, OldestDays: 14, ClockMinutes: 5)
            .Check(sighting, files, now).Succeeded.ShouldBe(allowed);
    }

    [Fact]
    public async Task A_person_can_send_only_so_many_reports_a_day()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        using var other = app.SignIn(out _);
        await app.SetAsync(EvidenceSettings.ReportsADay, "2");
        await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()));
        app.Clock.Move(TimeSpan.FromHours(1));
        await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()));

        var refused = await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()));
        refused.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await refused.ReadCodesAsync()).ShouldBe([ReportErrorCodes.TooMany]);
        (await other.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()))).StatusCode.ShouldBe(HttpStatusCode.OK);

        app.Clock.Move(TimeSpan.FromHours(23));
        (await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task People_see_only_their_own_reports_newest_first()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        using var other = app.SignIn(out _);
        using var guest = app.CreateClient();
        var old = ReportSamples.Create(app.Clock.GetUtcNow());
        await phone.SendAsync(old);
        app.Clock.Move(TimeSpan.FromMinutes(1));
        var newer = ReportSamples.Create(app.Clock.GetUtcNow());
        await phone.SendAsync(newer);
        await other.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()));

        var page = await ListAsync(phone, "?size=1");
        (page.Items.ShouldHaveSingleItem().Id, page.HasMore).ShouldBe((newer.Id, true));
        page = await ListAsync(phone, $"?size=1&after={newer.Id}");
        (page.Items.ShouldHaveSingleItem().Id, page.HasMore).ShouldBe((old.Id, false));
        (await phone.GetAsync("/reports?size=0", Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await guest.SendAsync(old)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task The_report_of_a_deleted_account_stays_without_the_person()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out var account);
        await app.LearnAsync(new AgeChanged(account, null, HasGuardian: false, 1));
        var report = ReportSamples.Create(app.Clock.GetUtcNow(), Guid.NewGuid());
        await phone.SendAsync(report);

        await app.LeaveAsync(account);

        (await ListAsync(phone)).Items.ShouldBeEmpty();
        var kept = await app.UseAsync(services =>
            services.GetRequiredService<IReportStore>().FindAsync(new ReportId(report.Id), Token));
        (kept!.ReporterId, kept.Sighting.Note, kept.Files.Count, kept.Sighting.Type).ShouldBe((null, null, 0, "pothole"));
    }

    private static async Task<Page<ReportView>> ListAsync(HttpClient phone, string query = "") =>
        await (await phone.GetAsync($"/reports{query}", Token)).ReadAsync<Page<ReportView>>();
}
