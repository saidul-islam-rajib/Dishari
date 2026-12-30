using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Moves;
using Platform.Evidence.Application.Reviews;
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
        endpoints.MapQuery<ListDoubtedHoles, Page<DoubtedHole>>("/admin/reviews/doubted");
        endpoints.MapCommand<KeepHole, Unit>(HttpMethod.Post, "/admin/reviews/doubted/keep");
        endpoints.MapQuery<ListSuddenPlaces, Page<SuddenPlaceView>>("/admin/sudden-places");
        endpoints.MapCommand<CloseSuddenPlace, Unit>(HttpMethod.Post, "/admin/sudden-places/close");
        endpoints.MapQuery<ReadReport, ReviewedReport>("/admin/reports/{id:guid}");
    }
}
