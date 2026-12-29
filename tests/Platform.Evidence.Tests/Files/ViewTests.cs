using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;
using Platform.Testing;

namespace Platform.Evidence.Tests.Files;

public sealed class ViewTests(Containers containers)
{
    private const int Megabyte = 1024 * 1024;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_owner_and_the_reviewers_see_a_checked_file_and_nobody_else_does()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        using var other = await app.SignInAsync();
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        using var guest = app.CreateClient();
        var file = new SampleFile();
        await file.SendAsync(phone);
        (await (await phone.GetAsync(Own(file), Token)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.NotChecked]);
        await CheckAsync(app, file, [1, 2, 3]);

        foreach (var (client, path) in new[] { (phone, Own(file)), (staff, Shared(file)) })
        {
            using var answer = await client.GetAsync(path, Token);
            answer.StatusCode.ShouldBe(HttpStatusCode.OK);
            answer.Headers.CacheControl!.NoStore.ShouldBeTrue();
            answer.Content.Headers.ContentType!.MediaType.ShouldBe("image/jpeg");
            (await answer.Content.ReadAsByteArrayAsync(Token)).ShouldBe([1, 2, 3]);
        }

        (await (await other.GetAsync(Own(file), Token)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.Unknown]);
        (await other.GetAsync(Shared(file), Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await guest.GetAsync(Own(file), Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await staff.GetAsync(Shared(new SampleFile()), Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData(0L, null, 0, Megabyte - 1)]
    [InlineData(0L, 9L, 0, 9)]
    [InlineData((long)Megabyte, null, Megabyte, (2 * Megabyte) - 1)]
    [InlineData((2L * Megabyte) + 5, 99_999_999L, (2 * Megabyte) + 5, (2 * Megabyte) + 9)]
    [InlineData(null, 4L, (2 * Megabyte) + 6, (2 * Megabyte) + 9)]
    [InlineData(null, 99_999_999L, 0, Megabyte - 1)]
    public async Task A_video_is_sent_in_pieces(long? from, long? to, int first, int last)
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        await app.SetAsync(EvidenceSettings.PieceMegabytes, "1");
        var content = new byte[(2 * Megabyte) + 10];
        new Random(1).NextBytes(content);
        var file = await SendAsync(app, phone, content);

        using var answer = await GetPieceAsync(phone, Own(file), from, to);

        answer.StatusCode.ShouldBe(HttpStatusCode.PartialContent);
        answer.Content.Headers.ContentRange.ShouldBe(new ContentRangeHeaderValue(first, last, content.Length));
        (await answer.Content.ReadAsByteArrayAsync(Token)).ShouldBe(content[first..(last + 1)]);
    }

    [Theory]
    [InlineData(3L, null)]
    [InlineData(null, 0L)]
    public async Task A_piece_that_is_not_there_is_refused(long? from, long? to)
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        var file = await SendAsync(app, phone, [1, 2, 3]);

        using var answer = await GetPieceAsync(phone, Own(file), from, to);

        (await answer.ReadCodesAsync()).ShouldBe([UploadErrorCodes.WrongRange]);
    }

    [Fact]
    public async Task A_hidden_video_stops_for_everyone_while_it_is_open_and_can_come_back()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        await app.SetAsync(EvidenceSettings.PieceMegabytes, "1");
        var file = await SendAsync(app, phone, new byte[2 * Megabyte]);
        using var first = await GetPieceAsync(staff, Shared(file), 0, null);
        first.StatusCode.ShouldBe(HttpStatusCode.PartialContent);

        for (var times = 0; times < 2; times++)
        {
            (await HideAsync(staff, file.Id, hidden: true)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        using var second = await GetPieceAsync(staff, Shared(file), Megabyte, null);
        (await second.ReadCodesAsync()).ShouldBe([UploadErrorCodes.Hidden]);
        (await (await phone.GetAsync(Own(file), Token)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.Hidden]);
        var own = (await (await phone.GetAsync("/uploads", Token)).ReadAsync<Page<OwnUpload>>()).Items.ShouldHaveSingleItem();
        (own.State, own.Hidden).ShouldBe((UploadState.Checked, true));

        (await HideAsync(staff, file.Id, hidden: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await phone.GetAsync(Own(file), Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_file_hidden_before_its_check_stays_hidden_after_it()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        var file = new SampleFile();
        await file.SendAsync(phone);
        await HideAsync(staff, file.Id, hidden: true);
        await CheckAsync(app, file, [1]);

        (await (await staff.GetAsync(Shared(file), Token)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.Hidden]);
    }

    [Fact]
    public async Task Hiding_needs_the_right_a_reason_and_a_file()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        var file = await SendAsync(app, phone, [1]);

        (await HideAsync(phone, file.Id, hidden: true)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await (await HideAsync(staff, file.Id, hidden: true, " ")).ReadCodesAsync()).ShouldBe([RequestErrorCodes.Required]);
        (await (await HideAsync(staff, Guid.NewGuid(), hidden: true)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.Unknown]);
        (await staff.GetAsync(Shared(file), Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_deleted_and_a_lost_file_are_unknown()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        var lost = await SendAsync(app, phone, [1]);
        await app.Services.GetRequiredService<IFileStore>().DeleteAsync(FilePlace.Checked, lost.Id.ToString(), Token);
        var leaving = await SendAsync(app, phone, [1]);
        await phone.PostAsJsonAsync("/uploads/delete", new DeleteUpload(leaving.Id), Token);

        foreach (var file in new[] { lost, leaving })
        {
            (await (await phone.GetAsync(Own(file), Token)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.Unknown]);
        }
    }

    private static string Own(SampleFile file) => $"{file.Path}/file";

    private static string Shared(SampleFile file) => $"/admin{file.Path}/file";

    private static Task<HttpResponseMessage> HideAsync(HttpClient client, Guid id, bool hidden, string reason = "A face is visible") =>
        client.PostAsJsonAsync("/admin/uploads/hide", new HideFile(id, hidden, reason), Token);

    private static async Task<HttpResponseMessage> GetPieceAsync(HttpClient client, string path, long? from, long? to)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Range = new RangeHeaderValue(from, to);
        return await client.SendAsync(request, Token);
    }

    private static async Task<SampleFile> SendAsync(EvidenceApp app, HttpClient phone, byte[] copy)
    {
        var file = new SampleFile(contentType: "video/mp4");
        await file.SendAsync(phone);
        await CheckAsync(app, file, copy);
        return file;
    }

    private static async Task CheckAsync(EvidenceApp app, SampleFile file, byte[] copy)
    {
        using var content = new MemoryStream(copy);
        await app.Services.GetRequiredService<IAmazonS3>().PutObjectAsync(
            new PutObjectRequest { BucketName = "checked", Key = file.Id.ToString(), InputStream = content, ContentType = "image/jpeg" }, Token);
        await app.UseAsync(async services =>
        {
            var context = services.GetRequiredService<EvidenceContext>();
            var upload = await services.GetRequiredService<IUploadStore>().FindAsync(new UploadId(file.Id), Token);
            upload!.Accept(new CheckedCopy("image/jpeg", copy.Length, "test"));
            return await context.SaveChangesAsync(Token);
        });
    }
}
