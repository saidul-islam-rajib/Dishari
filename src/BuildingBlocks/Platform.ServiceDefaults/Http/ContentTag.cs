using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Platform.ServiceDefaults.Http;

public static class ContentTag
{
    private const string ContentType = "application/json; charset=utf-8";
    private const string AlwaysAsk = "no-cache";

    public static RouteHandlerBuilder WithContentTag(this RouteHandlerBuilder route) => route.AddEndpointFilter(
        async (context, next) =>
        {
            var result = await next(context);

            if (result is not IValueHttpResult { Value: { } value } || result is not IStatusCodeHttpResult { StatusCode: StatusCodes.Status200OK })
            {
                return result;
            }

            var format = context.HttpContext.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value;
            var content = JsonSerializer.SerializeToUtf8Bytes(value, value.GetType(), format.SerializerOptions);
            var tag = new EntityTagHeaderValue($"\"{Convert.ToHexStringLower(SHA256.HashData(content))}\"");
            var headers = context.HttpContext.Response.GetTypedHeaders();
            headers.ETag = tag;
            context.HttpContext.Response.Headers.CacheControl = AlwaysAsk;

            return context.HttpContext.Request.GetTypedHeaders().IfNoneMatch
                .Any(known => known.Equals(EntityTagHeaderValue.Any) || known.Compare(tag, useStrongComparison: false))
                    ? Results.StatusCode(StatusCodes.Status304NotModified)
                    : Results.Bytes(content, ContentType);
        });
}
