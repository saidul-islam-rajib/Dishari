using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Dangers;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Evidence.Tests.Running;
using Platform.Testing;

namespace Platform.Evidence.Tests.Training;

internal static class TrainingSamples
{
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
                id, place ?? new Place(23.75, 90.39), app.Clock.GetUtcNow(), Token);
            added.Succeeded.ShouldBeTrue();
            return await services.GetRequiredService<EvidenceContext>().SaveChangesAsync(Token);
        });
        return id;
    }

    public static Task<HttpResponseMessage> MarkAsync(this HttpClient staff, MarkPicture marks) =>
        staff.PostAsJsonAsync("/admin/training/mark", marks, Responses.Format, Token);

    public static Task<HttpResponseMessage> AddToTrainingAsync(this HttpClient staff, Guid file) =>
        staff.PostAsJsonAsync("/admin/training/pictures", new AddTrainingPicture(file), Token);
}
