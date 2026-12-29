using Platform.Domain;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Application.Senders;
using Platform.ServiceDefaults.Http;

namespace Platform.Evidence.Api.Reports;

internal static class ReviewEndpoints
{
    public static void MapReviews(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<TakeReview, ReviewTurn>(HttpMethod.Post, "/admin/reviews/take");
        endpoints.MapCommand<KeepReview, ReviewItem>(HttpMethod.Post, "/admin/reviews/keep");
        endpoints.MapCommand<GiveReviewBack, Unit>(HttpMethod.Post, "/admin/reviews/give-back");
        endpoints.MapCommand<DecideReview, DecisionView>(HttpMethod.Post, "/admin/reviews/decide");
        endpoints.MapCommand<UndoReview, DecisionView>(HttpMethod.Post, "/admin/reviews/undo");
        endpoints.MapCommand<TrustRider, TrustView>(HttpMethod.Post, "/admin/riders/trust");
        endpoints.MapQuery<ReadReport, ReviewedReport>("/admin/reports/{id:guid}");
    }
}
