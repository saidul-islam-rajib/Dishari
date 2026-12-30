using Microsoft.AspNetCore.Mvc;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Api.Uploads;
using Platform.Evidence.Application.Training;
using Platform.ServiceDefaults.Http;

namespace Platform.Evidence.Api.Training;

internal static class TrainingEndpoints
{
    public static void MapTraining(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadMarkingChoices, MarkingChoices>("/admin/training/choices");
        endpoints.MapQuery<ReadPictureGuide, PictureGuide>("/admin/training/guide");
        endpoints.MapCommand<ChangeGuideExample, Unit>(HttpMethod.Put, "/admin/training/guide/examples");
        endpoints.MapFile("/admin/training/guide/{id:guid}/file", (id, range) => new ViewGuidePicture(id, range));
        endpoints.MapCommand<AddTrainingPicture, TrainingPictureView>(HttpMethod.Post, "/admin/training/pictures");
        endpoints.MapCommand<TakePicture, MarkingTurn>(HttpMethod.Post, "/admin/training/take");
        endpoints.MapCommand<KeepPicture, MarkingTurn>(HttpMethod.Post, "/admin/training/keep");
        endpoints.MapCommand<GivePictureBack, Unit>(HttpMethod.Post, "/admin/training/give-back");
        endpoints.MapFile("/admin/training/pictures/{id:guid}/file", (id, range) => new ViewTrainingPicture(id, range));
        endpoints.MapQuery<ListDisagreements, Page<Disagreement>>("/admin/training/disagreements");
        endpoints.MapCommand<SettleMarks, TrainingPictureView>(HttpMethod.Post, "/admin/training/settle");
        endpoints.MapFile("/admin/training/disagreements/{id:guid}/file", (id, range) => new ViewDisputedPicture(id, range));
        endpoints.MapCommand<MarkPicture, TrainingPictureView>(HttpMethod.Post, "/admin/training/mark");
        endpoints.MapQuery<ListTrainingSets, Page<TrainingSetView>>("/admin/training/sets");
        endpoints.MapCommand<MakeTrainingSet, TrainingSetView>(HttpMethod.Post, "/admin/training/sets");
        endpoints.MapPost("/admin/training/sets/download", DownloadAsync);
    }

    private static async Task DownloadAsync(
        [FromBody] DownloadTrainingSet request, HttpContext context, IDispatcher dispatcher, SetPackage package)
    {
        var result = await dispatcher.SendAsync<DownloadTrainingSet, SetDownload>(request, context.RequestAborted);
        context.Response.Headers.CacheControl = "no-store";

        if (!result.Succeeded)
        {
            await result.ToResponse().ExecuteAsync(context);
            return;
        }

        context.Response.ContentType = SetPackage.Kind;
        await package.WriteAsync(result.Value, context.Response.BodyWriter.AsStream(), context.RequestAborted);
    }
}
