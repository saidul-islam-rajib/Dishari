using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Platform.Application;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;
using Platform.Testing;

namespace Platform.Evidence.Tests.Files;

public sealed class StorageRoomTests(Containers containers)
{
    private const long Gigabyte = 1024L * 1024 * 1024;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(0, StorageLevel.Free)]
    [InlineData(79, StorageLevel.Free)]
    [InlineData(80, StorageLevel.Filling)]
    [InlineData(94, StorageLevel.Filling)]
    [InlineData(95, StorageLevel.Paused)]
    [InlineData(300, StorageLevel.Paused)]
    public async Task Each_level_starts_exactly_at_its_percent(int percent, StorageLevel expected)
    {
        await using var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.CapacityGigabytes, "100");
        var ledger = Substitute.For<IStorageLedger>();
        ledger.SumBytesAsync(Token).Returns(percent * Gigabyte);
        var room = new StorageRoom(
            ledger, app.Services.GetRequiredService<ISettings>(), app.Services.GetRequiredService<StorageMeter>());

        var view = await room.MeasureAsync(Token);

        (view.Percent, view.Level).ShouldBe((percent, expected));
    }

    [Fact]
    public async Task Uploads_pause_when_the_room_is_used_up_and_go_on_when_there_is_more()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = await app.SignInAsync(Permissions.RecordRides, Permissions.ReviewReports);
        await app.SetAsync(EvidenceSettings.CapacityGigabytes, "1");
        await app.SetAsync(EvidenceSettings.PausePercent, "20");
        await app.SetAsync(EvidenceSettings.WarnPercent, "10");
        await (await new SampleFile((int)(Gigabyte / 4), "video/mp4").StartAsync(staff)).ReadAsync<UploadView>();

        var refused = await new SampleFile().StartAsync(staff);
        refused.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await refused.ReadCodesAsync()).ShouldBe([UploadErrorCodes.Paused]);
        (await (await staff.GetAsync("/admin/storage", Token)).ReadAsync<StorageView>())
            .ShouldBe(new StorageView(Gigabyte / 4, Gigabyte, 25, StorageLevel.Paused));

        await app.SetAsync(EvidenceSettings.CapacityGigabytes, "2");
        await (await new SampleFile().StartAsync(staff)).ReadAsync<UploadView>();
    }

    [Fact]
    public async Task Only_the_team_sees_the_used_room()
    {
        await using var app = new EvidenceApp(containers);
        using var person = await app.SignInAsync();
        (await person.GetAsync("/admin/storage", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task The_used_room_reaches_the_monitoring_without_any_request()
    {
        var seen = new ConcurrentDictionary<string, int>();
        await using var app = new EvidenceApp(containers);
        using var client = app.CreateClient();
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, me) =>
            {
                if (instrument.Meter.Scope == app.Services.GetRequiredService<IMeterFactory>())
                {
                    me.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<int>((instrument, value, _, _) => seen[instrument.Name] = value);
        listener.Start();

        (await Eventually.IsTrueAsync(
            () =>
            {
                listener.RecordObservableInstruments();
                return Task.FromResult(seen.ContainsKey("platform.storage_level") && seen.ContainsKey("platform.storage_used_percent"));
            },
            Token)).ShouldBeTrue();
        seen["platform.storage_level"].ShouldBe(0);
    }
}
