using Microsoft.Extensions.DependencyInjection;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Identity.Contracts.Events;
using Platform.Rides.Application;
using Platform.Rides.Application.Access;
using Platform.Rides.Application.Areas;
using Platform.Rides.Domain.Areas;
using Platform.Rides.Infrastructure.Areas;
using Platform.Rides.Tests.Running;
using Platform.Settings;
using Platform.Testing;

namespace Platform.Rides.Tests.Areas;

public sealed class AreaTests(Containers containers)
{
    private const string Path = "/admin/ride-areas";
    private const string Bike = "Bike";
    private const string Car = "Car";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rides_are_off_until_the_team_switches_them_on()
    {
        await using var app = new RidesApp(containers);
        using var staff = SignInStaff(app);
        await SaveAsync(staff);
        (await LookAsync(app)).State.ShouldBe(DoorState.Off);
        await SwitchOnAsync(app);
        (await LookAsync(app)).State.ShouldBe(DoorState.Open);
    }

    [Fact]
    public async Task Without_a_valid_licence_nobody_rides()
    {
        await using var app = new RidesApp(containers) { NeedsLicence = true };
        using var staff = SignInStaff(app);
        await SaveAsync(staff);
        await SwitchOnAsync(app);
        (await LookAsync(app)).State.ShouldBe(DoorState.NoLicence);

        await LearnAsync(app, "food", isOpen: true, 5);
        (await LookAsync(app)).State.ShouldBe(DoorState.NoLicence);

        await LearnAsync(app, RideDoor.Service, isOpen: true, 1);
        (await LookAsync(app)).State.ShouldBe(DoorState.Open);

        app.Clock.Move(TimeSpan.FromDays(3));
        (await LookAsync(app)).State.ShouldBe(DoorState.NoLicence);

        await LearnAsync(app, RideDoor.Service, isOpen: true, 2);
        (await LookAsync(app)).State.ShouldBe(DoorState.Open);
        await LearnAsync(app, RideDoor.Service, isOpen: false, 3);
        (await LookAsync(app)).State.ShouldBe(DoorState.NoLicence);
    }

    [Theory]
    [InlineData(10, 10, DoorState.Open)]
    [InlineData(10.05, 10.1, DoorState.Open)]
    [InlineData(10.05, 10.100001, DoorState.NotHere)]
    [InlineData(-10.05, 10.05, DoorState.NotHere)]
    public async Task The_border_belongs_to_the_area(double latitude, double longitude, DoorState expected)
    {
        await using var app = await OpenAsync();
        using var staff = SignInStaff(app);
        await SaveAsync(staff);
        (await LookAsync(app, latitude, longitude)).State.ShouldBe(expected);
    }

    [Fact]
    public async Task The_smallest_area_with_the_vehicle_decides()
    {
        await using var app = await OpenAsync();
        using var staff = SignInStaff(app);
        await SaveAsync(staff, area => area with { Kinds = [Bike, Car] });
        var inner = await SaveAsync(staff, area => area with { Name = "Inner", Corners = Square(10.04, 0.02) });
        await staff.DoAsync<AreaForTeam>($"{Path}/pause", new PauseArea(inner.Id, "A march", null, 1, "Safety"));

        var bike = await LookAsync(app);
        (bike.State, bike.Note, bike.OpensAt).ShouldBe((DoorState.Paused, "A march", null));
        (await LookAsync(app, kind: Car)).State.ShouldBe(DoorState.Open);
        (await LookAsync(app, 10.01, 10.01)).State.ShouldBe(DoorState.Open);
        (await LookAsync(app, kind: "Cng")).State.ShouldBe(DoorState.NotHere);
    }

    [Fact]
    public async Task A_paused_area_opens_again_by_itself_or_by_hand()
    {
        await using var app = await OpenAsync();
        using var staff = SignInStaff(app);
        var area = await SaveAsync(staff);
        var until = app.Clock.GetUtcNow().AddHours(1);
        var paused = await staff.DoAsync<AreaForTeam>($"{Path}/pause", new PauseArea(area.Id, " Flood ", until, 1, "Rain"));

        (paused.Pause!.Note, paused.Version).ShouldBe(("Flood", 2));
        (await LookAsync(app)).OpensAt!.Value.ShouldBe(until, TimeSpan.FromSeconds(1));
        app.Clock.Move(TimeSpan.FromHours(2));
        (await LookAsync(app)).State.ShouldBe(DoorState.Open);

        await staff.DoAsync<AreaForTeam>($"{Path}/pause", new PauseArea(area.Id, "Flood", null, 2, "Rain"));
        (await LookAsync(app)).State.ShouldBe(DoorState.Paused);
        await staff.DoAsync<AreaForTeam>($"{Path}/reopen", new ReopenArea(area.Id, 3, "Dry again"));
        (await LookAsync(app)).State.ShouldBe(DoorState.Open);
    }

