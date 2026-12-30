using Platform.Domain;
using Platform.ServiceDefaults.Http;
using Platform.Support.Application.Contacts;

namespace Platform.Support.Api.Contacts;

internal static class ContactEndpoints
{
    private const string Path = "/contacts";

    public static void MapContacts(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ListContacts, IReadOnlyList<ContactView>>(Path);
        endpoints.MapCommand<AskContact, ContactView>(HttpMethod.Post, Path);
        endpoints.MapCommand<AskContactAgain, ContactView>(HttpMethod.Post, $"{Path}/ask-again");
        endpoints.MapCommand<AgreeContact, ContactView>(HttpMethod.Post, $"{Path}/agree");
        endpoints.MapCommand<RemoveContact, Unit>(HttpMethod.Post, $"{Path}/remove");
        endpoints.MapCommand<StopContact, Unit>(HttpMethod.Post, $"{Path}/stop");
    }
}
