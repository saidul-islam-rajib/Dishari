using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.Riders;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Domain.Rules;
using Platform.Identity.Infrastructure.Persistence;
using Platform.Identity.Tests.Riders;
using Platform.Identity.Tests.Running;
using Platform.Settings;
using Platform.Settings.Contracts.Events;
using Platform.Testing;

namespace Platform.Identity.Tests.Papers;

public sealed class PaperTests(Containers containers)
{
    internal const string Path = "/rider/papers";
    internal const string LicenceNumber = "DK0012345CL0001";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_given_paper_closes_its_step_and_its_picture_can_be_seen_again()
    {
        await using var app = new IdentityApp(containers);
        using var rider = await StartAsync(app);
        var before = (await rider.SeeAsync<OwnRiderAnswer>(RiderTests.Path)).Rider!;
        before.Steps.Select(step => step.Paper)
            .ShouldBe(["face", "national_id", "driving_licence", "registration", "tax_token", "ride_certificate"]);
        before.Steps.ShouldAllBe(step => step.State == StepState.Missing);
        var content = Picture("a face");
        var picture = await KeepAsync(rider, content);

        var after = await rider.DoAsync<OwnRider>(Path, Give("face", pictures: [new(PaperSide.Front, picture)]));

        after.Steps.Single(step => step.Paper == "face").State.ShouldBe(StepState.Given);
        after.Papers.ShouldHaveSingleItem().State.ShouldBe(PaperState.Given);
        using var seen = await rider.GetAsync($"/pictures/{picture}", Token);
        (await seen.Content.ReadAsByteArrayAsync(Token)).ShouldBe(content);
        seen.Content.Headers.ContentType!.MediaType.ShouldBe("image/jpeg");
        seen.Headers.CacheControl!.NoStore.ShouldBeTrue();
        seen.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
    }

    [Fact]
    public async Task Pictures_and_numbers_are_locked_in_the_database()
    {
        await using var app = new IdentityApp(containers);
        using var rider = await StartAsync(app);
        await rider.DoAsync<OwnRider>(Path, await LicenceAsync(rider));

        var (paper, picture) = await app.UseAsync(async services =>
        {
            var context = services.GetRequiredService<IdentityContext>();
            return (await context.Set<Paper>().SingleAsync(Token), await context.Set<PaperPicture>().FirstAsync(Token));
        });

        Encoding.UTF8.GetString(paper.NumberContent!).ShouldNotContain(LicenceNumber);
        Encoding.UTF8.GetString(paper.NumberIndex!).ShouldNotContain(LicenceNumber);
        Encoding.Latin1.GetString(picture.Content).ShouldNotContain("licence picture");
    }

    [Fact]
    public async Task Nobody_else_sees_or_uses_a_picture()
    {
        await using var app = new IdentityApp(containers);
        using var rider = await StartAsync(app);
        using var other = await StartAsync(app);
        using var guest = app.CreateClient();
        var picture = await KeepAsync(rider, Picture("a face"));

        (await other.TrySeeAsync($"/pictures/{picture}")).ShouldBe([PaperErrorCodes.UnknownPicture]);
        (await guest.TrySeeAsync($"/pictures/{picture}")).ShouldBe([RequestErrorCodes.SignInRequired]);
        (await other.TryAsync(Path, Give("face", pictures: [new(PaperSide.Front, picture)]))).ShouldBe([PaperErrorCodes.UnknownPicture]);
        (await TryKeepAsync(other, picture, Picture("mine"))).ShouldBe([PaperErrorCodes.UnknownPicture]);
        (await TryKeepAsync(guest, Guid.CreateVersion7(), Picture("mine"))).ShouldBe([RequestErrorCodes.SignInRequired]);
    }

