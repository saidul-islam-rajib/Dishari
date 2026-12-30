using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Platform.Application;
using Platform.Identity.Application.Access;
using Platform.Identity.Application.Riders;
using Platform.Identity.Application.Rules;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Infrastructure.Persistence;
using Platform.Identity.Tests.Running;
using Platform.Testing;

namespace Platform.Identity.Tests.Riders;

public sealed class RiderTests(Containers containers)
{
    internal const string Path = "/rider";
    internal const string Vehicles = "/rider/vehicles";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_customer_opens_a_rider_account_and_adds_a_vehicle()
    {
        await using var app = new IdentityApp(containers);
        using var rider = SignIn(app);
        (await rider.SeeAsync<OwnRiderAnswer>(Path)).Rider.ShouldBeNull();

        var opened = await rider.DoAsync<OwnRider>(Path, new SaveRider("Dhaka", "  Jamal   Uddin ", " jamal10 "));
        (opened.Name, opened.InvitedBy, opened.State, opened.Vehicles.Count).ShouldBe(("Jamal Uddin", "JAMAL10", RiderState.Open, 0));
        var saved = await rider.DoAsync<OwnRider>(Vehicles, Bike());

        var shown = (await rider.SeeAsync<OwnRiderAnswer>(Path)).Rider.ShouldNotBeNull();
        shown.Vehicles.ShouldBe(saved.Vehicles);
        var vehicle = shown.Vehicles.ShouldHaveSingleItem();
        (vehicle.Plate, vehicle.IsInUse, vehicle.Kind).ShouldBe(("Dhaka Metro LA 21-4587", true, "Motorbike"));
    }

    [Fact]
    public async Task Starting_twice_keeps_one_account_with_the_newest_words()
    {
        await using var app = new IdentityApp(containers);
        using var rider = SignIn(app);
        await rider.DoAsync<OwnRider>(Path, new SaveRider("Dhaka", "Jamal", null));

        var changed = await rider.DoAsync<OwnRider>(Path, new SaveRider("Dhaka", "Jamal Uddin", " "));

        (changed.Name, changed.InvitedBy).ShouldBe(("Jamal Uddin", null));
        (await app.UseAsync(services => services.GetRequiredService<IdentityContext>().Set<RiderProfile>().CountAsync(Token))).ShouldBe(1);
    }

    [Fact]
    public async Task Names_and_plates_are_locked_in_the_database()
    {
        await using var app = new IdentityApp(containers);
        using var rider = SignIn(app);
        await rider.DoAsync<OwnRider>(Path, new SaveRider("Dhaka", "Jamal Uddin", null));
        await rider.DoAsync<OwnRider>(Vehicles, Bike());
        await using var connection = new NpgsqlConnection(app.Database);
        await connection.OpenAsync(Token);
        await using var command = new NpgsqlCommand(
            "select name_content, plate_content from rider_profiles, vehicles", connection);
        await using var row = await command.ExecuteReaderAsync(Token);
        await row.ReadAsync(Token);

        Encoding.UTF8.GetString(row.GetFieldValue<byte[]>(0)).ShouldNotContain("Jamal");
        Encoding.UTF8.GetString(row.GetFieldValue<byte[]>(1)).ShouldNotContain("4587");
    }

