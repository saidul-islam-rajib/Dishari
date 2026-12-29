using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Checks;
using Platform.Evidence.Infrastructure.Files;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;
using Platform.Testing;
using Platform.Vision.Contracts.Events;

namespace Platform.Evidence.Tests.Checks;

public sealed class CheckTests(Containers containers)
{
    private const string CheckedBy = "vision 1";

    private static readonly TimeSpan _arrives = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan _quiet = TimeSpan.FromSeconds(3);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_received_file_is_announced_once_in_the_form_that_vision_reads()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        var file = new SampleFile();
        await file.SendAsync(phone);
        await file.FinishAsync(phone);

        ReadAbout(app, file.Id.ToString()).ShouldBe([("Platform.Evidence.Contracts.Events.FileReceived",
                $$"""{"uploadId":"{{file.Id}}","kind":"Picture","contentType":"image/jpeg"}""")]);
    }

    [Fact]
    public async Task The_answer_of_vision_reaches_the_upload()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        var good = await new SampleFile().SendAsync(phone);
        var broken = await new SampleFile().SendAsync(phone);
        var goodBody = JsonSerializer.Serialize(
            new { uploadId = good.Id, checkedBy = CheckedBy, contentType = "image/jpeg", bytes = 40 });
        var brokenBody = JsonSerializer.Serialize(
            new { uploadId = broken.Id, checkedBy = CheckedBy, reason = UploadErrorCodes.Unreadable });

        var bad = await new SampleFile().SendAsync(phone);
        var badBody = JsonSerializer.Serialize(new { uploadId = bad.Id, checkedBy = CheckedBy, score = 0.93 });

        await AnswerAsync(app, "FileChecked", good.Id, goodBody);
        await AnswerAsync(app, "FileChecked", good.Id, goodBody);
        await AnswerAsync(app, "FileRefused", broken.Id, brokenBody);
        await AnswerAsync(app, "FileLocked", bad.Id, badBody);

        (await Eventually.IsTrueAsync(
            async () => (await FindAsync(app, broken.Id)).State == UploadState.Leaving, Token)).ShouldBeTrue();
        (await Eventually.IsTrueAsync(
            async () => (await FindAsync(app, bad.Id)).LockScore == 0.93, Token)).ShouldBeTrue();
        var checkedUpload = await FindAsync(app, good.Id);
        (checkedUpload.State, checkedUpload.CheckedType, checkedUpload.CheckedBytes, checkedUpload.KeptBytes, checkedUpload.CheckedBy)
            .ShouldBe((UploadState.Checked, "image/jpeg", 40, 140, CheckedBy));
        var shown = await (await phone.GetAsync($"/uploads/{broken.Id}", Token)).ReadAsync<UploadView>();
        shown.Refusal.ShouldBe(UploadErrorCodes.Unreadable);
        (await (await phone.GetAsync("/uploads", Token)).ReadAsync<Page<OwnUpload>>())
            .Items.Select(upload => upload.Refusal).ShouldBe([null, UploadErrorCodes.Unreadable, UploadErrorCodes.Locked]);
    }

    [Fact]
    public async Task An_answer_that_comes_after_the_deletion_brings_nothing_back()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        var file = new SampleFile();
        await file.SendAsync(phone);
        await ChangeAsync(app, file.Id, upload => upload.AskToDelete());
        await SweepAsync(app);

        await AcceptAsync(app, file.Id);
        (await FindAsync(app, file.Id)).State.ShouldBe(UploadState.Leaving);
        await SweepAsync(app);
        var gone = await FindAsync(app, file.Id);
        (gone.State, gone.KeptBytes).ShouldBe((UploadState.Deleted, 0));

        await RefuseAsync(app, file.Id);
        (await FindAsync(app, file.Id)).Refusal.ShouldBeNull();
        await AcceptAsync(app, Guid.NewGuid());
    }

    [Fact]
    public async Task Files_that_nobody_checks_are_counted_and_leave_with_the_first_copies()
    {
        await using var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.FirstCopyDays, "2");
        using var phone = await app.SignInAsync();
        var waiting = await new SampleFile().SendAsync(phone);
        var done = await new SampleFile().SendAsync(phone);
        await AcceptAsync(app, done.Id);

        app.Clock.Move(TimeSpan.FromMinutes(30));
        (await CountAsync(app)).ShouldBe(new WaitingFiles(0, 1, 0));
        app.Clock.Move(TimeSpan.FromDays(2));
        await SweepAsync(app);

        (await FindAsync(app, waiting.Id)).State.ShouldBe(UploadState.Deleted);
        (await FindAsync(app, done.Id)).State.ShouldBe(UploadState.Checked);
        (await CountAsync(app)).ShouldBe(new WaitingFiles(0, 0, 0));
    }

    private static Task<WaitingFiles> CountAsync(EvidenceApp app) => app.UseAsync(services =>
        services.GetRequiredService<FileRemover>().CountWaitingAsync(TimeSpan.FromMinutes(30), Token));

    private static Task SweepAsync(EvidenceApp app) => app.Services.GetRequiredService<FileSweep>().SweepAsync(Token);

    private static Task<bool> AcceptAsync(EvidenceApp app, Guid upload) => app.UseAsync(async services =>
    {
        await new CheckedFileConsumer(services.GetRequiredService<ICheckResults>())
            .HandleAsync(new FileChecked(upload, "image/jpeg", 7, CheckedBy), Token);
        return true;
    });

    private static Task<bool> RefuseAsync(EvidenceApp app, Guid upload) => app.UseAsync(async services =>
    {
        await new RefusedFileConsumer(services.GetRequiredService<ICheckResults>())
            .HandleAsync(new FileRefused(upload, UploadErrorCodes.Unreadable, CheckedBy), Token);
        return true;
    });

    private static Task<bool> ChangeAsync(EvidenceApp app, Guid id, Action<Upload> change) => app.UseAsync(async services =>
    {
        await services.GetRequiredService<ICheckResults>().KeepAsync(id, change, Token);
        return true;
    });

    private static Task<Upload> FindAsync(EvidenceApp app, Guid id) => app.UseAsync(async services =>
        (await services.GetRequiredService<IUploadStore>().FindAsync(new UploadId(id), Token))!);

    private static async Task AnswerAsync(EvidenceApp app, string name, Guid upload, string body)
    {
        using var producer = new ProducerBuilder<string, string>(new ProducerConfig { BootstrapServers = app.Kafka }).Build();
        var headers = new Headers
        {
            { "id", Encoding.UTF8.GetBytes(Guid.NewGuid().ToString()) },
            { "message-type", Encoding.UTF8.GetBytes($"Platform.Vision.Contracts.Events.{name}") },
            { "content-type", "application/json"u8.ToArray() },
            { "source", "vision"u8.ToArray() },
            { "sent-at", "2026-12-29 05:18:12:020806 Z"u8.ToArray() },
        };
        await producer.ProduceAsync(
            "vision.events", new Message<string, string> { Key = upload.ToString(), Value = body, Headers = headers }, Token);
    }

    private static List<(string Name, string Body)> ReadAbout(EvidenceApp app, string text)
    {
        using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = app.Kafka,
            GroupId = Guid.NewGuid().ToString(),
            AutoOffsetReset = AutoOffsetReset.Earliest,
        }).Build();
        consumer.Subscribe("evidence.events");
        var found = new List<(string Name, string Body)>();

        while (consumer.Consume(found.Count == 0 ? _arrives : _quiet) is { Message: var message })
        {
            if (message.Value.Contains(text, StringComparison.Ordinal))
            {
                found.Add((Encoding.UTF8.GetString(message.Headers.GetLastBytes("message-type")), message.Value));
            }
        }

        return found;
    }
}
