using Microsoft.AspNetCore.Http.Features;

namespace Platform.Gateway.Limits;

internal sealed class BodySizeStep(RequestDelegate next, GatewayOptions options)
{
    public Task InvokeAsync(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true
            && options.LargerBodies.FirstOrDefault(body => context.Request.Path.StartsWithSegments(body.Key)) is { Key: not null } larger
            && context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
        {
            size.MaxRequestBodySize = larger.Value;
        }

        return next(context);
    }
}
