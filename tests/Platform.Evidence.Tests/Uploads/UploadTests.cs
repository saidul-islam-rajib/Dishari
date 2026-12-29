using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Tests.Running;
using Platform.Testing;

namespace Platform.Evidence.Tests.Uploads;

public sealed class UploadTests(Containers containers)
{
    private const int TwoParts = UploadPlan.SmallestPartBytes + 7;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_cut_upload_goes_on_and_ends_with_the_right_file()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        var file = new SampleFile(TwoParts, "video/mp4");
        var started = await (await file.StartAsync(phone)).ReadAsync<UploadView>();
        started.Parts.ShouldBe(2);
        started.Kept.ShouldBeEmpty();
        await (await file.SendPartAsync(phone, 2)).ReadAsync<PartKept>();

        using var opened = app.CreateClient();
        foreach (var header in phone.DefaultRequestHeaders)
        {
            opened.DefaultRequestHeaders.Add(header.Key, header.Value);
        }

        (await (await opened.GetAsync(file.Path, Token)).ReadAsync<UploadView>()).Kept.ShouldBe([2]);
        (await (await file.StartAsync(opened)).ReadAsync<UploadView>()).Kept.ShouldBe([2]);
        (await (await file.FinishAsync(opened)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.PartsMissing]);
        await (await file.SendPartAsync(opened, 1)).ReadAsync<PartKept>();
        await (await file.SendPartAsync(opened, 1)).ReadAsync<PartKept>();

        (await (await file.FinishAsync(opened)).ReadAsync<UploadView>()).State.ShouldBe(UploadState.Received);
        (await (await file.FinishAsync(opened)).ReadAsync<UploadView>()).State.ShouldBe(UploadState.Received);
        (await (await file.SendPartAsync(opened, 1)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.Closed]);
        (await ReadAsync(app, file)).ShouldBe(file.Content);
    }

    [Fact]
    public async Task Parts_sent_at_the_same_moment_are_all_kept()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        var file = new SampleFile((UploadPlan.SmallestPartBytes * 3) + 1);
        await file.StartAsync(phone);

        await Task.WhenAll(Enumerable.Range(1, 4).Select(async number =>
            await (await file.SendPartAsync(phone, number)).ReadAsync<PartKept>()));

        (await (await file.FinishAsync(phone)).ReadAsync<UploadView>()).Kept.ShouldBe([1, 2, 3, 4]);
        (await ReadAsync(app, file)).ShouldBe(file.Content);
    }

    [Fact]
    public async Task A_wrong_part_is_refused_and_the_right_one_still_fits()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        var file = new SampleFile();
        await file.StartAsync(phone);

        (await (await file.SendPartAsync(phone, 1, new byte[101])).ReadCodesAsync()).ShouldBe([UploadErrorCodes.WrongSize]);
        (await (await file.SendPartAsync(phone, 1, new byte[99])).ReadCodesAsync()).ShouldBe([UploadErrorCodes.WrongSize]);
        (await (await file.SendPartAsync(phone, 1, new byte[StartUploadValidator.LargestPartBytes + 1])).ReadCodesAsync())
            .ShouldBe([UploadErrorCodes.WrongSize]);
        (await (await file.SendPartAsync(phone, 1, file.Content, "other")).ReadCodesAsync())
            .ShouldBe([UploadErrorCodes.WrongFingerprint]);
        (await (await file.SendPartAsync(phone, 2, file.Content)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.UnknownPart]);
        (await (await file.SendPartAsync(phone, 0, file.Content)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.UnknownPart]);

        await (await file.SendPartAsync(phone, 1, new byte[100])).ReadAsync<PartKept>();
        (await (await file.FinishAsync(phone)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.WrongFingerprint]);
        await (await file.SendPartAsync(phone, 1)).ReadAsync<PartKept>();
        (await (await file.FinishAsync(phone)).ReadAsync<UploadView>()).State.ShouldBe(UploadState.Received);
    }

    [Fact]
    public async Task Another_person_can_not_see_fill_or_take_over_an_upload()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        using var other = await app.SignInAsync();
        using var guest = app.CreateClient();
        var file = new SampleFile();
        await file.StartAsync(phone);

        (await other.GetAsync(file.Path, Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await file.SendPartAsync(other, 1)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await file.FinishAsync(other)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await (await file.StartAsync(other)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.AlreadyThere]);
        (await (await file.StartAsync(phone, file.Start with { Bytes = 101 })).ReadCodesAsync())
            .ShouldBe([UploadErrorCodes.AlreadyThere]);

        (await file.StartAsync(guest)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await file.SendPartAsync(guest, 1)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task An_impossible_upload_does_not_start()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        var file = new SampleFile();
        (StartUpload Request, string Code)[] wrong =
        [
            (file.Start with { Id = Guid.Empty }, RequestErrorCodes.Required),
            (file.Start with { ContentType = null }, RequestErrorCodes.Required),
            (file.Start with { ContentType = "application/zip" }, UploadErrorCodes.UnknownKind),
            (file.Start with { Bytes = 0 }, RequestErrorCodes.OutOfRange),
            (file.Start with { Bytes = long.MaxValue }, RequestErrorCodes.OutOfRange),
            (file.Start with { PartBytes = UploadPlan.SmallestPartBytes - 1 }, RequestErrorCodes.OutOfRange),
            (file.Start with { PartBytes = StartUploadValidator.LargestPartBytes + 1 }, RequestErrorCodes.OutOfRange),
            (file.Start with { Fingerprint = "" }, RequestErrorCodes.Required),
            (file.Start with { Fingerprint = new string('G', Fingerprint.Length) }, RequestErrorCodes.WrongFormat),
        ];

        foreach (var (request, code) in wrong)
        {
            (await (await file.StartAsync(phone, request)).ReadCodesAsync()).ShouldBe([code]);
        }
    }

    [Fact]
    public async Task A_file_joined_just_before_the_service_stopped_is_finished_on_the_next_try()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        var file = new SampleFile();
        await file.StartAsync(phone);
        await file.SendPartAsync(phone, 1);
        await app.UseAsync(async services =>
        {
            var uploads = services.GetRequiredService<IUploadStore>();
            var upload = (await uploads.FindAsync(new UploadId(file.Id), Token))!;
            var part = (await uploads.FindPartAsync(upload.Id, 1, Token))!;
            await services.GetRequiredService<IFileStore>().FinishAsync(
                upload.FileKey, upload.StorageName, [new StoredPart(1, part.Mark)], Token);
            return true;
        });

        (await (await file.FinishAsync(phone)).ReadAsync<UploadView>()).State.ShouldBe(UploadState.Received);
        (await ReadAsync(app, file)).ShouldBe(file.Content);
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(10, 1, 10)]
    [InlineData(11, 2, 1)]
    [InlineData(20, 2, 10)]
    public void The_last_part_holds_the_rest(long bytes, int parts, int last)
    {
        var plan = new UploadPlan(FileKind.Picture, "image/jpeg", bytes, 10, string.Empty);
        plan.Parts.ShouldBe(parts);
        plan.BytesOf(parts).ShouldBe(last);
    }

    private static async Task<byte[]> ReadAsync(EvidenceApp app, SampleFile file)
    {
        await using var opened = await app.Services.GetRequiredService<IFileStore>()
            .OpenAsync(FilePlace.Incoming, file.Id.ToString(), null, Token);
        using var copy = new MemoryStream();
        await opened!.Content.CopyToAsync(copy, Token);
        return copy.ToArray();
    }
}