    [Fact]
    public async Task A_closed_area_says_when_it_opens_in_the_time_of_the_country()
    {
        await using var app = await OpenAsync();
        using var staff = SignInStaff(app);
        var zone = app.Services.GetRequiredService<LocalCalendar>().Zone;
        var opens = TimeZoneInfo.ConvertTime(app.Clock.GetUtcNow(), zone).AddHours(3);
        var from = new TimeOnly(opens.Hour, 0);
        await SaveAsync(staff, area => area with { Hours = [new OpeningHours(opens.DayOfWeek, from, from.AddHours(1))] });

        var here = await LookAsync(app);
        here.State.ShouldBe(DoorState.Closed);
        var expected = new DateTimeOffset(opens.Date.AddHours(opens.Hour), opens.Offset);
        here.OpensAt.ShouldBe(expected);
        app.Clock.Move(expected - app.Clock.GetUtcNow() + TimeSpan.FromMinutes(1));
        (await LookAsync(app)).State.ShouldBe(DoorState.Open);
    }

    [Fact]
    public async Task Every_kind_of_vehicle_has_its_words_and_its_seats()
    {
        await using var app = new RidesApp(containers);
        using var guest = app.CreateClient();
        var services = await guest.SeeAsync<IReadOnlyList<ServiceHere>>(At(10, 10));
        services.Select(service => service.Key).ShouldBe([Bike, "Cng", Car]);
        services.ShouldAllBe(service => service.Seats > 0 && service.Texts["en"].Name.Length > 0 && service.Texts["en"].Help.Length > 0);
        (await guest.TrySeeAsync(At(91, 10))).ShouldBe([RequestErrorCodes.OutOfRange]);
    }

    [Fact]
    public async Task Two_people_cannot_change_an_area_over_each_other()
    {
        await using var app = await OpenAsync();
        using var staff = SignInStaff(app);
        var area = await SaveAsync(staff);
        (await staff.TryAsync(Path, area)).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        var changed = await staff.DoAsync<AreaForTeam>(Path, area with { Name = " New name ", Kinds = [Car, Car], Version = 1 });
        (changed.Name, changed.Kinds.Count, changed.Version).ShouldBe(("New name", 1, 2));
        (await staff.TryAsync($"{Path}/pause", new PauseArea(area.Id, "Flood", null, 1, "Rain"))).ShouldBe([RequestErrorCodes.ChangedMeanwhile]);
        (await staff.TryAsync($"{Path}/reopen", new ReopenArea(Guid.NewGuid(), 1, "Dry"))).ShouldBe([AreaErrorCodes.Unknown]);
        (await staff.TryAsync($"{Path}/pause", new PauseArea(Guid.NewGuid(), "Flood", null, 1, "Rain"))).ShouldBe([AreaErrorCodes.Unknown]);
        var list = await staff.SeeAsync<AreasForTeam>(Path);
        list.Areas.ShouldHaveSingleItem().Name.ShouldBe("New name");
        list.Kinds.Count.ShouldBe(3);
    }

