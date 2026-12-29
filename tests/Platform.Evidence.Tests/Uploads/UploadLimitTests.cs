using Platform.Application;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Tests.Running;
using Platform.Testing;

namespace Platform.Evidence.Tests.Uploads;

public sealed class UploadLimitTests(Containers containers)
{
    private const int Megabyte = 1024 * 1024;

    [Theory]
    [InlineData("image/jpeg", EvidenceSettings.PictureMegabytes)]
    [InlineData("video/mp4", EvidenceSettings.VideoMegabytes)]
    public async Task A_file_of_exactly_the_limit_fits_and_one_byte_more_does_not(string kind, string setting)
    {
        await using var app = new EvidenceApp(containers);
        await app.SetAsync(setting, "1");
        using var phone = await app.SignInAsync();

        await (await new SampleFile(Megabyte, kind).StartAsync(phone)).ReadAsync<UploadView>();
        (await (await new SampleFile(Megabyte + 1, kind).StartAsync(phone)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.TooLarge]);
    }

    [Fact]
    public async Task The_next_file_waits_until_a_day_after_the_first()
    {
        await using var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.PicturesADay, "2");
        using var phone = await app.SignInAsync();
        using var other = await app.SignInAsync();
        await StartAsync(phone);
        app.Clock.Move(TimeSpan.FromHours(5));
        await StartAsync(phone);

        var refused = await new SampleFile().StartAsync(phone);
        (await refused.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("\"hours\":19");
        (await refused.ReadCodesAsync()).ShouldBe([UploadErrorCodes.TooMany]);
        await StartAsync(phone, "video/mp4");
        await StartAsync(other);

        app.Clock.Move(TimeSpan.FromHours(19));
        await StartAsync(phone);
        (await (await new SampleFile().StartAsync(phone)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.TooMany]);

        await app.SetAsync(EvidenceSettings.PicturesADay, "3");
        await StartAsync(phone);
        await app.SetAsync(EvidenceSettings.PicturesADay, "1");
        (await (await new SampleFile().StartAsync(phone)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.TooMany]);
    }

    [Fact]
    public async Task Files_started_at_the_same_moment_do_not_pass_the_limit()
    {
        await using var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.PicturesADay, "3");
        using var phone = await app.SignInAsync();

        var answers = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => new SampleFile().StartAsync(phone)));

        answers.Count(answer => answer.IsSuccessStatusCode).ShouldBe(3);
    }

    [Fact]
    public async Task Staff_who_record_rides_have_limits_of_their_own()
    {
        await using var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.PictureMegabytes, "1");
        await app.SetAsync(EvidenceSettings.StaffMegabytes, "2");
        await app.SetAsync(EvidenceSettings.StaffADay, "2");
        using var staff = await app.SignInAsync(Permissions.RecordRides);

        await (await new SampleFile(2 * Megabyte).StartAsync(staff)).ReadAsync<UploadView>();
        (await (await new SampleFile((2 * Megabyte) + 1).StartAsync(staff)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.TooLarge]);
        await StartAsync(staff, "video/mp4");
        (await (await new SampleFile().StartAsync(staff)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.TooMany]);
    }

    [Fact]
    public async Task A_script_that_sends_one_file_many_times_is_refused_after_the_first()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        using var other = await app.SignInAsync();
        var file = new SampleFile();
        await file.SendAsync(phone);

        foreach (var person in new[] { phone, phone, other })
        {
            (await (await file.Copy().StartAsync(person)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.SentBefore]);
        }
    }

    [Fact]
    public async Task Copies_started_before_one_was_finished_end_as_one_file()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        using var other = await app.SignInAsync();
        var file = new SampleFile();
        (SampleFile File, HttpClient Person)[] copies = [(file, phone), (file.Copy(), phone), (file.Copy(), other)];

        foreach (var (copy, person) in copies)
        {
            await (await copy.StartAsync(person)).ReadAsync<UploadView>();
            await (await copy.SendPartAsync(person, 1)).ReadAsync<PartKept>();
        }

        var answers = await Task.WhenAll(copies.Select(copy => copy.File.FinishAsync(copy.Person)));

        answers.Count(answer => answer.IsSuccessStatusCode).ShouldBe(1);
        foreach (var answer in answers.Where(answer => !answer.IsSuccessStatusCode))
        {
            (await answer.ReadCodesAsync()).ShouldBe([UploadErrorCodes.SentBefore]);
        }
    }

    private static async Task StartAsync(HttpClient person, string kind = "image/jpeg") =>
        await (await new SampleFile(contentType: kind).StartAsync(person)).ReadAsync<UploadView>();
}
