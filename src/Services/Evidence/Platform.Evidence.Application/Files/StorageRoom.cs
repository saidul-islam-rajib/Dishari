using System.Diagnostics.Metrics;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;

namespace Platform.Evidence.Application.Files;

public enum StorageLevel
{
    Free,
    Filling,
    Paused,
}

public sealed record StorageView(long UsedBytes, long CapacityBytes, int Percent, StorageLevel Level);

public interface IStorageLedger
{
    Task<long> SumBytesAsync(CancellationToken cancellationToken);
}

public sealed class StorageMeter
{
    public const string MeterName = "Platform.Evidence";

    private StorageView? _latest;
    private WaitingFiles? _waiting;

    public StorageMeter(IMeterFactory meters)
    {
        ArgumentNullException.ThrowIfNull(meters);
        var meter = meters.Create(MeterName);
        meter.CreateObservableGauge("platform.storage_used_percent", () => Show((StorageView view) => view.Percent));
        meter.CreateObservableGauge("platform.storage_level", () => Show((StorageView view) => (int)view.Level));
        meter.CreateObservableGauge("platform.files_late", () => Show((WaitingFiles waiting) => waiting.Late));
        meter.CreateObservableGauge("platform.files_unchecked", () => Show((WaitingFiles waiting) => waiting.Unchecked));
        meter.CreateObservableGauge("platform.files_locked", () => Show((WaitingFiles waiting) => waiting.Locked));
    }

    public void Note(StorageView view) => Volatile.Write(ref _latest, view);

    public void Note(WaitingFiles waiting) => Volatile.Write(ref _waiting, waiting);

    private IEnumerable<Measurement<int>> Show(Func<StorageView, int> read) => Show(Volatile.Read(ref _latest), read);

    private IEnumerable<Measurement<int>> Show(Func<WaitingFiles, int> read) => Show(Volatile.Read(ref _waiting), read);

    private static IEnumerable<Measurement<int>> Show<T>(T? latest, Func<T, int> read)
        where T : class => latest is null ? [] : [new Measurement<int>(read(latest))];
}

public sealed class StorageRoom(IStorageLedger ledger, ISettings settings, StorageMeter meter)
{
    private const long Gigabyte = 1024L * 1024 * 1024;
    private const int Whole = 100;

    public async Task<StorageView> MeasureAsync(CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);
        var capacity = values.WholeNumber(EvidenceSettings.CapacityGigabytes) * Gigabyte;
        var used = await ledger.SumBytesAsync(cancellationToken);
        var percent = (int)Math.Min(int.MaxValue, used * Whole / capacity);
        var level = percent >= values.WholeNumber(EvidenceSettings.PausePercent) ? StorageLevel.Paused
            : percent >= values.WholeNumber(EvidenceSettings.WarnPercent) ? StorageLevel.Filling
            : StorageLevel.Free;
        var view = new StorageView(used, capacity, percent, level);
        meter.Note(view);
        return view;
    }
}

public sealed record GetStorage : IQuery<StorageView>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ReviewReports);
}

public sealed class GetStorageHandler(StorageRoom room) : IRequestHandler<GetStorage, StorageView>
{
    public async Task<Result<StorageView>> HandleAsync(GetStorage request, CancellationToken cancellationToken) =>
        await room.MeasureAsync(cancellationToken);
}