    [Fact]
    public async Task A_wrong_area_is_refused()
    {
        await using var app = new RidesApp(containers);
        using var staff = SignInStaff(app);
        var right = Create();
        await RefusedAsync(right with { Id = Guid.Empty }, RequestErrorCodes.Required);
        await RefusedAsync(right with { Name = " " }, RequestErrorCodes.Required);
        await RefusedAsync(right with { Name = new string('a', 101) }, RequestErrorCodes.TooLong);
        await RefusedAsync(right with { Corners = null }, RequestErrorCodes.Required);
        await RefusedAsync(right with { Corners = [new Place(1, 1), new Place(1, 1), new Place(2, 2)] }, RequestErrorCodes.Required);
        await RefusedAsync(right with { Corners = [new Place(1, 1), new Place(1, 2), new Place(91, 2)] }, RequestErrorCodes.OutOfRange);
        await RefusedAsync(right with { Corners = [.. Enumerable.Range(0, 501).Select(index => new Place(index / 100d, 1))] }, RequestErrorCodes.TooLong);
        await RefusedAsync(right with { Kinds = ["Rocket"] }, RequestErrorCodes.WrongFormat);
        await RefusedAsync(right with { Hours = [.. Enumerable.Repeat(new OpeningHours(DayOfWeek.Friday, default, default), 29)] }, RequestErrorCodes.TooLong);
        await RefusedAsync(right with { Hours = [new OpeningHours((DayOfWeek)9, default, default)] }, RequestErrorCodes.WrongFormat);
        await RefusedAsync(right with { Reason = null }, RequestErrorCodes.Required);
        var id = right.Id;
        (await staff.TryAsync($"{Path}/pause", new PauseArea(id, "", null, 1, "Rain"))).ShouldBe([RequestErrorCodes.Required]);
        (await staff.TryAsync($"{Path}/pause", new PauseArea(id, new string('a', 201), null, 1, "Rain"))).ShouldBe([RequestErrorCodes.TooLong]);
        (await staff.TryAsync($"{Path}/pause", new PauseArea(id, "Flood", app.Clock.GetUtcNow().AddMinutes(-1), 1, "Rain")))
            .ShouldBe([RequestErrorCodes.OutOfRange]);

        async Task RefusedAsync(SaveArea area, string code) => (await staff.TryAsync(Path, area)).ShouldBe([code]);
    }

    [Fact]
    public async Task Each_right_opens_only_its_own_part()
    {
        await using var app = new RidesApp(containers);
        using var customer = app.SignIn();
        using var viewer = app.SignIn(Permissions.ViewAreas);
        using var changer = app.SignIn(Permissions.ChangeAreas);
        (await customer.TrySeeAsync(Path)).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await customer.TryAsync(Path, Create())).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await viewer.TryAsync(Path, Create())).ShouldBe([RequestErrorCodes.NotAllowed]);
        var pause = new PauseArea(Guid.NewGuid(), "Flood", null, 1, "Rain");
        (await changer.TryAsync($"{Path}/pause", pause)).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await changer.TryAsync($"{Path}/reopen", new ReopenArea(pause.Id, 1, "Dry"))).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await viewer.TrySeeAsync(Path)).ShouldBeEmpty();
    }

    private static HttpClient SignInStaff(RidesApp app) =>
        app.SignIn(Permissions.ViewAreas, Permissions.ChangeAreas, Permissions.PauseAreas);

    private async Task<RidesApp> OpenAsync()
    {
        var app = new RidesApp(containers);
        await SwitchOnAsync(app);
        return app;
    }

    private static Task SwitchOnAsync(RidesApp app) => app.UseAsync(async services =>
    {
        await services.GetRequiredService<IKnownSettings>().KeepAsync(
            new SettingValueChanged("rides", RideSettings.AreOpen, "true", 2), Token);
        return true;
    });

    private static Task LearnAsync(RidesApp app, string service, bool isOpen, int version) => app.UseAsync(services =>
    {
        var today = DateOnly.FromDateTime(app.Clock.GetUtcNow().UtcDateTime).AddDays(1);
        return services.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async token =>
            {
                await ActivatorUtilities.CreateInstance<LicenceConsumer>(services)
                    .HandleAsync(new ServiceLicenceChanged(service, isOpen, today, version), token);
                return Result.Success(true);
            },
            false,
            Token);
    });

    private static async Task<SaveArea> SaveAsync(HttpClient staff, Func<SaveArea, SaveArea>? change = null)
    {
        var area = change?.Invoke(Create()) ?? Create();
        (await staff.DoAsync<AreaForTeam>(Path, area)).Version.ShouldBe(1);
        return area;
    }

    private static async Task<ServiceHere> LookAsync(
        RidesApp app, double latitude = 10.05, double longitude = 10.05, string kind = Bike)
    {
        using var guest = app.CreateClient();
        return (await guest.SeeAsync<IReadOnlyList<ServiceHere>>(At(latitude, longitude))).Single(service => service.Key == kind);
    }

    private static string At(double latitude, double longitude) =>
        FormattableString.Invariant($"/services?latitude={latitude}&longitude={longitude}");

    private static Place[] Square(double from, double size) =>
        [new(from, from), new(from, from + size), new(from + size, from + size), new(from + size, from)];

    private static SaveArea Create() => new()
    {
        Id = Guid.CreateVersion7(),
        Name = "Outer",
        Corners = Square(10, 0.1),
        Kinds = [Bike],
        Reason = "Start",
    };
}
