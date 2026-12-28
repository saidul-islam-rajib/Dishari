using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Platform.Application;

namespace Platform.ServiceDefaults.Http;

public sealed class RequestUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public const string AccountClaim = "sub";

    public const string SessionClaim = "sid";

    public Guid? AccountId => Read(AccountClaim);

    public Guid? SessionId => Read(SessionClaim);

    private Guid? Read(string claim) =>
        accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user
        && Guid.TryParse(user.FindFirstValue(claim), out var id)
            ? id
            : null;
}
