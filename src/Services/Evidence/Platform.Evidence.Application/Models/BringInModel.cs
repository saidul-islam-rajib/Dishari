using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Domain.Models;
using Platform.Evidence.Domain.Training;

namespace Platform.Evidence.Application.Models;

public interface IModelStore
{
    Task WaitForTurnAsync(CancellationToken cancellationToken);

    Task<int> FindLastNumberAsync(CancellationToken cancellationToken);

    Task<int?> FindSameAsync(string fingerprint, CancellationToken cancellationToken);

    Task<IReadOnlyList<PotholeModel>> ListAsync(int? before, int size, CancellationToken cancellationToken);

    Task<PotholeModel?> FindAsync(int number, CancellationToken cancellationToken);

    Task<IReadOnlyList<LiveChange>> ListChangesAsync(CancellationToken cancellationToken);

    void Add(PotholeModel model);

    void Add(LiveChange change);
}

public static class LiveModelFinder
{
    public static async Task<PotholeModel?> FindLiveAsync(this IModelStore models, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(models);
        return new LiveModels(await models.ListChangesAsync(cancellationToken)).Now is { } number
            ? await models.FindAsync(number, cancellationToken)
            : null;
    }
}

public sealed record ModelView(int Number, DateTimeOffset BroughtAt, ModelFacts Facts, IReadOnlyList<ModelFault> Faults)
{
    internal static ModelView Of(PotholeModel model, PotholeModel? live) => new(
        model.Number,
        model.BroughtAt,
        model.Facts,
        model.Number == live?.Number ? [] : ModelRules.Compare(model.Facts, live?.Facts));
}

public sealed record BringInModel(Stream Content, string? Reason) : ICommand<ModelView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageModels);

    public AuditSubject Audit => new("models.bring_in", string.Empty, Reason);
}

public sealed class BringInModelHandler(
    IModelStore models,
    ISetStore sets,
    IFileStore files,
    MarkingChoices choices,
    ModelPackageLimits limits,
    IIdentifierSource identifiers,
    ICurrentUser user,
    TimeProvider clock) : IRequestHandler<BringInModel, ModelView>
{
    private const string NetworkKind = "application/octet-stream";

    public async Task<Result<ModelView>> HandleAsync(BringInModel request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var opened = await ModelPackage.OpenAsync(request.Content, limits, cancellationToken);

        if (!opened.Succeeded)
        {
            return Result.Failure<ModelView>(opened.Errors);
        }

        await using var package = opened.Value;
        await models.WaitForTurnAsync(cancellationToken);

        if (await FindFaultAsync(package.Facts, cancellationToken) is { } fault)
        {
            return fault;
        }

        var number = await models.FindLastNumberAsync(cancellationToken) + 1;
        var model = new PotholeModel(
            new PotholeModelId(identifiers.Next()), number, package.Facts, user.AccountId!.Value, clock.GetUtcNow());
        await files.KeepAsync(FilePlace.Models, model.FileKey, NetworkKind, package.Network, cancellationToken);
        models.Add(model);
        return ModelView.Of(model, await models.FindLiveAsync(cancellationToken));
    }

    private async Task<Error?> FindFaultAsync(ModelFacts facts, CancellationToken cancellationToken)
    {
        if (facts.Dangers.Except(choices.Dangers.Select(choice => choice.Key)).Any()
            || facts.Lookalikes.Except(choices.Lookalikes.Select(choice => choice.Key)).Any())
        {
            return new Error(ModelErrorCodes.UnknownNames, ErrorKind.Invalid, "package");
        }

        if (await sets.FindAsync(facts.Set.Number, cancellationToken) is null)
        {
            return new Error(TrainingErrorCodes.UnknownSet, ErrorKind.Invalid, "package");
        }

        return await models.FindSameAsync(facts.Network.Sha256, cancellationToken) is { } same
            ? new Error(ModelErrorCodes.Same, ErrorKind.Conflict, "package", new Dictionary<string, object> { ["number"] = same })
            : null;
    }
}

public sealed record ListModels(int? Before, int? Size) : IQuery<Page<ModelView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageModels);
}

public sealed class ListModelsValidator : AbstractValidator<ListModels>
{
    public ListModelsValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListModelsHandler(IModelStore models) : IRequestHandler<ListModels, Page<ModelView>>
{
    public async Task<Result<Page<ModelView>>> HandleAsync(ListModels request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var live = await models.FindLiveAsync(cancellationToken);
        var found = await models.ListAsync(request.Before, size + 1, cancellationToken);
        return found.Select(model => ModelView.Of(model, live)).ToPage(size);
    }
}
