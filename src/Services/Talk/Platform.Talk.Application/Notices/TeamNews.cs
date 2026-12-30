using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Talk.Application.Access;
using Platform.Talk.Domain.Notices;

namespace Platform.Talk.Application.Notices;

public sealed record NewsForTeam(
    Guid Id, NoticeGroup Group, IReadOnlyDictionary<string, NewsText> Texts, DateTimeOffset At, DateTimeOffset Until, DateTimeOffset? StoppedAt, bool IsPushed, Guid By);

public sealed record ListNews : IQuery<IReadOnlyList<NewsForTeam>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.WriteNews);
}

public sealed class ListNewsHandler(INewsStore news, ISettings settings) : IRequestHandler<ListNews, IReadOnlyList<NewsForTeam>>
{
    public async Task<Result<IReadOnlyList<NewsForTeam>>> HandleAsync(ListNews request, CancellationToken cancellationToken) =>
        (await news.ListAllAsync((await settings.ReadAsync(cancellationToken)).WholeNumber(TalkSettings.PageSize), cancellationToken))
            .Select(item => new NewsForTeam(item.Id.Value, item.Group, item.Texts, item.At, item.Until, item.StoppedAt, item.IsPushed, item.By))
            .ToArray();
}

public sealed record WriteNews(Guid Id, NoticeGroup Group, IReadOnlyDictionary<string, NewsText>? Texts, int Hours, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.WriteNews);

    public AuditSubject Audit => new("news.write", Id.ToString(), Reason);
}

public sealed class WriteNewsValidator : AbstractValidator<WriteNews>
{
    public const int LongestTitle = 80;
    public const int LongestText = 1000;
    public const int MostHours = 24 * 90;

    public WriteNewsValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Group).Must(group => group is NoticeGroup.Important or NoticeGroup.Updates or NoticeGroup.Offers)
            .WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.Hours).InclusiveBetween(1, MostHours).WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.Texts).Cascade(CascadeMode.Stop)
            .Must(texts => texts?.ContainsKey(News.MainLanguage) == true).WithErrorCode(RequestErrorCodes.Required)
            .Must(texts => texts!.Values.All(text => !string.IsNullOrWhiteSpace(text.Title) && !string.IsNullOrWhiteSpace(text.Text)))
            .WithErrorCode(RequestErrorCodes.Required)
            .Must(texts => texts!.Values.All(text => text.Title.Length <= LongestTitle && text.Text.Length <= LongestText))
            .WithErrorCode(RequestErrorCodes.TooLong);
    }
}

public sealed class WriteNewsHandler(INewsStore news, ICurrentUser user, TimeProvider clock) : IRequestHandler<WriteNews, Unit>
{
    public async Task<Result<Unit>> HandleAsync(WriteNews request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await news.FindAsync(new NewsId(request.Id), cancellationToken) is null)
        {
            var now = clock.GetUtcNow();
            news.Add(new News(new NewsId(request.Id), request.Group, request.Texts!, now, now.AddHours(request.Hours), user.AccountId!.Value));
        }

        return Unit.Value;
    }
}

public sealed record StopNews(Guid Id, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.WriteNews);

    public AuditSubject Audit => new("news.stop", Id.ToString(), Reason);
}

public sealed class StopNewsHandler(INewsStore news, INoticeStore notices, TimeProvider clock) : IRequestHandler<StopNews, Unit>
{
    public async Task<Result<Unit>> HandleAsync(StopNews request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await notices.LockAsync(request.Id, cancellationToken);

        if (await news.FindAsync(new NewsId(request.Id), cancellationToken) is not { } item)
        {
            return new Error(NoticeErrorCodes.UnknownNews, ErrorKind.NotFound, "id");
        }

        if (item.IsOver(clock.GetUtcNow()))
        {
            return new Error(NoticeErrorCodes.NewsOver, ErrorKind.Conflict);
        }

        item.Stop(clock.GetUtcNow());
        return Unit.Value;
    }
}
