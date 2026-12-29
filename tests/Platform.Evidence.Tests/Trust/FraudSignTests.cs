using System.Net;
using System.Text.Json;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Trust;
using Platform.Evidence.Tests.Reports;
using Platform.Evidence.Tests.Running;
using Platform.Testing;

namespace Platform.Evidence.Tests.Trust;

public sealed class FraudSignTests(Containers containers)
{
    private const double Latitude = 23.8399999;
    private const double Longitude = 90.4399999;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_honest_report_shows_no_sign_and_goes_live()
    {
        await using var app = await StartAsync();
        using var phone = app.SignIn(out _);
        (await SendAsync(app, phone, change: report => report with { PhoneMetres = 12 })).State.ShouldBe(ReportState.Approved);
    }

    [Theory]
    [InlineData(true, 6.0, null, FraudSign.PretendedPlace)]
    [InlineData(false, null, 301.0, FraudSign.WasElsewhere)]
    [InlineData(false, null, null, FraudSign.PlaceNotConfirmed)]
    public async Task What_the_phone_says_about_its_place_sends_the_report_to_a_person(
        bool pretended, double? accuracy, double? metres, FraudSign sign)
    {
        await using var app = await StartAsync();
        using var phone = app.SignIn(out _);
        var sent = await SendAsync(app, phone, change: report => report with
        {
            Pretended = pretended,
            AccuracyMetres = accuracy,
            PhoneMetres = metres,
        });
        sent.State.ShouldBe(ReportState.Waiting);
        (await ReadSignsAsync(app)).ShouldBe([sign]);
    }

    [Fact]
    public async Task A_place_chosen_near_the_phone_is_no_sign()
    {
        await using var app = await StartAsync();
        using var phone = app.SignIn(out _);
        (await SendAsync(app, phone, change: report => report with { AccuracyMetres = null, PhoneMetres = 300 }))
            .State.ShouldBe(ReportState.Approved);
    }