    [Fact]
    public async Task An_account_needs_a_confirmed_number_an_open_city_and_a_name()
    {
        await using var app = new IdentityApp(containers);
        using var rider = SignIn(app);
        using var unconfirmed = app.SignIn();
        using var guest = app.CreateClient();
        var good = new SaveRider("Dhaka", "Jamal", null);

        (await unconfirmed.TryAsync(Path, good)).ShouldBe([RiderErrorCodes.NumberNeeded]);
        (await guest.TryAsync(Path, good)).ShouldBe([RequestErrorCodes.SignInRequired]);
        (await rider.TryAsync(Path, good with { City = "London" })).ShouldBe([RiderErrorCodes.UnknownCity]);
        (await rider.TryAsync(Path, good with { City = null })).ShouldBe([RequestErrorCodes.Required]);
        (await rider.TryAsync(Path, good with { Name = " " })).ShouldBe([RequestErrorCodes.Required]);
        (await rider.TryAsync(Path, good with { Name = "12 34" })).ShouldBe([RequestErrorCodes.WrongFormat]);
        (await rider.TryAsync(Path, good with { Name = new string('a', 121) })).ShouldBe([RequestErrorCodes.TooLong]);
        (await rider.TryAsync(Path, good with { InvitedBy = "a b" })).ShouldBe([RequestErrorCodes.WrongFormat]);
        (await rider.TryAsync(Path, good with { InvitedBy = new string('a', 21) })).ShouldBe([RequestErrorCodes.TooLong]);
        (await rider.TryAsync(Vehicles, Bike())).ShouldBe([RiderErrorCodes.Unknown]);
    }

