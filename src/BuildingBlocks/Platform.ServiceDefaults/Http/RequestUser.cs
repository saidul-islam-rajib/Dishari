using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Platform.Application;

namespace Platform.ServiceDefaults.Http;

public sealed class RequestUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public const string AccountClaim = "sub";

    public const string SessionClaim = "sid";

    public const string TwoStepsClaim = "two_steps";

    public const string PhoneNumberClaim = "phone_number";

    public Guid? AccountId => Read(AccountClaim);

    public Guid? SessionId => Read(SessionClaim);

    public bool HasTwoSteps => accessor.HttpContext?.User.HasClaim(TwoStepsClaim, bool.TrueString) == true;

    public string? PhoneNumber => accessor.HttpContext?.User.FindFirstValue(PhoneNumberClaim);

    private Guid? Read(string claim) =>
        accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user
        && Guid.TryParse(user.FindFirstValue(claim), out var id)
            ? id
            : null;
}
