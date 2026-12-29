using System.Net.Http.Json;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Domain.Reports;
using Platform.Testing;

namespace Platform.Evidence.Tests.Reports;

internal static class ReportSamples
{
    private const double Apart = 0.0002;
    private const int PlacesInTurn = 1000;

    private static int _placed;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static SendReport Create(DateTimeOffset seenAt, params Guid[] files) => new()
    {
        Id = Guid.CreateVersion7(),
        Type = "pothole",
        Place = new PlaceInput(23.7001 + (Interlocked.Increment(ref _placed) % PlacesInTurn * Apart), 90.4001),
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

    public static DangerInput Hole { get; } = new()
    {
        Type = "pothole",
        Place = new PlaceInput(23.80012, 90.40012),
        Direction = 90,
        Size = new DangerSize(12, 60, null, false),
    };

    public static Task<HttpResponseMessage> DecideAsync(
        this HttpClient staff, Guid report, ReviewKind kind, DangerInput? hole = null, string? reason = "Test") =>
        staff.PostAsJsonAsync("/admin/reviews/decide", new DecideReview(report, kind, hole, reason), Responses.Format, Token);

    public static Task<HttpResponseMessage> UndoAsync(this HttpClient staff, Guid report, int number, string? reason = "Test") =>
        staff.PostAsJsonAsync("/admin/reviews/undo", new UndoReview(report, number, reason), Token);

    public static async Task<ReviewedReport> ReadReportAsync(this HttpClient staff, Guid report) =>
        await (await staff.GetAsync($"/admin/reports/{report}", Token)).ReadAsync<ReviewedReport>();

    public static Task<HttpResponseMessage> SendAsync(this HttpClient phone, SendReport report) =>
        phone.PostAsJsonAsync("/reports", report, Token);
}
