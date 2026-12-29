using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Platform.Domain;

namespace Platform.ServiceDefaults.Http;

public sealed record ErrorItem(string Code, string? Field, IReadOnlyDictionary<string, object> Details);

public sealed record ErrorResponse(IReadOnlyList<ErrorItem> Errors, string? Trace)
{
    public static ErrorResponse From(IEnumerable<Error> errors) => new(
        [.. errors.Select(error => new ErrorItem(error.Code, error.Field, error.Details))],
        Activity.Current?.TraceId.ToString());

    public static int StatusOf(ErrorKind kind) => kind switch
    {
        ErrorKind.Invalid => StatusCodes.Status400BadRequest,
        ErrorKind.Unauthenticated => StatusCodes.Status401Unauthorized,
        ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
        ErrorKind.NotFound => StatusCodes.Status404NotFound,
        ErrorKind.Conflict => StatusCodes.Status409Conflict,
        ErrorKind.Limited => StatusCodes.Status429TooManyRequests,
        ErrorKind.Unavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError,
    };
}