    [Fact]
    public async Task Only_real_pictures_of_a_fair_size_are_kept()
    {
        await using var app = new IdentityApp(containers);
        using var rider = app.SignIn();

        (await TryKeepAsync(rider, Guid.CreateVersion7(), "%PDF-1.7"u8.ToArray())).ShouldBe([PaperErrorCodes.NotAPicture]);
        (await TryKeepAsync(rider, Guid.CreateVersion7(), [])).ShouldBe([PaperErrorCodes.NotAPicture]);
        (await TryKeepAsync(rider, Guid.CreateVersion7(), new byte[KeepPicture.LargestBytes + 1])).ShouldBe([PaperErrorCodes.TooLarge]);
        (await TryKeepAsync(rider, Guid.CreateVersion7(), new byte[KeepPicture.LargestBytes + 1], isCounted: false))
            .ShouldBe([PaperErrorCodes.TooLarge]);
        var largest = new byte[KeepPicture.LargestBytes];
        Picture("large").CopyTo(largest, 0);
        (await TryKeepAsync(rider, Guid.CreateVersion7(), largest)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, "image/jpeg")]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, "image/png")]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 1, 0, 0, 0, 0x57, 0x45, 0x42, 0x50 }, "image/webp")]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 1, 0, 0, 0, 0x57, 0x41, 0x56, 0x45 }, null)]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46 }, null)]
    [InlineData(new byte[] { 0xFF, 0xD8 }, null)]
    public void The_kind_of_a_picture_comes_from_its_content(byte[] content, string? expected) =>
        PictureFormats.Find(content).ShouldBe(expected);

    [Fact]
    public async Task A_person_can_not_fill_the_storage()
    {
        await using var app = new IdentityApp(containers);
        await SetAsync(app, Application.IdentitySettings.PicturesADay, "10");
        using var rider = app.SignIn();
        var first = await KeepAsync(rider, Picture("0"));
        for (var i = 1; i < 10; i++)
        {
            await KeepAsync(rider, Picture($"{i}"));
        }

        (await TryKeepAsync(rider, Guid.CreateVersion7(), Picture("one more"))).ShouldBe([PaperErrorCodes.TooManyPictures]);
        (await TryKeepAsync(rider, first, Picture("0"))).ShouldBeEmpty();
        app.Clock.Move(TimeSpan.FromDays(1.1));
        (await TryKeepAsync(rider, Guid.CreateVersion7(), Picture("one more"))).ShouldBeEmpty();
    }

    [Fact]
    public async Task Wrong_papers_are_refused_with_a_clear_reason()
    {
        await using var app = new IdentityApp(containers);
        using var rider = await StartAsync(app);
        var good = await LicenceAsync(rider);
        var today = DateOnly.FromDateTime(app.Clock.GetUtcNow().AddHours(6).DateTime);

        (await rider.TryAsync(Path, good with { Kind = "passport" })).ShouldBe([RuleErrorCodes.UnknownPaper]);
        (await rider.TryAsync(Path, good with { Pictures = [] })).ShouldBe([RequestErrorCodes.Required]);
        (await rider.TryAsync(Path, good with { Number = " " })).ShouldBe([PaperErrorCodes.NumberNeeded]);
        (await rider.TryAsync(Path, good with { Number = "?" })).ShouldBe([PaperErrorCodes.WrongNumber]);
        (await rider.TryAsync(Path, good with { LastDay = null })).ShouldBe([PaperErrorCodes.LastDayNeeded]);
        (await rider.TryAsync(Path, good with { LastDay = today.AddDays(-1) })).ShouldBe([PaperErrorCodes.Ended]);
        (await rider.TryAsync(Path, good with { LastDay = today.AddYears(51) })).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await rider.TryAsync(Path, good with { Pictures = [good.Pictures![0]] })).ShouldBe([PaperErrorCodes.WrongPictures]);
        (await rider.TryAsync(Path, good with { Pictures = [good.Pictures![0], good.Pictures[0]] })).ShouldBe([PaperErrorCodes.WrongPictures]);
        (await rider.TryAsync(Path, good with { Pictures = [good.Pictures![0], null] })).ShouldBe([PaperErrorCodes.WrongPictures]);
        (await rider.TryAsync(Path, good with { Kind = "tax_token" })).ShouldBe([RiderErrorCodes.UnknownVehicle]);
        (await rider.TryAsync(Path, good with { LastDay = today })).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_paper_sent_twice_is_kept_once_and_a_newer_one_takes_its_place()
    {
        await using var app = new IdentityApp(containers);
        using var rider = await StartAsync(app);
        using var other = await StartAsync(app);
        var first = await LicenceAsync(rider);
        await rider.DoAsync<OwnRider>(Path, first);
        (await rider.DoAsync<OwnRider>(Path, first)).Papers.Count.ShouldBe(1);
        (await other.TryAsync(Path, (await LicenceAsync(other)) with { Id = first.Id })).ShouldBe([PaperErrorCodes.Unknown]);
        (await rider.TryAsync(Path, first with { Id = Guid.CreateVersion7() })).ShouldBe([PaperErrorCodes.UnknownPicture]);
        app.Clock.Move(TimeSpan.FromMinutes(1));
        var second = await LicenceAsync(rider);

        (await rider.DoAsync<OwnRider>(Path, second)).Papers.ShouldHaveSingleItem().Id.ShouldBe(second.Id);
    }

    [Fact]
    public async Task Papers_of_a_vehicle_leave_with_it_and_a_borrowed_one_needs_a_letter()
    {
        await using var app = new IdentityApp(containers);
        using var rider = await StartAsync(app);
        app.Clock.Move(TimeSpan.FromMinutes(1));
        var borrowed = RiderTests.Bike() with { IsOwn = false, Plate = "Dhaka Metro HA 11-1111" };
        await rider.DoAsync<OwnRider>(RiderTests.Vehicles, borrowed);
        var picture = await KeepAsync(rider, Picture("letter"));
        await rider.DoAsync<OwnRider>(
            Path, Give("owner_letter", pictures: [new(PaperSide.Front, picture)]) with { VehicleId = borrowed.Id });
        (await rider.DoAsync<OwnRider>($"{RiderTests.Vehicles}/use", new UseVehicle(borrowed.Id))).Steps
            .Single(step => step.Paper == "owner_letter").State.ShouldBe(StepState.Given);
        var first = (await rider.SeeAsync<OwnRiderAnswer>(RiderTests.Path)).Rider!.Vehicles[0].Id;
        (await rider.DoAsync<OwnRider>($"{RiderTests.Vehicles}/use", new UseVehicle(first))).Steps
            .ShouldNotContain(step => step.Paper == "owner_letter");

        (await rider.DoAsync<OwnRider>($"{RiderTests.Vehicles}/remove", new RemoveVehicle(borrowed.Id))).Papers.ShouldBeEmpty();
        (await rider.TrySeeAsync($"/pictures/{picture}")).ShouldBe([PaperErrorCodes.UnknownPicture]);
    }

    internal static async Task<HttpClient> StartAsync(IdentityApp app, string plate = "Dhaka Metro LA 21-4587")
    {
        var rider = await RiderTests.OpenAsync(app);
        await rider.DoAsync<OwnRider>(RiderTests.Vehicles, RiderTests.Bike() with { Plate = plate });
        return rider;
    }

    internal static async Task<GivePaper> LicenceAsync(HttpClient rider, string number = LicenceNumber) =>
        Give(
            "driving_licence",
            number,
            new DateOnly(2030, 1, 1),
            [
                new(PaperSide.Front, await KeepAsync(rider, Picture("licence picture front"))),
                new(PaperSide.Back, await KeepAsync(rider, Picture("licence picture back"))),
            ]);

    internal static GivePaper Give(
        string kind, string? number = null, DateOnly? lastDay = null, IReadOnlyList<SidePicture?>? pictures = null) =>
        new() { Id = Guid.CreateVersion7(), Kind = kind, Number = number, LastDay = lastDay, Pictures = pictures };

    internal static byte[] Picture(string content) => [0xFF, 0xD8, 0xFF, 0xE0, .. Encoding.UTF8.GetBytes(content)];

    internal static async Task<Guid> KeepAsync(HttpClient client, byte[] content)
    {
        var id = Guid.CreateVersion7();
        (await TryKeepAsync(client, id, content)).ShouldBeEmpty();
        return id;
    }

    internal static Task<bool> SetAsync(IdentityApp app, string key, string value) => app.UseAsync(async services =>
    {
        await services.GetRequiredService<IKnownSettings>().KeepAsync(new SettingValueChanged("identity", key, value, 2), Token);
        return true;
    });

    private static async Task<string[]> TryKeepAsync(HttpClient client, Guid id, byte[] content, bool isCounted = true)
    {
        using var body = isCounted ? (HttpContent)new ByteArrayContent(content) : new StreamContent(new Uncounted(content));
        body.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        using var response = await client.PutAsync($"/pictures/{id}", body, Token);
        return response.StatusCode == HttpStatusCode.OK ? [] : await response.ReadCodesAsync();
    }

    private sealed class Uncounted(byte[] content) : MemoryStream(content)
    {
        public override bool CanSeek => false;
    }
}
