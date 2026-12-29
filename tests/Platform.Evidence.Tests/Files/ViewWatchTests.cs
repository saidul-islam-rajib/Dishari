using System.Diagnostics.Metrics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Domain.Misuse;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Domain.Viewing;
using Platform.Evidence.Infrastructure.Files;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;
using Platform.Testing;

namespace Platform.Evidence.Tests.Files;

public sealed class ViewWatchTests(Containers containers)
{
    private const int Noon = 12;
    private const int Midnight = 0;

    private static readonly TimeSpan _justOverAnHour = TimeSpan.FromMinutes(61);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_busy_day_goes_on_when_each_hour_stays_within_the_limit()
    {
        await using var app = await StartAsync(Noon, day: 2, night: 1);
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        var files = await AddAsync(app, 4);

        (await ViewAsync(staff, files[0], files[0], files[1], files[0])).ShouldAllBe(status => status == HttpStatusCode.OK);
        app.Clock.Move(_justOverAnHour);
        (await ViewAsync(staff, files[2], files[3])).ShouldAllBe(status => status == HttpStatusCode.OK);
        app.Clock.Move(_justOverAnHour);
        (await ViewAsync(staff, files[0], files[1])).ShouldAllBe(status => status == HttpStatusCode.OK);
    }

    [Fact]
    public async Task Unusual_viewing_stops_alone_is_recorded_once_and_ends_after_its_time()
    {
        await using var app = await StartAsync(Noon, day: 2, night: 1);
        await app.SetAsync(EvidenceSettings.ViewStopHours, "2");
        using var staff = app.SignIn(out var account, Permissions.ReviewReports);
        using var colleague = app.SignIn(out _, Permissions.ReviewReports);
        var files = await AddAsync(app, 3);
        ReadStops(app).ShouldBe(0);

        (await ViewAsync(staff, files)).ShouldBe([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests]);
        using var refused = await staff.GetAsync(PathOf(files[0]), Token);
        (await refused.ReadCodesAsync()).ShouldBe([UploadErrorCodes.ViewingStopped]);
        (await ViewAsync(colleague, files[0])).ShouldBe([HttpStatusCode.OK]);

        ReadStops(app).ShouldBe(1);
        app.ReadAbout(account, "access.events").ShouldHaveSingleItem().Body.ShouldContain(ViewWatch.StoppedAction);
        app.Clock.Move(_justOverAnHour);
        (await ViewAsync(staff, files[0])).ShouldBe([HttpStatusCode.TooManyRequests]);
        app.Clock.Move(_justOverAnHour);
        (await ViewAsync(staff, files[0])).ShouldBe([HttpStatusCode.OK]);
    }

    [Fact]
    public async Task Another_team_member_ends_the_stop_early_and_the_count_starts_again()
    {
        await using var app = await StartAsync(Noon, day: 2, night: 1);
        using var staff = app.SignIn(out var account, Permissions.ReviewReports, Permissions.ManageRiders);
        using var leader = app.SignIn(out _, Permissions.ManageRiders);
        var files = await AddAsync(app, 4);
        (await ReadStoppedAsync(leader)).ShouldBeEmpty();
        await ViewAsync(staff, files[..3]);

        var stopped = (await ReadStoppedAsync(leader)).ShouldHaveSingleItem();
        (stopped.AccountId, stopped.MayDecide).ShouldBe((account, true));
        (await ReadStoppedAsync(staff)).ShouldHaveSingleItem().MayDecide.ShouldBeFalse();
        (await (await ResumeAsync(staff, account)).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.OwnAccount]);
        (await ResumeAsync(leader, account, " ")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await (await ResumeAsync(leader, Guid.NewGuid())).ReadCodesAsync()).ShouldBe([UploadErrorCodes.NotStopped]);

        var both = await Task.WhenAll(ResumeAsync(leader, account), ResumeAsync(leader, account));

