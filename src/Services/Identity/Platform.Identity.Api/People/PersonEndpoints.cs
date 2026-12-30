using Platform.Identity.Application.People;
using Platform.ServiceDefaults.Http;

namespace Platform.Identity.Api.People;

internal static class PersonEndpoints
{
    private const string Path = "/person";

    public static void MapPeople(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadOwnPerson, OwnPerson>(Path);
        endpoints.MapCommand<ProvePerson, OwnPerson>(HttpMethod.Post, $"{Path}/national-id");
    }
}
