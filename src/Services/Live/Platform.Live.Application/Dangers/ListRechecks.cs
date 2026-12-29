using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.Dangers;

public sealed record ListRechecks(int? Size) : IQuery<Page<DangerView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewDangers);
}

public sealed class ListRechecksValidator : AbstractValidator<ListRechecks>
{
    public ListRechecksValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListRechecksHandler(
    IDangerStore dangers,
    DangerTypeReader types,
    DangerViewers viewers,
    IDoubtStore doubted,
    DangerDoubts doubts,
    ISettings settings,
    TimeProvider clock) : IRequestHandler<ListRechecks, Page<DangerView>>
{
    public async Task<Result<Page<DangerView>>> HandleAsync(ListRechecks request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = clock.GetUtcNow();
        var size = request.Size ?? PageSize.Default;
        var filling = (await settings.ReadAsync(cancellationToken)).WholeNumber(LiveSettings.FillingRecheckHours);
        var found = new List<Danger>(await dangers.ListUnconfirmedAsync(
            new UnconfirmedFilter(null, now.AddHours(-filling), now), size + 1, cancellationToken));

        foreach (var type in await types.ListAsync(cancellationToken))
        {
            if (type.State.RecheckAfterHours is { } hours)
            {
                found.AddRange(await dangers.ListUnconfirmedAsync(
                    new UnconfirmedFilter(type.Definition.Key, now.AddHours(-hours), now), size + 1, cancellationToken));
            }
        }

        found.AddRange(await doubted.ListDoubtedAsync(now, size + 1, cancellationToken));
        var viewer = await viewers.CreateAsync(cancellationToken);
        var shown = await doubts.AddAsync(
            [.. found.DistinctBy(danger => danger.Id).Select(viewer.Show)], cancellationToken);
        return shown.OrderBy(danger => danger.RecheckAt).ToPage(size);
    }
}
