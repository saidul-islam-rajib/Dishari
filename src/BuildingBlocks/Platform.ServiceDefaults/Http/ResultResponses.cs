using Microsoft.AspNetCore.Http;
using Platform.Domain;

namespace Platform.ServiceDefaults.Http;

public static class ResultResponses
{
    public static IResult ToResponse<TValue>(this Result<TValue> result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (!result.Succeeded)
        {
            return Results.Json(
                ErrorResponse.From(result.Errors),
                statusCode: ErrorResponse.StatusOf(result.Errors[0].Kind));
        }

        return result.Value is Unit ? Results.NoContent() : Results.Ok(result.Value);
    }
}
