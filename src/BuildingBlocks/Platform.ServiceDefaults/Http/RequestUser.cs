using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Platform.Application;

namespace Platform.ServiceDefaults.Http;

public sealed class RequestUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public const string AccountClaim = "sub";

    public Guid? AccountId =>
        accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user
        && Guid.TryParse(user.FindFirstValue(AccountClaim), out var accountId)
            ? accountId
            : null;
}
