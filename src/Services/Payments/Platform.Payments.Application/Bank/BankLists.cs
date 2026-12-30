using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Access;
using Platform.Payments.Domain.Bank;

namespace Platform.Payments.Application.Bank;

public sealed record BankListAnswer(int Added, int Known, int Matched, int Open);

public sealed record AddBankList(string? Name, string? Content) : ICommand<BankListAnswer>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageBankList);

    public AuditSubject Audit => new("bank_list.add", Name ?? string.Empty, null) { NeedsReason = false };
}

public sealed class AddBankListValidator : AbstractValidator<AddBankList>
{
    public const int LongestName = 200;
    public const int LongestContent = 900_000;

    public AddBankListValidator()
    {
        RuleFor(request => request.Name).NeedsText(LongestName);
        RuleFor(request => request.Content).NeedsText(LongestContent);
    }
}

public sealed class AddBankListHandler(
    BankListReader reader, IBankLineStore lines, BankDesk desk, IIdentifierSource identifiers, TimeProvider clock)
    : IRequestHandler<AddBankList, BankListAnswer>
{
    public async Task<Result<BankListAnswer>> HandleAsync(AddBankList request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var read = reader.Read(request.Content!);

        if (!read.Succeeded)
        {
            return Result.Failure<BankListAnswer>(read.Errors);
        }

        await lines.LockAsync(cancellationToken);
        var known = await lines.ListKnownAsync([.. read.Value.Select(line => line.BankNumber)], cancellationToken);

        if (read.Value.FirstOrDefault(line =>
            known.TryGetValue(line.BankNumber, out var old) && !old.Says(line.Day, line.Text, line.Paisa)) is { } changed)
        {
            return new Error(BankErrorCodes.ChangedRow, ErrorKind.Conflict, changed.BankNumber);
        }

        var added = read.Value.Where(line => !known.ContainsKey(line.BankNumber)).Select(line => new BankLine(
            new BankLineId(identifiers.Next()), line.BankNumber, line.Day, line.Text, line.Paisa, desk.MemberId, clock.GetUtcNow()))
            .ToArray();
        var matched = 0;

        foreach (var line in added)
        {
            lines.Add(line);
            matched += await desk.MatchAsync(line, cancellationToken) ? 1 : 0;
        }

        return new BankListAnswer(added.Length, known.Count, matched, added.Length - matched);
    }
}

public sealed record ListBankLines(BankLineState? State, Guid? After, int? Size) : IQuery<Page<BankLineRow>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewMoney);
}

public sealed class ListBankLinesValidator : AbstractValidator<ListBankLines>
{
    public ListBankLinesValidator()
    {
        RuleFor(request => request.Size).IsPageSize();
        RuleFor(request => request.State).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
    }
}

public sealed class ListBankLinesHandler(IBankLineStore lines) : IRequestHandler<ListBankLines, Page<BankLineRow>>
{
    public async Task<Result<Page<BankLineRow>>> HandleAsync(ListBankLines request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var found = await lines.ListAsync(new BankLineFilter(request.State, request.After), size + 1, cancellationToken);
        return found.Select(BankLineRow.From).ToPage(size);
    }
}

public sealed record MatchBankLine(Guid Id, string? Reference, string? Reason) : ICommand<BankLineRow>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageBankList);

    public AuditSubject Audit => new("bank_list.match", Id.ToString(), Reason);
}

public sealed class MatchBankLineValidator : AbstractValidator<MatchBankLine>
{
    private const int LongestReference = 40;

    public MatchBankLineValidator() => RuleFor(request => request.Reference).NeedsText(LongestReference);
}

public sealed class MatchBankLineHandler(BankDesk desk, References references) : IRequestHandler<MatchBankLine, BankLineRow>
{
    public async Task<Result<BankLineRow>> HandleAsync(MatchBankLine request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (references.FindIn(request.Reference!) is not [var reference])
        {
            return new Error(BankErrorCodes.UnknownReference, ErrorKind.NotFound, "reference");
        }

        var line = await desk.TakeAsync(request.Id, cancellationToken);
        var matched = line.Succeeded
            ? await desk.MatchAsync(line.Value, reference, desk.MemberId, cancellationToken)
            : line;
        return matched.Succeeded ? BankLineRow.From(line.Value) : Result.Failure<BankLineRow>(matched.Errors);
    }
}

public sealed record SetBankLineAside(Guid Id, string? Reason) : ICommand<BankLineRow>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageBankList);

    public AuditSubject Audit => new("bank_list.set_aside", Id.ToString(), Reason);
}

public sealed class SetBankLineAsideHandler(BankDesk desk, TimeProvider clock) : IRequestHandler<SetBankLineAside, BankLineRow>
{
    public async Task<Result<BankLineRow>> HandleAsync(SetBankLineAside request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var line = await desk.TakeAsync(request.Id, cancellationToken);
        var aside = line.Succeeded ? line.Value.SetAside(desk.MemberId, clock.GetUtcNow()) : line;
        return aside.Succeeded ? BankLineRow.From(line.Value) : Result.Failure<BankLineRow>(aside.Errors);
    }
}