    [Theory]
    [InlineData(-1.0)]
    public async Task A_distance_below_zero_is_refused(double metres)
    {
        await using var app = await StartAsync();
        using var phone = app.SignIn(out _);
        (await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()) with { PhoneMetres = metres }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Nobody_is_in_two_far_places_at_once_whatever_order_the_reports_come_in()
    {
        await using var app = await StartAsync();
        using var phone = app.SignIn(out _);
        var now = app.Clock.GetUtcNow();
        await SendAsync(app, phone, change: report => report with { SeenAt = now });
        (await SendAsync(app, phone, north: 5000, change: report => report with { SeenAt = now.AddMinutes(-1) }))
            .State.ShouldBe(ReportState.Waiting);
        (await ReadSignsAsync(app)).ShouldBe([FraudSign.TooFast]);
        (await SendAsync(app, phone, north: 5000, change: report => report with { SeenAt = now.AddMinutes(-20) }))
            .Id.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public async Task A_ride_through_a_tunnel_is_honest()
    {
        await using var app = await StartAsync();
        using var phone = app.SignIn(out _);
        await SendAsync(app, phone);
        app.Clock.Move(TimeSpan.FromMinutes(2));
        var inside = await SendAsync(app, phone, north: 700, change: report => report with { AccuracyMetres = null });
        app.Clock.Move(TimeSpan.FromMinutes(2));
        var after = await SendAsync(app, phone, north: 2500, change: report => report with { AccuracyMetres = 45 });
        (inside.State, after.State).ShouldBe((ReportState.Waiting, ReportState.Approved));
    }

    [Fact]
    public async Task A_new_rider_is_checked_until_the_days_are_over()
    {
        await using var app = await StartAsync();
        await app.SetAsync(EvidenceSettings.NewRiderDays, "3");
        using var phone = app.SignIn(out _);
        (await SendAsync(app, phone)).State.ShouldBe(ReportState.Waiting);
        (await ReadSignsAsync(app)).ShouldBe([FraudSign.NewRider]);
        app.Clock.Move(TimeSpan.FromDays(3));
        (await SendAsync(app, phone, north: 100)).State.ShouldBe(ReportState.Approved);

        using var staff = app.SignIn(out _, Permissions.ManageRiders);
        using var trusted = app.SignIn(out var id);
        await staff.TrustAsync(id, trusted: true);
        (await SendAsync(app, trusted, north: 200)).State.ShouldBe(ReportState.Approved);
    }

    [Fact]
    public async Task The_third_report_of_one_hole_by_one_rider_is_a_sign()
    {
        await using var app = await StartAsync(riders: 5);
        using var phone = app.SignIn(out _);
        await SendAsync(app, phone);
        await SendAsync(app, phone);
        (await ReadSignsAsync(app)).ShouldBeEmpty();
        await SendAsync(app, phone);
        (await ReadSignsAsync(app, first: false)).ShouldBe([FraudSign.RepeatedReport]);
    }

    [Fact]
    public async Task Phones_that_always_travel_together_count_as_one()
    {
        await using var app = await StartAsync(riders: 3);
        using var one = app.SignIn(out _);
        using var two = app.SignIn(out _);
        using var three = app.SignIn(out _);
        using var later = app.SignIn(out _);

        async Task<ReportState> PassAsync(double north)
        {
            app.Clock.Move(TimeSpan.FromMinutes(20));
            await SendAsync(app, one, north);
            await SendAsync(app, two, north);
            return (await SendAsync(app, three, north)).State;
        }

        (await PassAsync(0)).ShouldBe(ReportState.Approved);
        (await PassAsync(500)).ShouldBe(ReportState.Approved);
        (await PassAsync(1000)).ShouldBe(ReportState.Waiting);
        (await ReadSignsAsync(app)).ShouldBe([FraudSign.TravelTogether]);

        app.Clock.Move(TimeSpan.FromMinutes(20));
        (await SendAsync(app, later, 1000)).State.ShouldBe(ReportState.Waiting);
        using var last = app.SignIn(out _);
        (await SendAsync(app, last, 1000)).State.ShouldBe(ReportState.Approved);
    }

    [Fact]
    public async Task Rejected_reports_lower_the_trust_which_the_rider_never_sees()
    {
        await using var app = await StartAsync();
        await app.SetAsync(EvidenceSettings.ReviewOn, "true");
        await app.SetAsync(EvidenceSettings.LowTrust, "45");
        using var phone = app.SignIn(out _);
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        var first = await SendAsync(app, phone);
        await staff.TakeAsync();
        await staff.DecideAsync(first.Id, ReviewKind.Reject);
        app.Clock.Move(TimeSpan.FromHours(1));
        await SendAsync(app, phone, north: 100);
        (await ReadSignsAsync(app)).ShouldBe([FraudSign.LowTrust]);

        var own = JsonDocument.Parse(await phone.GetStringAsync("/reports", Token)).RootElement.GetRawText();
        own.ShouldNotContain("sign", Case.Insensitive);
        own.ShouldNotContain("trust", Case.Insensitive);
    }

    private async Task<EvidenceApp> StartAsync(int riders = 1)
    {
        var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.SecondLookPercent, "0");
        await app.SetAsync(EvidenceSettings.FileWaitMinutes, "0");
        await app.SetAsync(EvidenceSettings.ReviewOn, "false");
        await app.SetAsync(EvidenceSettings.NewRiderDays, "0");
        await app.SetAsync(EvidenceSettings.RidersNeeded, riders.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return app;
    }

    private static async Task<IReadOnlyList<FraudSign>> ReadSignsAsync(EvidenceApp app, bool first = true)
    {
        using var staff = app.SignIn(out _, Permissions.ReviewReports);

        if (!first)
        {
            app.Clock.Move(TimeSpan.FromHours(1));
        }

        return (await staff.TakeAsync()).Item!.Signs;
    }

    private static async Task<ReportView> SendAsync(
        EvidenceApp app, HttpClient phone, double north = 0, Func<SendReport, SendReport>? change = null)
    {
        var report = ReportSamples.Create(app.Clock.GetUtcNow()) with
        {
            Place = new PlaceInput(Latitude + (north / Place.MetresPerDegree), Longitude),
        };
        return await (await phone.SendAsync(change?.Invoke(report) ?? report)).ReadAsync<ReportView>();
    }
}
