using System.Net;
using System.Net.Http.Json;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Warnings;
using Platform.Evidence.Contracts.Events;
using Platform.Evidence.Domain.Misuse;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Warnings;
using Platform.Evidence.Tests.Misuse;
using Platform.Evidence.Tests.Running;
using Platform.Testing;

namespace Platform.Evidence.Tests.Warnings;

public sealed class WrongWarningTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_wrong_warning_tells_the_hole_map_without_naming_the_rider()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out var rider);
        var hole = Guid.NewGuid();
        var warned = app.Clock.GetUtcNow().AddHours(-1);

        (await SayAsync(phone, hole, warned)).IsSuccessStatusCode.ShouldBeTrue();
        (await SayAsync(phone, hole, warned)).IsSuccessStatusCode.ShouldBeTrue();
        (await SayAsync(phone, hole, warned.AddDays(-1))).IsSuccessStatusCode.ShouldBeTrue();
        (await SayAsync(phone, hole, warned.AddMinutes(30))).IsSuccessStatusCode.ShouldBeTrue();

        var told = app.ReadAbout(hole);
        told.Select(message => message.Name).ShouldAllBe(name => name == typeof(WarningDoubted).FullName);
        told.Count.ShouldBe(2);
        told.Select(message => message.Body.Split("doubtId")[1][..40]).Distinct().Count().ShouldBe(1);
        told.ShouldAllBe(message => !message.Body.Contains(rider.ToString()));
    }

    [Fact]
    public async Task Without_an_account_a_hole_or_a_real_time_nothing_is_taken()
    {
        await using var app = new EvidenceApp(containers);
        using var guest = app.CreateClient();
        using var phone = app.SignIn(out _);
        var now = app.Clock.GetUtcNow();

        (await SayAsync(guest, Guid.NewGuid(), now)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await SayAsync(phone, Guid.Empty, now)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await SayAsync(phone, Guid.NewGuid(), null)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        foreach (var wrong in new[] { now.AddDays(1), now.AddDays(-100) })
        {
            (await (await SayAsync(phone, Guid.NewGuid(), wrong)).ReadCodesAsync()).ShouldBe([ReportErrorCodes.WrongTime]);
        }
    }

    [Fact]
    public async Task The_number_in_a_day_is_limited_and_the_same_one_again_doesnt_count()
    {
        await using var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.WrongWarningsADay, "2");
        using var phone = app.SignIn(out _);
        var now = app.Clock.GetUtcNow();
        var first = Guid.NewGuid();

        await SayAsync(phone, first, now);
        await SayAsync(phone, first, now);
        (await SayAsync(phone, Guid.NewGuid(), now)).IsSuccessStatusCode.ShouldBeTrue();
        (await (await SayAsync(phone, Guid.NewGuid(), now)).ReadCodesAsync()).ShouldBe([WarningErrorCodes.TooMany]);
        (await SayAsync(phone, first, now)).IsSuccessStatusCode.ShouldBeTrue();

        app.Clock.Move(TimeSpan.FromHours(25));
        (await SayAsync(phone, Guid.NewGuid(), app.Clock.GetUtcNow())).IsSuccessStatusCode.ShouldBeTrue();
    }

    [Fact]
    public async Task A_blocked_rider_sends_none()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out _, Permissions.ManageRiders);
        using var phone = app.SignIn(out var rider);
        await staff.StepAsync(rider, StepKind.Block, serious: true);

        (await (await SayAsync(phone, Guid.NewGuid(), app.Clock.GetUtcNow())).ReadCodesAsync())
            .ShouldBe([MisuseErrorCodes.Blocked]);
    }

    [Fact]
    public async Task A_deleted_account_leaves_nothing_behind()
    {
        await using var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.WrongWarningsADay, "1");
        using var phone = app.SignIn(out var rider);
        await SayAsync(phone, Guid.NewGuid(), app.Clock.GetUtcNow());

        await app.LeaveAsync(rider);

        (await SayAsync(phone, Guid.NewGuid(), app.Clock.GetUtcNow())).IsSuccessStatusCode.ShouldBeTrue();
    }

    private static Task<HttpResponseMessage> SayAsync(HttpClient phone, Guid hole, DateTimeOffset? warnedAt) =>
        phone.PostAsJsonAsync("/warnings/wrong", new SayWarningWrong(hole, warnedAt), Token);
}
