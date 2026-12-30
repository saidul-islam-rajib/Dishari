using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Dangers;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Evidence.Tests.Running;
using Platform.Testing;

namespace Platform.Evidence.Tests.Training;

internal static class TrainingSamples
{
    public static Place Middle { get; } = new(23.75187, 90.39187);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static MarkPicture Marks(Guid id) => new()
    {
        Id = id,
        Boxes = [new MarkedBox("pothole", 0.4, 0.5, 0.2, 0.1)],
        Light = "day",
        Weather = "dry",
    };

    public static Task<Guid> CutAsync(this EvidenceApp app, Guid sender) => app.UseAsync(async services =>
    {
        var context = services.GetRequiredService<EvidenceContext>();
        var id = Guid.CreateVersion7();
        context.Add(Upload.CutFrom(
            Guid.CreateVersion7(), new UploadId(id), sender, new CheckedCopy("image/jpeg", 10, "test"), app.Clock.GetUtcNow()));
        await context.SaveChangesAsync(Token);
        return id;
    });

    public static async Task<Guid> AddPictureAsync(this EvidenceApp app, Guid sender, Place? place = null)
    {
        var id = await app.CutAsync(sender);
        await app.UseAsync(async services =>
        {
            var added = await services.GetRequiredService<TrainingLine>().AddAsync(
                id, place ?? Middle, app.Clock.GetUtcNow(), Token);
            added.Succeeded.ShouldBeTrue();
            return await services.GetRequiredService<EvidenceContext>().SaveChangesAsync(Token);
        });
        return id;
    }

    public static async Task<MarkingTurn> TakePictureAsync(this HttpClient staff) =>
        await (await staff.PostAsJsonAsync("/admin/training/take", new TakePicture(), Token)).ReadAsync<MarkingTurn>();

    public static Task<HttpResponseMessage> KeepPictureAsync(this HttpClient staff, Guid id) =>
        staff.PostAsJsonAsync("/admin/training/keep", new KeepPicture(id), Token);

    public static Task<HttpResponseMessage> GivePictureBackAsync(this HttpClient staff, Guid id) =>
        staff.PostAsJsonAsync("/admin/training/give-back", new GivePictureBack(id), Token);

    public static Task<HttpResponseMessage> OpenPictureAsync(this HttpClient staff, Guid id) =>
        staff.GetAsync($"/admin/training/pictures/{id}/file", Token);

    public static Task<HttpResponseMessage> OpenDisputedAsync(this HttpClient staff, Guid id) =>
        staff.GetAsync($"/admin/training/disagreements/{id}/file", Token);

    public static Task<HttpResponseMessage> MarkAsync(this HttpClient staff, MarkPicture marks) =>
        staff.PostAsJsonAsync("/admin/training/mark", marks, Responses.Format, Token);

    public static Task<HttpResponseMessage> AddToTrainingAsync(this HttpClient staff, Guid file) =>
        staff.PostAsJsonAsync("/admin/training/pictures", new AddTrainingPicture(file), Token);

    public static Task ChangeAsync(this EvidenceApp app, Guid id, Action<Upload> change) => app.UseAsync(async services =>
    {
        change((await services.GetRequiredService<IUploadStore>().FindAsync(new UploadId(id), Token))!);
        return await services.GetRequiredService<EvidenceContext>().SaveChangesAsync(Token);
    });

    public static Task KeepContentAsync(this EvidenceApp app, Guid id) =>
        app.Services.GetRequiredService<Amazon.S3.IAmazonS3>().PutObjectAsync(
            new Amazon.S3.Model.PutObjectRequest
            {
                BucketName = "checked",
                Key = id.ToString(),
                InputStream = new MemoryStream([1, 2, 3]),
                ContentType = "image/jpeg",
            },
            Token);
}