    [Fact]
    public async Task Wrong_vehicles_are_refused()
    {
        await using var app = new IdentityApp(containers);
        using var rider = await OpenAsync(app);

        (await rider.TryAsync(Vehicles, Bike() with { Kind = "Boat" })).ShouldBe([RiderErrorCodes.UnknownVehicle]);
        (await rider.TryAsync(Vehicles, Bike() with { Id = Guid.Empty })).ShouldBe([RequestErrorCodes.Required]);
        (await rider.TryAsync(Vehicles, Bike() with { Brand = "", Model = " ", Color = null }))
            .ShouldBe([RequestErrorCodes.Required, RequestErrorCodes.Required, RequestErrorCodes.Required]);
        (await rider.TryAsync(Vehicles, Bike() with { Year = 1949 })).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await rider.TryAsync(Vehicles, Bike() with { Year = app.Clock.GetUtcNow().Year + 2 })).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await rider.TryAsync(Vehicles, Bike() with { Plate = "Dhaka" })).ShouldBe([RequestErrorCodes.WrongFormat]);
        (await rider.TryAsync(Vehicles, Bike() with { Plate = "-1- ." })).ShouldBe([RequestErrorCodes.WrongFormat]);
        (await rider.TryAsync(Vehicles, Bike() with { Plate = new string('1', 41) })).ShouldBe([RequestErrorCodes.TooLong]);
    }

    [Fact]
    public async Task A_rider_changes_chooses_and_removes_vehicles()
    {
        await using var app = new IdentityApp(containers);
        using var rider = await OpenAsync(app);
        var first = Bike();
        var second = Bike() with { Kind = "Car", Plate = "ঢাকা মেট্রো-গ ১১-২২৩৩" };
        await rider.DoAsync<OwnRider>(Vehicles, first);
        app.Clock.Move(TimeSpan.FromMinutes(1));

        (await rider.DoAsync<OwnRider>(Vehicles, first with { Color = "Blue" })).Vehicles.ShouldHaveSingleItem().Color.ShouldBe("Blue");
        (await rider.DoAsync<OwnRider>(Vehicles, second)).Vehicles.Select(vehicle => vehicle.IsInUse).ShouldBe([true, false]);
        (await rider.TryAsync($"{Vehicles}/remove", new RemoveVehicle(first.Id))).ShouldBe([RiderErrorCodes.VehicleInUse]);
        (await rider.DoAsync<OwnRider>($"{Vehicles}/use", new UseVehicle(second.Id))).Vehicles.Select(vehicle => vehicle.IsInUse)
            .ShouldBe([false, true]);
        (await rider.DoAsync<OwnRider>($"{Vehicles}/remove", new RemoveVehicle(first.Id))).Vehicles.ShouldHaveSingleItem().Id.ShouldBe(second.Id);
        (await rider.TryAsync($"{Vehicles}/use", new UseVehicle(first.Id))).ShouldBe([RiderErrorCodes.UnknownVehicle]);
    }

    [Fact]
    public async Task Another_persons_vehicle_can_not_be_touched()
    {
        await using var app = new IdentityApp(containers);
        using var rider = await OpenAsync(app);
        using var other = await OpenAsync(app);
        var bike = Bike();
        await rider.DoAsync<OwnRider>(Vehicles, bike);

        (await other.TryAsync(Vehicles, bike)).ShouldBe([RiderErrorCodes.UnknownVehicle]);
        (await other.TryAsync($"{Vehicles}/use", new UseVehicle(bike.Id))).ShouldBe([RiderErrorCodes.UnknownVehicle]);
        (await other.TryAsync($"{Vehicles}/remove", new RemoveVehicle(bike.Id))).ShouldBe([RiderErrorCodes.UnknownVehicle]);
        (await other.SeeAsync<OwnRiderAnswer>(Path)).Rider!.Vehicles.ShouldBeEmpty();
    }

    [Fact]
    public async Task There_is_a_most_of_vehicles_also_when_they_come_at_once()
    {
        await using var app = new IdentityApp(containers);
        using var rider = await OpenAsync(app);

        var codes = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => rider.TryAsync(Vehicles, Bike())));

        codes.Count(code => code.Length == 0).ShouldBe(3);
        codes.Where(code => code.Length > 0).ShouldAllBe(code => code.Single() == RiderErrorCodes.TooManyVehicles);
        (await rider.SeeAsync<OwnRiderAnswer>(Path)).Rider!.Vehicles.Count(vehicle => vehicle.IsInUse).ShouldBe(1);
    }

    [Fact]
    public async Task A_vehicle_that_is_no_longer_offered_stays_with_its_rider()
    {
        await using var app = new IdentityApp(containers);
        using var rider = await OpenAsync(app);
        using var admin = app.SignIn(Permissions.ChangeRules);
        var bike = Bike();
        await rider.DoAsync<OwnRider>(Vehicles, bike);
        await admin.DoAsync<CurrentNeeds>(
            "/admin/paper-rules", new ChangePaperRule { Vehicle = "Motorbike", Seats = 1, Papers = [], Reason = "Test" });

        (await rider.DoAsync<OwnRider>(Vehicles, bike with { Color = "Red" })).Vehicles.ShouldHaveSingleItem().Color.ShouldBe("Red");
        (await rider.TryAsync(Vehicles, Bike())).ShouldBe([RiderErrorCodes.UnknownVehicle]);
    }

    [Theory]
    [InlineData("Dhaka Metro LA 21-4587", "dhaka metro la২১৪৫৮৭", true)]
    [InlineData("DHAKA METRO-LA 21.4587", "Dhaka Metro La 21/4587", true)]
    [InlineData("Dhaka Metro LA 21-4587", "Dhaka Metro LA 21-4588", false)]
    [InlineData(null, "", true)]
    public void Plates_are_compared_without_spaces_dashes_and_kinds_of_digits(string? one, string other, bool same) =>
        (PlainText.Compare(one) == PlainText.Compare(other)).ShouldBe(same);

    internal static HttpClient SignIn(IdentityApp app, params string[] permissions)
    {
        var client = app.SignIn(permissions);
        PretendSignIn.GiveNumber(client, "+8801711111111");
        return client;
    }

    internal static async Task<HttpClient> OpenAsync(IdentityApp app, string name = "Jamal Uddin")
    {
        var client = SignIn(app);
        await client.DoAsync<OwnRider>(Path, new SaveRider("Dhaka", name, null));
        return client;
    }

    internal static SaveVehicle Bike() => new()
    {
        Id = Guid.CreateVersion7(),
        Kind = "Motorbike",
        Brand = "Yamaha",
        Model = "FZS",
        Color = "Black",
        Year = 2022,
        Plate = "Dhaka Metro LA 21-4587",
        IsOwn = true,
    };
}
