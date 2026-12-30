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
        endpoints.MapCommand<AddTrainingPicture, TrainingPictureView>(HttpMethod.Post, "/admin/training/pictures");
        endpoints.MapCommand<TakePicture, MarkingTurn>(HttpMethod.Post, "/admin/training/take");
        endpoints.MapCommand<KeepPicture, MarkingTurn>(HttpMethod.Post, "/admin/training/keep");
        endpoints.MapCommand<GivePictureBack, Unit>(HttpMethod.Post, "/admin/training/give-back");
        endpoints.MapFile("/admin/training/pictures/{id:guid}/file", (id, range) => new ViewTrainingPicture(id, range));
        endpoints.MapQuery<ListDisagreements, Page<Disagreement>>("/admin/training/disagreements");
        endpoints.MapCommand<SettleMarks, TrainingPictureView>(HttpMethod.Post, "/admin/training/settle");
        endpoints.MapFile("/admin/training/disagreements/{id:guid}/file", (id, range) => new ViewDisputedPicture(id, range));
        endpoints.MapCommand<MarkPicture, TrainingPictureView>(HttpMethod.Post, "/admin/training/mark");
    }
}
