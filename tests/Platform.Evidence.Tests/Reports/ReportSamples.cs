using System.Net.Http.Json;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Reviews;
using Platform.Testing;

namespace Platform.Evidence.Tests.Reports;

internal static class ReportSamples
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static SendReport Create(DateTimeOffset seenAt, params Guid[] files) => new()
    {
        Id = Guid.CreateVersion7(),
        Type = "pothole",
        Place = new PlaceInput(23.8001, 90.4001),
        AccuracyMetres = 6.5,
        Direction = 90,
        Note = " Beside the drain ",
        SeenAt = seenAt,
        Files = files,
    };

    public static async Task<ReviewTurn> TakeAsync(this HttpClient staff) =>
        await (await staff.PostAsJsonAsync("/admin/reviews/take", new TakeReview(), Token)).ReadAsync<ReviewTurn>();

    public static Task<HttpResponseMessage> KeepAsync(this HttpClient staff, Guid report) =>
        staff.PostAsJsonAsync("/admin/reviews/keep", new KeepReview(report), Token);

    public static Task<HttpResponseMessage> GiveBackAsync(this HttpClient staff, Guid report) =>
        staff.PostAsJsonAsync("/admin/reviews/give-back", new GiveReviewBack(report), Token);

    public static Task<HttpResponseMessage> SendAsync(this HttpClient phone, SendReport report) =>
        phone.PostAsJsonAsync("/reports", report, Token);
}
