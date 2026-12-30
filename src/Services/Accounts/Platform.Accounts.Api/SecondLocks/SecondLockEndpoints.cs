using Platform.Accounts.Application.SecondLocks;
using Platform.Domain;
using Platform.ServiceDefaults.Http;

namespace Platform.Accounts.Api.SecondLocks;

internal static class SecondLockEndpoints
{
    private const string Path = "/account/second-lock";

    public static void MapSecondLocks(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadSecondLock, SecondLockView>(Path);
        endpoints.MapCommand<PrepareSecondLock, SecondLockKey>(HttpMethod.Post, Path);
        endpoints.MapCommand<TurnOnSecondLock, NewSpareCodes>(HttpMethod.Post, $"{Path}/on");
        endpoints.MapCommand<TurnOffSecondLock, Unit>(HttpMethod.Post, $"{Path}/off");
        endpoints.MapCommand<NameBackupNumber, Unit>(HttpMethod.Put, $"{Path}/backup");
    }
}
