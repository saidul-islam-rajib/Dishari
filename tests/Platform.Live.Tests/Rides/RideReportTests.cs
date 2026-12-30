using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Live.Application.Access;
using Platform.Live.Application.Rides;
using Platform.Live.Domain.Rides;
using Platform.Live.Infrastructure.Persistence;
using Platform.Live.Tests.Running;
using Platform.Testing;

namespace Platform.Live.Tests.Rides;

public sealed class RideReportTests(Containers containers)
{
    private static readonly RideCounts _good = new() { Minutes = 60, Warnings = 5, Repeats = 2, Late = 1, BatteryUsed = 8 };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Counts_of_rides_are_added_up_by_week()
    {
        await using var app = new LiveApp(containers);
        using var phone = app.CreateClient();
        using var team = app.SignIn(Permissions.ViewDangers);
        (await ReadWeeksAsync(team)).ShouldBeEmpty();

        (await SendAsync(phone, _good)).ShouldBeEmpty();
        (await SendAsync(phone, _good with { Minutes = 30, Failures = 1, Beeps = 3, NoMapSeconds = 60, BatteryUsed = null })).ShouldBeEmpty();
        app.Clock.Move(TimeSpan.FromDays(7));
        (await SendAsync(phone, _good with { PausedSeconds = 40, BatteryUsed = 4 })).ShouldBeEmpty();

        var weeks = await ReadWeeksAsync(team);
        weeks.Length.ShouldBe(2);
        weeks.ShouldAllBe(week => week.From.DayOfWeek == DayOfWeek.Sunday);
        (weeks[0].Rides, weeks[0].FailedRides, weeks[0].PausedSeconds, weeks[0].BatteryPercentAnHour).ShouldBe((1, 0, 40, 4));
        weeks[1].ShouldBe(new RideWeek(weeks[0].From.AddDays(-7), 2, 1, 90, 0, 60, 10, 4, 2, 3, 1, 8));

        app.Clock.Move(TimeSpan.FromDays(7 * 7));
        (await ReadWeeksAsync(team)).ShouldHaveSingleItem().Rides.ShouldBe(1);
    }

    [Fact]
    public async Task Counts_sent_twice_count_once()
    {
        await using var app = new LiveApp(containers);
        using var phone = app.CreateClient();
        using var team = app.SignIn(Permissions.ViewDangers);
        var id = Guid.CreateVersion7();

        (await SendAsync(phone, _good, id)).ShouldBeEmpty();
        (await SendAsync(phone, _good, id)).ShouldBeEmpty();

        (await ReadWeeksAsync(team)).ShouldHaveSingleItem().Rides.ShouldBe(1);
    }

    [Fact]
    public async Task The_vehicle_and_the_seat_are_kept_and_may_be_missing()
    {
        await using var app = new LiveApp(containers);
        using var phone = app.CreateClient();
        var id = Guid.CreateVersion7();
        var old = Guid.CreateVersion7();

        (await PostAsync(phone, new SendRideReport(id, "android", "1.0.0", _good, Vehicle.Bus, Seat.Passenger))).ShouldBeEmpty();
        (await SendAsync(phone, _good, old)).ShouldBeEmpty();
        (await PostAsync(phone, new SendRideReport(Guid.CreateVersion7(), "android", "1.0.0", _good, (Vehicle)99, (Seat)99)))
            .ShouldBe([RequestErrorCodes.OutOfRange, RequestErrorCodes.OutOfRange]);

        await using var scope = app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<LiveContext>();
        var kept = await context.Set<RideReport>().SingleAsync(report => report.Id == new RideReportId(id), Token);
        (kept.Vehicle, kept.Seat).ShouldBe((Vehicle.Bus, Seat.Passenger));
        (await context.Set<RideReport>().SingleAsync(report => report.Id == new RideReportId(old), Token)).Vehicle.ShouldBeNull();
    }

    [Fact]
    public async Task Impossible_counts_are_refused()
    {
        await using var app = new LiveApp(containers);
        using var phone = app.CreateClient();
        RideCounts[] wrong =
        [
            _good with { Minutes = -1 },
            _good with { Minutes = 1441 },
            _good with { PausedSeconds = -1 },
            _good with { NoMapSeconds = -1 },
            _good with { PausedSeconds = 3000, NoMapSeconds = 3000 },
            _good with { Warnings = 10_001 },
            _good with { Failures = -1 },
            _good with { BatteryUsed = 101 },
        ];

        foreach (var counts in wrong)
        {
            (await SendAsync(phone, counts)).ShouldBe([RequestErrorCodes.OutOfRange]);
        }

        (await SendAsync(phone, null)).ShouldBe([RequestErrorCodes.Required]);
        (await SendAsync(phone, _good, Guid.Empty)).ShouldBe([RequestErrorCodes.Required]);
        (await SendAsync(phone, _good, system: "")).ShouldBe([RequestErrorCodes.Required]);
        (await SendAsync(phone, _good, system: new string('a', 33))).ShouldBe([RequestErrorCodes.TooLong]);
    }

    [Fact]
    public async Task Only_the_team_reads_the_counts()
    {
        await using var app = new LiveApp(containers);
        using var guest = app.CreateClient();
        using var other = app.SignIn(Permissions.ChangeRoads);

        (await guest.GetAsync("/admin/ride-weeks", Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await other.GetAsync("/admin/ride-weeks", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(0, 0, 1800, false)]
    [InlineData(0, 0, 1801, true)]
    [InlineData(1, 0, 0, true)]
    [InlineData(0, 1, 0, true)]
    public void A_ride_failed_when_warnings_were_lost_or_long_away(int failures, int restarts, int paused, bool failed) =>
        new RideCounts { Minutes = 60, Failures = failures, Restarts = restarts, PausedSeconds = paused }.Failed(50).ShouldBe(failed);

    [Fact]
    public void The_alert_counters_start_at_zero_and_grow()
    {
        using var services = new ServiceCollection().AddMetrics().BuildServiceProvider();
        var meter = new RideMeter(services.GetRequiredService<IMeterFactory>());
        Dictionary<string, long> seen = [];
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, reader) =>
        {
            if (instrument.Meter.Name == RideMeter.MeterName && instrument.Meter.Scope == services.GetRequiredService<IMeterFactory>())
            {
                reader.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, _, _) => seen[instrument.Name] = value);
        listener.Start();

        listener.RecordObservableInstruments();
        seen.Values.ShouldBe([0, 0]);

        meter.Count(false);
        meter.Count(true);
        listener.RecordObservableInstruments();
        seen["platform.rides_reported"].ShouldBe(2);
        seen["platform.rides_failed"].ShouldBe(1);
    }

    private static async Task<RideWeek[]> ReadWeeksAsync(HttpClient team) =>
        await (await team.GetAsync("/admin/ride-weeks", Token)).ReadAsync<RideWeek[]>();

    private static Task<string[]> SendAsync(HttpClient phone, RideCounts? counts, Guid? id = null, string system = "android") =>
        PostAsync(phone, new SendRideReport(id ?? Guid.CreateVersion7(), system, "1.0.0", counts));

    private static async Task<string[]> PostAsync(HttpClient phone, SendRideReport report)
    {
        using var answer = await phone.PostAsJsonAsync("/ride-reports", report, Token);
        return answer.IsSuccessStatusCode ? [] : [.. await answer.ReadCodesAsync()];
    }
}
