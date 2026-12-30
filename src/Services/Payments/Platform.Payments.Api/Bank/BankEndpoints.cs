using Platform.Application;
using Platform.Payments.Application.Bank;
using Platform.ServiceDefaults.Http;

namespace Platform.Payments.Api.Bank;

internal static class BankEndpoints
{
    private const string Path = "/admin/bank-lines";

    public static void MapBankLines(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ListBankLines, Page<BankLineRow>>(Path);
        endpoints.MapCommand<AddBankList, BankListAnswer>(HttpMethod.Post, Path);
        endpoints.MapCommand<MatchBankLine, BankLineRow>(HttpMethod.Post, $"{Path}/match");
        endpoints.MapCommand<MatchRefund, BankLineRow>(HttpMethod.Post, $"{Path}/match-refund");
        endpoints.MapCommand<BookBankLine, BankLineRow>(HttpMethod.Post, $"{Path}/book");
        endpoints.MapCommand<SetBankLineAside, BankLineRow>(HttpMethod.Post, $"{Path}/set-aside");
    }
}