        both.Count(answer => answer.IsSuccessStatusCode).ShouldBe(1);
        (await ReadStoppedAsync(leader)).ShouldBeEmpty();
        app.Clock.Move(TimeSpan.FromMinutes(1));
        (await ViewAsync(staff, files[0], files[1], files[2])).ShouldBe(
            [HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests]);
    }

    [Fact]
    public async Task Many_requests_at_the_same_moment_do_not_get_past_the_limit()
    {
        await using var app = await StartAsync(Noon, day: 3, night: 1);
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        var files = await AddAsync(app, 8);

        var answers = await Task.WhenAll(files.Select(file => ViewAsync(staff, file)));

        answers.Count(answer => answer.Single() == HttpStatusCode.OK).ShouldBeLessThanOrEqualTo(3);
        ReadStops(app).ShouldBe(1);
    }

    [Fact]
    public async Task The_night_has_its_own_limit_and_does_not_count_the_evening()
    {
        await using var app = await StartAsync(Midnight, day: 3, night: 2, before: TimeSpan.FromMinutes(5));
        await app.SetAsync(EvidenceSettings.NightFromHour, "0");
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        var files = await AddAsync(app, 6);
        (await ViewAsync(staff, files[..3])).ShouldAllBe(status => status == HttpStatusCode.OK);

        app.Clock.Move(TimeSpan.FromMinutes(10));

        (await ViewAsync(staff, files[3..])).ShouldBe([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests]);
    }

    [Fact]
    public async Task A_right_taken_away_closes_a_file_that_is_already_open()
    {
        await using var app = await StartAsync(Noon, day: 2, night: 1);
        using var staff = app.SignIn(out var account, Permissions.ReviewReports);
        var files = await AddAsync(app, 1);
        (await ViewAsync(staff, files)).ShouldBe([HttpStatusCode.OK]);

        app.SignedIn.Change(account);

        (await ViewAsync(staff, files)).ShouldBe([HttpStatusCode.Forbidden]);
    }

    [Fact]
    public async Task A_file_that_cannot_be_opened_does_not_count()
    {
        await using var app = await StartAsync(Noon, day: 1, night: 1);
        using var phone = await app.SignInAsync();
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        var waiting = new SampleFile();
        await waiting.SendAsync(phone);
        var files = await AddAsync(app, 1);

        (await ViewAsync(staff, waiting.Id, Guid.NewGuid())).ShouldNotContain(HttpStatusCode.OK);
        (await ViewAsync(staff, files)).ShouldBe([HttpStatusCode.OK]);
    }

    [Fact]
    public async Task The_list_of_views_is_deleted_after_its_time()
    {
        await using var app = await StartAsync(Noon, day: 5, night: 5);
        await app.SetAsync(EvidenceSettings.ViewRecordDays, "1");
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        var files = await AddAsync(app, 2);
        await ViewAsync(staff, files[0]);
        app.Clock.Move(TimeSpan.FromHours(23));
        await ViewAsync(staff, files[1]);
        app.Clock.Move(TimeSpan.FromHours(2));

        await app.Services.GetServices<IHostedService>().OfType<FileSweep>().Single().SweepAsync(Token);

        (await app.UseAsync(services => services.GetRequiredService<EvidenceContext>()
            .Set<ViewedFile>().Select(view => view.UploadId).ToListAsync(Token))).ShouldBe([files[1]]);
    }

    private async Task<EvidenceApp> StartAsync(int hour, int day, int night, TimeSpan before = default)
    {
        var app = new EvidenceApp(containers);
        var zone = app.Services.GetRequiredService<LocalCalendar>().Zone;
        var wanted = app.Clock.GetDate(zone).AddDays(1).GetStart(zone).AddHours(hour) - before;
        app.Clock.Move(wanted - app.Clock.GetUtcNow());
        await app.SetAsync(EvidenceSettings.ViewsAnHour, day.ToString(CultureInfo.InvariantCulture));
        await app.SetAsync(EvidenceSettings.NightViewsAnHour, night.ToString(CultureInfo.InvariantCulture));
        return app;
    }

    private static string PathOf(Guid file) => $"/admin/uploads/{file}/file";

    private static async Task<List<HttpStatusCode>> ViewAsync(HttpClient staff, params Guid[] files)
    {
        var statuses = new List<HttpStatusCode>();

        foreach (var file in files)
        {
            using var answer = await staff.GetAsync(PathOf(file), Token);
            statuses.Add(answer.StatusCode);
        }

        return statuses;
    }

    private static async Task<StoppedViewer[]> ReadStoppedAsync(HttpClient staff) =>
        await (await staff.GetAsync("/admin/viewers/stopped", Token)).ReadAsync<StoppedViewer[]>();

    private static Task<HttpResponseMessage> ResumeAsync(HttpClient staff, Guid account, string reason = "Busy day") =>
        staff.PostAsJsonAsync("/admin/viewers/resume", new EndViewStop(account, reason), Token);

    private static async Task<Guid[]> AddAsync(EvidenceApp app, int count)
    {
        using var phone = await app.SignInAsync();
        var ids = new List<Guid>();

        for (var number = 0; number < count; number++)
        {
            var file = new SampleFile(contentType: "video/mp4");
            await file.SendAsync(phone);
            await app.CheckAsync(file, [1, 2, 3]);
            ids.Add(file.Id);
        }

        return [.. ids];
    }

    private static long ReadStops(EvidenceApp app)
    {
        app.Services.GetRequiredService<ViewMeter>();
        var stops = -1L;
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, self) =>
            {
                if (instrument.Name == "platform.file_viewers_stopped"
                    && ReferenceEquals(instrument.Meter.Scope, app.Services.GetRequiredService<IMeterFactory>()))
                {
                    self.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<long>((_, value, _, _) => stops = value);
        listener.Start();
        listener.RecordObservableInstruments();
        return stops;
    }
}
