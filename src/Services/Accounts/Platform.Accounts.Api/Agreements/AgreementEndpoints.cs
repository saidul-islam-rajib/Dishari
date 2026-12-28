using Platform.Accounts.Application.Agreements;
using Platform.Domain;
using Platform.ServiceDefaults.Http;

namespace Platform.Accounts.Api.Agreements;

internal static class AgreementEndpoints
{
    private const string Path = "/agreements";
    private const string OwnPath = "/account/agreements";

    public static void MapAgreements(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadAgreements, IReadOnlyList<AgreementView>>(Path).WithContentTag();
        endpoints.MapQuery<ReadOwnAnswers, IReadOnlyList<OwnAnswer>>(OwnPath);
        endpoints.MapCommand<GiveAnswers, Unit>(HttpMethod.Post, OwnPath);
    }
}
