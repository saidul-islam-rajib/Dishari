using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Application;
using Platform.Identity.Application.Access;
using Platform.Identity.Application.Licences;
using Platform.Identity.Contracts.Events;
using Platform.Identity.Domain.Licences;
using Platform.Identity.Infrastructure.Licences;
using Platform.Identity.Tests.Running;
using Platform.Testing;

namespace Platform.Identity.Tests.Licences;

public sealed class LicenceTests(Containers containers)
{
    private const string Path = "/admin/services";
    private const string Open = "/open-services";
    private const string Rides = "rides";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_service_is_off_until_its_licence_is_saved()
    {
        await using var app = Create();
        using var admin = Admin(app);
        using var guest = app.CreateClient();
        var rows = await admin.SeeAsync<IReadOnlyList<ServiceRow>>(Path);
        rows.ShouldContain(row => row.Service == Rides);
        rows.ShouldAllBe(row => !row.IsOn && !row.IsOpen && row.Licence == null && row.Version == 0);
        rows.ShouldAllBe(row => row.Texts["en"].Name.Length > 0 && row.Texts["en"].Help.Length > 0);
        (await guest.SeeAsync<OpenServices>(Open)).Services.ShouldBeEmpty();

        (await admin.TryAsync(Path, Change(app) with { Licence = null })).ShouldBe([LicenceErrorCodes.LicenceNeeded]);
        var saved = await admin.DoAsync<ServiceRow>(Path, Change(app));

        (saved.IsOn, saved.IsOpen, saved.Version).ShouldBe((true, true, 1));
        (await guest.SeeAsync<OpenServices>(Open)).Services.ShouldBe([Rides]);
        app.Heard!.Of<ServiceLicenceChanged>().ShouldHaveSingleItem()
            .ShouldBe(new ServiceLicenceChanged(Rides, true, Today(app).AddDays(1), 1));
    }

    [Theory]
    [InlineData(-10, -1, false)]
    [InlineData(1, 10, false)]
    [InlineData(-10, 0, true)]
    [InlineData(0, 0, true)]
    public async Task Only_a_licence_that_is_valid_today_opens_a_service(int first, int last, bool isOpen)
    {
        await using var app = Create();
        using var admin = Admin(app);
        var today = Today(app);
        var change = Change(app) with { Licence = new Licence("BRTA-1", "BRTA", today.AddDays(first), today.AddDays(last)) };

        (await admin.TryAsync(Path, change)).ShouldBe(isOpen ? [] : [LicenceErrorCodes.LicenceNeeded]);
        (await admin.TryAsync(Path, change with { Version = isOpen ? 1 : 0, IsOn = false })).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_service_closes_by_itself_after_the_last_day_and_when_the_licence_is_taken_away()
    {
        await using var app = Create();
        using var admin = Admin(app);
        await admin.DoAsync<ServiceRow>(Path, Change(app));
        app.Clock.Move(TimeSpan.FromDays(1));
        await WatchAsync(app);
        (await admin.SeeAsync<OpenServices>(Open)).Services.ShouldBe([Rides]);

        app.Clock.Move(TimeSpan.FromDays(1));
        (await admin.SeeAsync<OpenServices>(Open)).Services.ShouldBeEmpty();
        await WatchAsync(app);
        await WatchAsync(app);

        app.Heard!.Of<ServiceLicenceChanged>().Select(change => (change.IsOpen, change.Version)).ShouldBe([(true, 1), (false, 2)]);
        var row = await FindAsync(admin);
        (row.IsOn, row.Licence!.Number).ShouldBe((false, "BRTA-1"));
        await admin.DoAsync<ServiceRow>(Path, Change(app) with { Version = 2 });
        var gone = await admin.DoAsync<ServiceRow>(Path, Change(app) with { Version = 3, IsOn = false, Licence = null });
        (gone.IsOpen, gone.Licence).ShouldBe((false, null));
        app.Heard.Of<ServiceLicenceChanged>()[^1].ShouldBe(new ServiceLicenceChanged(Rides, false, null, 4));
    }

    [Fact]
    public async Task Wrong_changes_are_refused()
    {
        await using var app = Create();
        using var admin = Admin(app);
        using var viewer = app.SignIn(Permissions.ViewServices);
        var good = Change(app);
        var licence = good.Licence!;

        (await viewer.TryAsync(Path, good)).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await admin.TryAsync(Path, good with { Service = "flights" })).ShouldBe([LicenceErrorCodes.UnknownService]);
        (await admin.TryAsync(Path, good with { Service = null })).ShouldBe([LicenceErrorCodes.UnknownService]);
        (await admin.TryAsync(Path, good with { Reason = " " })).ShouldBe([RequestErrorCodes.Required]);
        (await admin.TryAsync(Path, good with { Licence = licence with { Number = "" } })).ShouldBe([RequestErrorCodes.Required]);
        (await admin.TryAsync(Path, good with { Licence = licence with { GivenBy = new string('a', 121) } })).ShouldBe([RequestErrorCodes.TooLong]);
        (await admin.TryAsync(Path, good with { Licence = licence with { LastDay = licence.FirstDay.AddDays(-1) } }))
            .ShouldBe([RequestErrorCodes.OutOfRange]);
        (await admin.TryAsync(Path, good with { Version = 1 })).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);

        var answers = await Task.WhenAll(admin.TryAsync(Path, good), admin.TryAsync(Path, good));
        answers.Count(codes => codes.Length == 0).ShouldBe(1);
        answers.Single(codes => codes.Length > 0).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
    }

    private static HttpClient Admin(IdentityApp app) => app.SignIn(Permissions.ViewServices, Permissions.ChangeServices);

    private static DateOnly Today(IdentityApp app) => DateOnly.FromDateTime(app.Clock.GetUtcNow().AddHours(6).DateTime);

    private static ChangeService Change(IdentityApp app) => new()
    {
        Service = Rides,
        Licence = new Licence("BRTA-1", "BRTA", Today(app), Today(app).AddDays(1)),
        IsOn = true,
        Reason = "Licence received",
    };

    private static async Task<ServiceRow> FindAsync(HttpClient admin) =>
        (await admin.SeeAsync<IReadOnlyList<ServiceRow>>(Path)).Single(row => row.Service == Rides);

    private static Task WatchAsync(IdentityApp app) =>
        app.Services.GetServices<IHostedService>().OfType<LicenceWatch>().Single().RunOnceAsync(Token);

    private IdentityApp Create() => new(containers) { Heard = new HeardEvents() };
}
