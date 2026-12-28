using FluentValidation;

namespace Platform.Application;

public sealed record Page<TItem>(IReadOnlyList<TItem> Items, bool HasMore);

public static class PageSize
{
    public const int Default = 50;
    public const int Maximum = 100;

    public static Page<TItem> ToPage<TItem>(this IEnumerable<TItem> found, int size)
    {
        TItem[] items = [.. found];
        return new Page<TItem>([.. items.Take(size)], items.Length > size);
    }

    public static IRuleBuilderOptions<TRequest, int?> IsPageSize<TRequest>(this IRuleBuilder<TRequest, int?> rule) =>
        rule.InclusiveBetween(1, Maximum).WithErrorCode(RequestErrorCodes.OutOfRange);
}
