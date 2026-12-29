using System.Diagnostics.Metrics;
using System.Globalization;
using Microsoft.IdentityModel.JsonWebTokens;
using Platform.Application;
using Platform.Domain;
using Platform.Gateway.Routing;
using Platform.Gateway.SignIn;
using Platform.ServiceDefaults.Http;
using Yarp.ReverseProxy.Transforms;

namespace Platform.Gateway.Limits;

internal sealed partial class PeopleLimit
{
    public const string MeterName = "Platform.Gateway";

    private readonly IRequestCounter _counter;
    private readonly ISettings _settings;
    private readonly TimeProvider _clock;
    private readonly ILogger<PeopleLimit> _logger;
    private long _stopped;

    public PeopleLimit(
        IRequestCounter counter,
        ISettings settings,
        TimeProvider clock,
        IMeterFactory meters,
        ILogger<PeopleLimit> logger)
    {
        _counter = counter;
        _settings = settings;
        _clock = clock;
        _logger = logger;
        meters.Create(MeterName).CreateObservableCounter("platform.people_copies_stopped", () => Volatile.Read(ref _stopped));
    }

    public async Task<Error?> CheckAsync(HttpContext context, int people)
    {
        if (FindReader(context) is not { } reader)
        {
            return null;
        }

        var values = await _settings.ReadAsync(context.RequestAborted);
        var length = TimeSpan.FromMinutes(values.WholeNumber(GatewaySettingKeys.PeopleMinutes));
        var limit = values.WholeNumber(GatewaySettingKeys.PeopleRecords);
        var now = _clock.GetUtcNow().UtcTicks;
        var count = await _counter.CountAsync(now / length.Ticks, length, $"people:{reader}", people);

        if (count <= limit)
        {
            return null;
        }

        if (count - people <= limit)
        {
            Interlocked.Increment(ref _stopped);
            LogStop(reader, count, limit);
        }

        var minutes = (int)Math.Ceiling(TimeSpan.FromTicks(length.Ticks - (now % length.Ticks)).TotalMinutes);
        return new Error(
            RequestErrorCodes.TooManyPeople,
            ErrorKind.Limited,
            details: new Dictionary<string, object> { ["minutes"] = minutes });
    }

    private static string? FindReader(HttpContext context) =>
        context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
        ?? context.User.FindFirst(TokenReading.SessionClaim)?.Value;

    [LoggerMessage(LogLevel.Warning, "Account {Reader} was stopped after {Count} records of people, over the limit of {Limit}")]
    private partial void LogStop(string reader, long count, int limit);
}

internal sealed class PeopleStep(RequestDelegate next, PeopleLimit limit)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (await limit.CheckAsync(context, people: 0) is { } error)
        {
            await context.RefuseAsync(error);
            return;
        }

        await next(context);
    }

    public static async ValueTask CountAnswerAsync(ResponseTransformContext answer)
    {
        var context = answer.HttpContext;
        var given = context.Response.Headers[ResultResponses.PeopleHeader].ToString();
        context.Response.Headers.Remove(ResultResponses.PeopleHeader);

        if (!int.TryParse(given, NumberStyles.None, CultureInfo.InvariantCulture, out var people) || people == 0)
        {
            return;
        }

        var limit = context.RequestServices.GetRequiredService<PeopleLimit>();

        if (await limit.CheckAsync(context, people) is { } error)
        {
            answer.SuppressResponseBody = true;
            context.Response.Clear();
            await context.RefuseAsync(error);
        }
    }
}
