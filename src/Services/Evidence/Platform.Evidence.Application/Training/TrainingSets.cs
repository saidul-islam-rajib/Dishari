using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Domain.Training;

namespace Platform.Evidence.Application.Training;

public sealed record StoredSet(TrainingSet Set, int Left);

public sealed record SetFile(Guid Id, string FileKey, RoadSide Side, Marking Marking);

public sealed record SetDownload(int Number, DateTimeOffset MadeAt, SetNames Names, IReadOnlyList<SetFile> Files);

public interface ISetStore
{
    Task WaitForTurnAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<TrainingPicture>> ListReadyAsync(CancellationToken cancellationToken);

    Task<int> FindLastNumberAsync(CancellationToken cancellationToken);

    Task<int?> FindSameAsync(string fingerprint, CancellationToken cancellationToken);

    Task<IReadOnlyList<StoredSet>> ListAsync(int? before, int size, CancellationToken cancellationToken);

    Task<TrainingSet?> FindAsync(int number, CancellationToken cancellationToken);

    Task<IReadOnlyList<SetFile>> ListFilesAsync(TrainingSetId id, CancellationToken cancellationToken);

    void Add(TrainingSet set, IReadOnlyCollection<SetPicture> pictures);
}

public sealed record TrainingSetView(
    int Number, DateTimeOffset MadeAt, int Left, SetCounts Counts, IReadOnlyList<string> Rare);

public sealed record MakeTrainingSet(string? Reason) : ICommand<TrainingSetView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageModels);

    public AuditSubject Audit => new("training.make_set", string.Empty, Reason);
}

public sealed class MakeTrainingSetHandler(
    ISetStore sets, MarkingChoices choices, ISettings settings, IIdentifierSource identifiers, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<MakeTrainingSet, TrainingSetView>
{
    public async Task<Result<TrainingSetView>> HandleAsync(MakeTrainingSet request, CancellationToken cancellationToken)
    {
        await sets.WaitForTurnAsync(cancellationToken);
        var ready = await sets.ListReadyAsync(cancellationToken);

        if (ready.Count == 0)
        {
            return new Error(TrainingErrorCodes.EmptySet, ErrorKind.Conflict);
        }

        var id = new TrainingSetId(identifiers.Next());
        SetPicture[] pictures = [.. ready.Select(picture =>
            new SetPicture(id.Value, picture.Id.Value, picture.SenderId, picture.Side, picture.Marking!))];
        var names = new SetNames(
            KeysOf(choices.Dangers),
            KeysOf(choices.Lookalikes),
            KeysOf(choices.Lights),
            KeysOf(choices.Weathers),
            KeysOf(choices.Hindrances));

        if (await sets.FindSameAsync(TrainingSet.FingerprintOf(names, pictures), cancellationToken) is { } same)
        {
            return new Error(
                TrainingErrorCodes.SameSet, ErrorKind.Conflict, details: new Dictionary<string, object> { ["number"] = same });
        }

        var number = await sets.FindLastNumberAsync(cancellationToken) + 1;
        var set = new TrainingSet(id, number, names, pictures, user.AccountId!.Value, clock.GetUtcNow());
        sets.Add(set, pictures);
        return SetViews.Of(new StoredSet(set, pictures.Length), await settings.ReadAsync(cancellationToken));
    }

    private static string[] KeysOf(IReadOnlyList<MarkingChoice> choices) => [.. choices.Select(choice => choice.Key)];
}

public sealed record ListTrainingSets(int? Before, int? Size) : IQuery<Page<TrainingSetView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageModels);
}

public sealed class ListTrainingSetsValidator : AbstractValidator<ListTrainingSets>
{
    public ListTrainingSetsValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListTrainingSetsHandler(ISetStore sets, ISettings settings)
    : IRequestHandler<ListTrainingSets, Page<TrainingSetView>>
{
    public async Task<Result<Page<TrainingSetView>>> HandleAsync(ListTrainingSets request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var values = await settings.ReadAsync(cancellationToken);
        var found = await sets.ListAsync(request.Before, size + 1, cancellationToken);
        return found.Select(stored => SetViews.Of(stored, values)).ToPage(size);
    }
}

public sealed record DownloadTrainingSet(int Number, string? Reason) : ICommand<SetDownload>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageModels);

    public AuditSubject Audit => new("training.download_set", FormattableString.Invariant($"{Number}"), Reason);
}

public sealed class DownloadTrainingSetHandler(ISetStore sets) : IRequestHandler<DownloadTrainingSet, SetDownload>
{
    public async Task<Result<SetDownload>> HandleAsync(DownloadTrainingSet request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await sets.FindAsync(request.Number, cancellationToken) is not { } set)
        {
            return new Error(TrainingErrorCodes.UnknownSet, ErrorKind.NotFound, "number");
        }

        var files = await sets.ListFilesAsync(set.Id, cancellationToken);
        return files.Count > 0
            ? new SetDownload(set.Number, set.MadeAt, set.Names, files)
            : new Error(TrainingErrorCodes.EmptySet, ErrorKind.Conflict);
    }
}

internal static class SetViews
{
    public static TrainingSetView Of(StoredSet stored, SettingValues values)
    {
        var fewest = values.WholeNumber(EvidenceSettings.FewestOfType);
        return new TrainingSetView(
            stored.Set.Number,
            stored.Set.MadeAt,
            stored.Left,
            stored.Set.Counts,
            [.. stored.Set.Counts.Types.Where(type => type.IsRare(fewest)).Select(type => type.Name)]);
    }
}
