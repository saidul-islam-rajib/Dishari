using Platform.Domain;
using Platform.ServiceDefaults.Http;
using Platform.Talk.Application.Notices;
using Platform.Talk.Infrastructure.Notices;

namespace Platform.Talk.Api.Notices;

internal static class NoticeEndpoints
{
    private const string Path = "/notices";
    private const string Phones = $"{Path}/phones";
    private const string LockScreen = $"{Path}/lock-screen";
    private const string Team = "/admin/news";
    private const string Pretend = "/pretend/notices";

    public static void MapNotices(this WebApplication endpoints)
    {
        endpoints.MapQuery<ReadInbox, Inbox>(Path);
        endpoints.MapCommand<OpenNotices, Unit>(HttpMethod.Post, $"{Path}/open");
        endpoints.MapCommand<ChooseNotices, NoticeChoices>(HttpMethod.Post, $"{Path}/choices");
        endpoints.MapCommand<KeepPushPhone, Unit>(HttpMethod.Post, Phones);
        endpoints.MapCommand<ForgetPushPhone, Unit>(HttpMethod.Post, $"{Phones}/forget");
        endpoints.MapCommand<ShowOnLockScreen, Unit>(HttpMethod.Post, LockScreen);
        endpoints.MapCommand<HideFromLockScreen, Unit>(HttpMethod.Post, $"{LockScreen}/hide");
        endpoints.MapQuery<ListNews, IReadOnlyList<NewsForTeam>>(Team);
        endpoints.MapCommand<WriteNews, Unit>(HttpMethod.Post, Team);
        endpoints.MapCommand<StopNews, Unit>(HttpMethod.Post, $"{Team}/stop");

        if (endpoints.Services.GetService<IPushCompany>() is PretendPushCompany company)
        {
            endpoints.MapGet(Pretend, () => company.Messages);
        }
    }
}
