using Platform.Identity.Application.Lessons;
using Platform.ServiceDefaults.Http;

namespace Platform.Identity.Api.Lessons;

internal static class LessonEndpoints
{
    private const string Path = "/rider/lesson";

    public static void MapLesson(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadLesson, LessonView>(Path);
        endpoints.MapCommand<AnswerLesson, LessonResult>(HttpMethod.Post, Path);
    }
}
