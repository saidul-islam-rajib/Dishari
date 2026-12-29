using System.Net.Http.Json;
using Platform.Evidence.Application.Misuse;
using Platform.Evidence.Domain.Misuse;
using Platform.Testing;

namespace Platform.Evidence.Tests.Misuse;

internal static class MisuseRequests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> StepAsync(
        this HttpClient staff,
        Guid rider,
        StepKind kind,
        int? hours = null,
        bool serious = false,
        StepScope scope = StepScope.Everything,
        string? reason = "False holes") =>
        staff.PostAsJsonAsync(
            "/admin/riders/steps", new TakeStep(rider, kind, scope, hours, serious, reason), Responses.Format, Token);

    public static Task<HttpResponseMessage> LiftAsync(this HttpClient staff, Guid step, string? reason = "A mistake") =>
        staff.PostAsJsonAsync("/admin/riders/steps/lift", new LiftStep(step, reason), Token);

    public static async Task<StepList> ReadStepsAsync(this HttpClient staff, Guid rider) =>
        await (await staff.GetAsync($"/admin/riders/{rider}/steps", Token)).ReadAsync<StepList>();

    public static async Task<OwnStep[]> ReadOwnStepsAsync(this HttpClient phone) =>
        await (await phone.GetAsync("/misuse", Token)).ReadAsync<OwnStep[]>();
}
