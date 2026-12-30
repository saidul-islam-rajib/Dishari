using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Charges;
using Platform.Payments.Domain.Bank;
using Platform.Payments.Domain.Charges;

namespace Platform.Payments.Application.Bank;

public sealed record BankLineFilter(BankLineState? State, Guid? After);

public interface IBankLineStore
{
    Task<BankLine?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<string, BankLine>> ListKnownAsync(IReadOnlyCollection<string> numbers, CancellationToken cancellationToken);

    Task<IReadOnlyList<BankLine>> ListAsync(BankLineFilter filter, int size, CancellationToken cancellationToken);

    Task<bool> HasNoteAsync(string note, CancellationToken cancellationToken);

    Task LockAsync(CancellationToken cancellationToken);

    void Add(BankLine line);
}

public sealed record BankLineRow(
    Guid Id,
    string BankNumber,
    DateOnly Day,
    string Text,
    long Paisa,
    BankLineState State,
    Guid? SubjectId,
    Guid AddedBy,
    DateTimeOffset AddedAt,
    Guid? DecidedBy,
    DateTimeOffset? DecidedAt)
{
    public static BankLineRow From(BankLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return new BankLineRow(
            line.Id.Value,
            line.BankNumber,
            line.Day,
            line.Text,
            line.Paisa,
            line.State,
            line.SubjectId,
            line.AddedBy,
            line.AddedAt,
            line.DecidedBy,
            line.DecidedAt);
    }
}

public sealed class BankDesk(
    IBankLineStore lines, IChargeStore charges, ChargeDesk chargeDesk, References references, ICurrentUser user, TimeProvider clock)
{
    public Guid MemberId => user.AccountId!.Value;

    public async Task<Result<BankLine>> TakeAsync(Guid id, CancellationToken cancellationToken)
    {
        await lines.LockAsync(cancellationToken);
        return await lines.FindAsync(id, cancellationToken) is { } line
            ? line
            : new Error(BankErrorCodes.UnknownLine, ErrorKind.NotFound);
    }

    public async Task<bool> MatchAsync(BankLine line, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(line);
        return line.Paisa > 0
            && references.FindIn(line.Text) is [var only]
            && (await MatchAsync(line, only, person: null, cancellationToken)).Succeeded;
    }

    public async Task<Result> MatchAsync(BankLine line, string reference, Guid? person, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(line);

        if (line.Paisa <= 0)
        {
            return new Error(BankErrorCodes.NotMoneyIn, ErrorKind.Conflict);
        }

        if (await charges.FindReferenceAsync(reference, cancellationToken) is not { } known
            || await charges.TakeAsync(known.ChargeId, cancellationToken) is not { } charge
            || await charges.FindTryAsync(known.Id, cancellationToken) is not { } attempt)
        {
            return new Error(BankErrorCodes.UnknownReference, ErrorKind.NotFound, "reference");
        }

        var used = line.Use(charge.Id.Value, person, clock.GetUtcNow());

        if (used.Succeeded)
        {
            await chargeDesk.ArriveAsync(charge, chargeDesk.Reuse(attempt), line.Paisa, NumberOf(line), cancellationToken);
        }

        return used;
    }

    private static string NumberOf(BankLine line) => $"bank:{line.BankNumber}";
}
