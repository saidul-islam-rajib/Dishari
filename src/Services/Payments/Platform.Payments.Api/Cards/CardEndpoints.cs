using Platform.Payments.Application.Cards;
using Platform.ServiceDefaults.Http;

namespace Platform.Payments.Api.Cards;

internal static class CardEndpoints
{
    private const string Path = "/cards";

    public static void MapCards(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ListOwnCards, IReadOnlyList<CardView>>(Path);
        endpoints.MapCommand<RemoveCard, IReadOnlyList<CardView>>(HttpMethod.Post, $"{Path}/remove");
    }
}
