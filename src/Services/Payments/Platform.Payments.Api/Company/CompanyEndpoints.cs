using Platform.Payments.Application.Company;
using Platform.ServiceDefaults.Http;

namespace Platform.Payments.Api.Company;

internal static class CompanyEndpoints
{
    private const string Path = "/admin/company";

    public static void MapCompany(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadCompany, CompanyRoom>(Path);
        endpoints.MapCommand<AskCompanyAccount, CompanyRoom>(HttpMethod.Post, Path);
        endpoints.MapCommand<ApproveCompanyAccount, CompanyRoom>(HttpMethod.Post, $"{Path}/approve");
        endpoints.MapCommand<RefuseCompanyAccount, CompanyRoom>(HttpMethod.Post, $"{Path}/refuse");
    }
}
