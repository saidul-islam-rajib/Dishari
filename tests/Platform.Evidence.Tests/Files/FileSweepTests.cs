using System.Net;
using System.Net.Http.Json;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Senders;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Files;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Evidence.Infrastructure.Senders;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;
using Platform.Testing;

namespace Platform.Evidence.Tests.Files;

public sealed class FileSweepTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("image/jpeg", EvidenceSettings.PictureDays)]
    [InlineData("video/mp4", EvidenceSettings.VideoDays)]
    public async Task A_file_goes_exactly_after_its_time(string kind, string setting)
    {
        await using var app = new EvidenceApp(containers);
        await app.SetAsync(setting, "3");
        using var phone = await app.SignInAsync();
        var file = await SendAsync(app, phone, kind);

        app.Clock.Move(TimeSpan.FromDays(3) - TimeSpan.FromMinutes(5));
        await SweepAsync(app);
        (await ExistsAsync(app, FilePlace.Incoming, file)).ShouldBeTrue();
        (await ExistsAsync(app, FilePlace.Checked, file)).ShouldBeTrue();

        app.Clock.Move(TimeSpan.FromMinutes(5));
        await SweepAsync(app);
        await ShouldBeGoneAsync(app, phone, file);
        (await app.UseAsync(services => services.GetRequiredService<IStorageLedger>().SumBytesAsync(Token))).ShouldBe(0);
        (await (await file.Copy().StartAsync(phone)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.SentBefore]);
    }

    [Fact]
    public async Task A_shorter_time_also_counts_for_files_that_are_there()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        var file = await SendAsync(app, phone);
        app.Clock.Move(TimeSpan.FromDays(2));
        await SweepAsync(app);
        (await ReadAsync(phone, file)).State.ShouldBe(UploadState.Checked);

        await app.SetAsync(EvidenceSettings.PictureDays, "1");
        await SweepAsync(app);

        await ShouldBeGoneAsync(app, phone, file);
    }

    [Fact]
    public async Task Only_the_first_copy_goes_when_the_blurred_one_stays_longer()
    {
        await using var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.FirstCopyDays, "2");
        using var phone = await app.SignInAsync();
        var file = await SendAsync(app, phone);

        app.Clock.Move(TimeSpan.FromDays(2));
        await SweepAsync(app);
        await SweepAsync(app);

        (await ExistsAsync(app, FilePlace.Incoming, file)).ShouldBeFalse();
        (await ExistsAsync(app, FilePlace.Checked, file)).ShouldBeTrue();
        (await ReadAsync(phone, file)).State.ShouldBe(UploadState.Checked);
    }

    [Fact]
    public async Task A_picture_that_proves_a_hole_stays_as_long_as_the_hole()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        var file = await SendAsync(app, phone);
        await ChangeAsync(app, file, upload => upload.Prove(Guid.CreateVersion7()));

        app.Clock.Move(TimeSpan.FromDays(400));
        await SweepAsync(app);
        (await ExistsAsync(app, FilePlace.Checked, file)).ShouldBeTrue();
        (await ExistsAsync(app, FilePlace.Incoming, file)).ShouldBeFalse();

        await ChangeAsync(app, file, upload => upload.LetGo(app.Clock.GetUtcNow()));
        await SweepAsync(app);
        (await ExistsAsync(app, FilePlace.Checked, file)).ShouldBeTrue();

        app.Clock.Move(TimeSpan.FromDays(30));
        await SweepAsync(app);
        await ShouldBeGoneAsync(app, phone, file);
    }

    [Fact]
    public async Task An_unfinished_upload_goes_and_can_be_started_again()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        var file = new SampleFile();
        await (await file.StartAsync(phone)).ReadAsync<UploadView>();
        await (await file.SendPartAsync(phone, 1)).ReadAsync<PartKept>();

        app.Clock.Move(TimeSpan.FromHours(72));
        await SweepAsync(app);

        (await ReadAsync(phone, file)).State.ShouldBe(UploadState.Deleted);
        (await (await file.SendPartAsync(phone, 1)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.Closed]);
        (await (await file.FinishAsync(phone)).ReadAsync<UploadView>()).State.ShouldBe(UploadState.Deleted);
        (await file.Copy().SendAsync(phone)).State.ShouldBe(UploadState.Received);
    }

    [Fact]
    public async Task People_see_and_delete_only_their_own_files()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        using var other = await app.SignInAsync();
        var first = await SendAsync(app, phone);
        var second = await SendAsync(app, phone, "video/mp4");
        await SendAsync(app, other);

        var page = await ListAsync(phone, "?size=1");
        page.Items.ShouldHaveSingleItem().Id.ShouldBe(first.Id);
        var next = (await ListAsync(phone, $"?size=1&after={first.Id}")).Items.ShouldHaveSingleItem();
        (next.Id, next.Kind, next.Bytes).ShouldBe((second.Id, FileKind.Video, second.Content.Length));
        (await phone.GetAsync("/uploads?size=0", Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await (await DeleteAsync(other, first)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.Unknown]);
        (await DeleteAsync(phone, first)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ReadAsync(phone, first)).State.ShouldBe(UploadState.Leaving);
        await SweepAsync(app);
        await ShouldBeGoneAsync(app, phone, first);
        (await DeleteAsync(phone, first)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ReadAsync(phone, first)).State.ShouldBe(UploadState.Deleted);
        (await ExistsAsync(app, FilePlace.Checked, second)).ShouldBeTrue();
    }

    [Fact]
    public async Task Every_file_of_a_deleted_account_goes_and_nothing_names_the_person()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out var account);
        await app.LearnAsync(new AgeChanged(account, null, HasGuardian: false, 1));
        var proof = await SendAsync(app, phone);
        await ChangeAsync(app, proof, upload => upload.Prove(Guid.CreateVersion7()));
        var open = new SampleFile();
        await (await open.StartAsync(phone)).ReadAsync<UploadView>();

        for (var times = 0; times < 2; times++)
        {
            await app.UseAsync(async services =>
            {
                await new LeavingConsumer(services.GetRequiredService<ISenderStore>(), services.GetRequiredService<IUploadStore>())
                    .HandleAsync(new AccountDeleted(account, app.Clock.GetUtcNow()), Token);
                return true;
            });
            await SweepAsync(app);
        }

        (await ListAsync(phone)).Items.ShouldBeEmpty();

        foreach (var file in new[] { proof, open })
        {
            (await ExistsAsync(app, FilePlace.Checked, file)).ShouldBeFalse();
            (await ExistsAsync(app, FilePlace.Incoming, file)).ShouldBeFalse();
            var upload = await FindAsync(app, file);
            (upload.OwnerId, upload.State).ShouldBe((null, UploadState.Deleted));
        }
    }

    [Fact]
    public async Task Files_wait_while_the_storage_is_off_and_go_later()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        var files = new List<SampleFile>();

        for (var count = 0; count < 4; count++)
        {
            files.Add(await SendAsync(app, phone));
        }

        app.Clock.Move(TimeSpan.FromDays(30));
        await using (var off = new EvidenceApp(containers) { Database = app.Database, StorageAddress = "http://127.0.0.1:1" })
        {
            off.Clock.Move(TimeSpan.FromDays(30));
            await SweepAsync(off);
            (await off.UseAsync(services => services.GetRequiredService<FileRemover>().CountWaitingAsync(TimeSpan.Zero, Token))).Late.ShouldBe(4);
        }

        (await ReadAsync(phone, files[0])).State.ShouldBe(UploadState.Leaving);
        await SweepAsync(app);

        foreach (var file in files)
        {
            await ShouldBeGoneAsync(app, phone, file);
        }

        (await app.UseAsync(services => services.GetRequiredService<FileRemover>().RemoveAsync(new UploadId(Guid.NewGuid()), Token)))
            .Succeeded.ShouldBeFalse();
    }

    [Fact]
    public async Task The_sweep_runs_by_itself()
    {
        await using var app = new EvidenceApp(containers) { DeleteEvery = TimeSpan.FromMilliseconds(200) };
        using var phone = await app.SignInAsync();
        var file = await SendAsync(app, phone);
        await DeleteAsync(phone, file);

        (await Eventually.IsTrueAsync(async () => (await ReadAsync(phone, file)).State == UploadState.Deleted, Token)).ShouldBeTrue();
    }

    private static async Task<SampleFile> SendAsync(EvidenceApp app, HttpClient phone, string kind = "image/jpeg")
    {
        var file = new SampleFile(contentType: kind);
        (await file.SendAsync(phone)).State.ShouldBe(UploadState.Received);
        await app.Services.GetRequiredService<IAmazonS3>().PutObjectAsync(
            new PutObjectRequest { BucketName = "checked", Key = file.Id.ToString(), ContentBody = "blurred" }, Token);
        await ChangeAsync(app, file, upload => upload.Accept(new CheckedCopy("image/jpeg", 7, "test")));
        return file;
    }

    private static Task SweepAsync(EvidenceApp app) => app.Services.GetRequiredService<FileSweep>().SweepAsync(Token);

    private static Task<HttpResponseMessage> DeleteAsync(HttpClient phone, SampleFile file) =>
        phone.PostAsJsonAsync("/uploads/delete", new DeleteUpload(file.Id), Token);

    private static async Task<Page<OwnUpload>> ListAsync(HttpClient phone, string query = "") =>
        await (await phone.GetAsync($"/uploads{query}", Token)).ReadAsync<Page<OwnUpload>>();

    private static async Task<UploadView> ReadAsync(HttpClient phone, SampleFile file) =>
        await (await phone.GetAsync(file.Path, Token)).ReadAsync<UploadView>();

    private static async Task ShouldBeGoneAsync(EvidenceApp app, HttpClient phone, SampleFile file)
    {
        (await ExistsAsync(app, FilePlace.Incoming, file)).ShouldBeFalse();
        (await ExistsAsync(app, FilePlace.Checked, file)).ShouldBeFalse();
        (await ReadAsync(phone, file)).State.ShouldBe(UploadState.Deleted);
    }

    private static async Task<bool> ExistsAsync(EvidenceApp app, FilePlace place, SampleFile file)
    {
        await using var opened = await app.Services.GetRequiredService<IFileStore>().OpenAsync(place, file.Id.ToString(), null, Token);
        return opened is not null;
    }

    private static Task<Upload> FindAsync(EvidenceApp app, SampleFile file) => app.UseAsync(async services =>
        (await services.GetRequiredService<IUploadStore>().FindAsync(new UploadId(file.Id), Token))!);

    private static Task<int> ChangeAsync(EvidenceApp app, SampleFile file, Action<Upload> change) => app.UseAsync(async services =>
    {
        change((await services.GetRequiredService<IUploadStore>().FindAsync(new UploadId(file.Id), Token))!);
        return await services.GetRequiredService<EvidenceContext>().SaveChangesAsync(Token);
    });
}
