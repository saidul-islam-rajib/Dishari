using Platform.Evidence.Application.Misuse;
using Platform.Evidence.Application.Senders;
using Platform.ServiceDefaults.Http;

namespace Platform.Evidence.Api.Misuse;

internal static class MisuseEndpoints
{
    public static void MapMisuse(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ListOwnSteps, IReadOnlyList<OwnStep>>("/misuse");
        endpoints.MapCommand<AskStepReview, OwnStep>(HttpMethod.Post, "/misuse/ask");
        endpoints.MapCommand<TrustRider, TrustView>(HttpMethod.Post, "/admin/riders/trust");
        endpoints.MapCommand<TakeStep, StepView>(HttpMethod.Post, "/admin/riders/steps");
        endpoints.MapCommand<LiftStep, StepView>(HttpMethod.Post, "/admin/riders/steps/lift");
        endpoints.MapQuery<ListStepReviews, IReadOnlyList<StepReview>>("/admin/riders/step-reviews");
        endpoints.MapCommand<DecideStepReview, StepView>(HttpMethod.Post, "/admin/riders/step-reviews/decide");
        endpoints.MapQuery<ListSteps, StepList>("/admin/riders/{id:guid}/steps");
    }
}
