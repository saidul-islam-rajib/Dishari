using Platform.Evidence.Application.Training;
using Platform.ServiceDefaults.Http;

namespace Platform.Evidence.Api.Training;

internal static class TrainingEndpoints
{
    public static void MapTraining(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadMarkingChoices, MarkingChoices>("/admin/training/choices");
        endpoints.MapCommand<AddTrainingPicture, TrainingPictureView>(HttpMethod.Post, "/admin/training/pictures");
        endpoints.MapCommand<MarkPicture, TrainingPictureView>(HttpMethod.Post, "/admin/training/mark");
    }
}
