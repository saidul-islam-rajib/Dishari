using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Domain;

namespace Platform.ServiceDefaults.Http;

public sealed class InsideOptions
{
    public const string Section = "Inside";
    public const int ShortestKey = 32;

    [Required]
    [MinLength(ShortestKey)]
    public string? Key { get; set; }

    public Dictionary<string, string> Callers { get; } = [];

    public string KeyOf(string? caller) => caller is null ? Key! : Callers[caller];
}

public static class InsideCalls
{
    public const string Prefix = "/inside";
    public const string KeyHeader = "X-Inside-Key";

    public static RouteGroupBuilder MapInside(this IEndpointRouteBuilder endpoints, string? caller = null)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        var key = SHA256.HashData(Encoding.UTF8.GetBytes(endpoints.ServiceProvider.GetRequiredService<InsideOptions>().KeyOf(caller)));
        return endpoints.MapGroup(Prefix).AddEndpointFilter(async (context, next) =>
            IsRight(context.HttpContext.Request, key)
                ? await next(context)
                : Result.Failure<Unit>([new Error(RequestErrorCodes.Unknown, ErrorKind.NotFound)]).ToResponse());
    }

    private static bool IsRight(HttpRequest request, byte[] key) =>
        CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(request.Headers[KeyHeader].ToString())), key);
}
