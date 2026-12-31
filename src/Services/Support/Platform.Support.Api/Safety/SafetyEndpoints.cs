using Platform.Domain;
using Platform.ServiceDefaults.Http;
using Platform.Support.Application.Safety;

namespace Platform.Support.Api.Safety;

internal static class SafetyEndpoints
{
    private const string Path = "/safety-question";

    public static void MapSafety(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadSafetyLine, SafetyLine>("/safety-line/{tripId}");
        endpoints.MapQuery<ReadSafetyQuestion, OpenSafetyQuestion>(Path);
        endpoints.MapCommand<SeeSafetyQuestion, Unit>(HttpMethod.Post, $"{Path}/seen");
        endpoints.MapCommand<AnswerSafetyQuestion, Unit>(HttpMethod.Post, $"{Path}/answer");
    }
}
