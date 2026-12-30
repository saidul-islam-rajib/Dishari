using Platform.Application;
using Platform.Payments.Application.Refunds;
using Platform.ServiceDefaults.Http;

namespace Platform.Payments.Api.Refunds;

internal static class RefundEndpoints
{
    private const string Path = "/admin/refunds";

    public static void MapRefunds(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ListRefunds, Page<RefundRow>>(Path);
        endpoints.MapCommand<AskRefund, RefundRow>(HttpMethod.Post, Path);
        endpoints.MapCommand<ApproveRefund, RefundRow>(HttpMethod.Post, $"{Path}/approve");
        endpoints.MapCommand<StopRefund, RefundRow>(HttpMethod.Post, $"{Path}/stop");
    }
}
