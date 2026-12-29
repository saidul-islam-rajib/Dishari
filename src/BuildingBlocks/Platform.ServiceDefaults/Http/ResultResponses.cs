using System.Globalization;
using Microsoft.AspNetCore.Http;
using Platform.Application;
using Platform.Domain;

namespace Platform.ServiceDefaults.Http;

public static class ResultResponses
{
    public const string PeopleHeader = "People-Read";

    public static IResult ToResponse<TValue>(this Result<TValue> result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (!result.Succeeded)
        {
            return Results.Json(
                ErrorResponse.From(result.Errors),
                statusCode: ErrorResponse.StatusOf(result.Errors[0].Kind));
        }

        if (result.Value is Unit)
        {
            return Results.NoContent();
        }

        var people = PersonRecords.CountIn(result.Value);
        return people > 0 ? new PeopleResponse(result.Value, people) : Results.Ok(result.Value);
    }

    private sealed class PeopleResponse(object? value, int people) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.Headers[PeopleHeader] = people.ToString(CultureInfo.InvariantCulture);
            return Results.Ok(value).ExecuteAsync(httpContext);
        }
    }
}
