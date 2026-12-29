using Platform.Application;
using Platform.Evidence.Application.Misuse;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Riders;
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
        endpoints.MapQuery<ListRiders, Page<RiderView>>("/admin/riders");
        endpoints.MapQuery<ReadRider, RiderView>("/admin/riders/{id:guid}");
        endpoints.MapQuery<ListRiderReports, Page<ReportView>>("/admin/riders/{id:guid}/reports");
        endpoints.MapQuery<ListReporters, IReadOnlyList<RiderView>>("/admin/reports/{id:guid}/riders");
        endpoints.MapQuery<ListSteps, StepList>("/admin/riders/{id:guid}/steps");
    }
}
