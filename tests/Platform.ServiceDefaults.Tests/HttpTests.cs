using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Platform.Application;
using Platform.Domain;
using Platform.ServiceDefaults.Health;
using Platform.ServiceDefaults.Http;
using Platform.ServiceDefaults.Versioning;

namespace Platform.ServiceDefaults.Tests;

public sealed class HttpTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_service_reports_its_exact_source()
    {
        await using var app = SampleApp.Build();
        await app.StartAsync(Token);

        var version = await app.GetTestClient().GetFromJsonAsync<ServiceVersion>(ServiceDefaultsRegistration.VersionPath, Token);

        version!.Service.ShouldBe("Platform.ServiceDefaults.Tests");
        version.Commit.Length.ShouldBe(40);
    }

    [Fact]
    public async Task A_service_starts_when_the_monitoring_address_does_not_answer()
    {
        await using var app = SampleApp.Build(null, ("Telemetry:Endpoint", "http://localhost:1"));
        await app.StartAsync(Token);

        (await app.GetTestClient().GetAsync(HealthEndpoints.LivePath, Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(HealthStatus.Healthy, HttpStatusCode.OK)]
    [InlineData(HealthStatus.Unhealthy, HttpStatusCode.ServiceUnavailable)]
    public async Task Readiness_follows_the_checks_and_life_does_not(HealthStatus status, HttpStatusCode expected)
    {
        await using var app = SampleApp.Build(builder => builder.Services.AddHealthChecks()
            .AddCheck("database", () => new HealthCheckResult(status, "private reason")));
        await app.StartAsync(Token);

        var ready = await app.GetTestClient().GetAsync(HealthEndpoints.ReadyPath, Token);

        ready.StatusCode.ShouldBe(expected);
        (await ready.Content.ReadAsStringAsync(Token)).ShouldBe($$$"""{"status":"{{{status}}}","checks":{"database":"{{{status}}}"}}""");
        (await app.GetTestClient().GetAsync(HealthEndpoints.LivePath, Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(ErrorKind.Invalid, 400)]
    [InlineData(ErrorKind.Unauthenticated, 401)]
    [InlineData(ErrorKind.Forbidden, 403)]
    [InlineData(ErrorKind.NotFound, 404)]
    [InlineData(ErrorKind.Conflict, 409)]
    [InlineData(ErrorKind.Limited, 429)]
    [InlineData(ErrorKind.Unavailable, 503)]
    [InlineData((ErrorKind)99, 500)]
    public void Each_kind_of_error_has_a_status(ErrorKind kind, int status) => ErrorResponse.StatusOf(kind).ShouldBe(status);

    [Fact]
    public async Task Every_error_uses_one_format()
    {
        await using var app = SampleApp.Build();
        app.MapGet("/fail", () => Result.Failure<int>(
            new Error("sample.wrong", ErrorKind.Conflict, "name", new Dictionary<string, object> { ["limit"] = 5 }),
            new Error("sample.other", ErrorKind.Invalid)).ToResponse());
        app.MapGet("/crash", string () => throw new InvalidOperationException("private reason"));
        app.MapPost("/read", (Dictionary<string, int> body) => body.Count);
        await app.StartAsync(Token);
        var client = app.GetTestClient();

        var failed = await client.GetAsync("/fail", Token);
        failed.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadCodesAsync(failed)).ShouldBe(["sample.wrong", "sample.other"]);

        var crashed = await client.GetAsync("/crash", Token);
        crashed.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await crashed.Content.ReadAsStringAsync(Token)).ShouldNotContain("private reason");
        (await ReadCodesAsync(crashed)).ShouldBe([RequestErrorCodes.Unexpected]);

        using var broken = new StringContent("{ broken", System.Text.Encoding.UTF8, "application/json");
        var unreadable = await client.PostAsync("/read", broken, Token);
        unreadable.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadCodesAsync(unreadable)).ShouldBe([RequestErrorCodes.Malformed]);
    }

    [Theory]
    [InlineData("/text", """{"note":"a\u0000b"}""")]
    [InlineData("/names", """{"a\u0000b":"note"}""")]
    [InlineData("/text?search=a%00b", """{"note":"fine"}""")]
    [InlineData("/text?a%00b=search", """{"note":"fine"}""")]
    [InlineData("/text", """{"note":5}""")]
    public async Task Text_that_no_database_can_keep_is_refused(string path, string content)
    {
        await using var app = await StartReaderAsync();
        using var body = new StringContent(content, System.Text.Encoding.UTF8, "application/json");

        var answer = await app.GetTestClient().PostAsync(path, body, Token);

        answer.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadCodesAsync(answer)).ShouldBe([RequestErrorCodes.Malformed]);
    }

    [Theory]
    [InlineData("/text?search=%E0%A6%A2", """{"note":"ঢাকা\nline"}""", "ঢাকা\nline")]
    [InlineData("/text", """{"note":null}""", "")]
    [InlineData("/names", """{"name":"note"}""", "name")]
    public async Task Ordinary_text_is_read_as_it_was_written(string path, string content, string expected)
    {
        await using var app = await StartReaderAsync();
        using var body = new StringContent(content, System.Text.Encoding.UTF8, "application/json");

        var answer = await app.GetTestClient().PostAsync(path, body, Token);

        (await answer.Content.ReadFromJsonAsync<Dictionary<string, string>>(Token)).ShouldBe(new() { [expected] = expected });
    }

    [Fact]
    public void A_success_has_a_body_only_when_there_is_a_value()
    {
        Result.Success(Unit.Value).ToResponse().ShouldBeAssignableTo<IStatusCodeHttpResult>()!.StatusCode.ShouldBe(204);
        Result.Success(5).ToResponse().ShouldBeAssignableTo<IStatusCodeHttpResult>()!.StatusCode.ShouldBe(200);
    }

    private static async Task<WebApplication> StartReaderAsync()
    {
        var app = SampleApp.Build();
        app.MapPost("/text", (Note body) => Repeat(body.Text));
        app.MapPost("/names", (Dictionary<string, string> body) => Repeat(body.Keys.Single()));
        await app.StartAsync(Token);
        return app;
    }

    private static Dictionary<string, string> Repeat(string? text) => new() { [text ?? string.Empty] = text ?? string.Empty };

    private sealed record Note([property: System.Text.Json.Serialization.JsonPropertyName("note")] string? Text);

    private static async Task<string[]> ReadCodesAsync(HttpResponseMessage response)
    {
        using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(Token), cancellationToken: Token);
        return [.. body.RootElement.GetProperty("errors").EnumerateArray().Select(error => error.GetProperty("code").GetString()!)];
    }
}
