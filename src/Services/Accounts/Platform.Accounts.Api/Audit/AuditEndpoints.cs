using Platform.Accounts.Application.Audit;
using Platform.Application;
using Platform.ServiceDefaults.Http;

namespace Platform.Accounts.Api.Audit;

internal static class AuditEndpoints
{
    private const string Path = "/admin/audit";

    public static void MapAudit(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapQuery<ListAuditRecords, Page<AuditRecordView>>(Path);
}
