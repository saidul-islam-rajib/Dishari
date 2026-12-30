using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Access;
using Platform.Payments.Application.Book;
using Platform.Payments.Domain.Bank;
using Platform.Payments.Domain.Book;

namespace Platform.Payments.Application.Bank;

public enum BankLineUse
{
    OwnMoney,
    BankCharge,
}

public sealed record BookBankLine(Guid Id, BankLineUse Use, string? Reason) : ICommand<BankLineRow>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ManageBankList);

    public AuditSubject Audit => new("bank_list.book", Id.ToString(), Reason);
}

public sealed class BookBankLineValidator : AbstractValidator<BookBankLine>
{
    public BookBankLineValidator() =>
        RuleFor(request => request.Use).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
}

public sealed class BookBankLineHandler(BankDesk desk, MoneyBook book, TimeProvider clock)
    : IRequestHandler<BookBankLine, BankLineRow>
{
    public const string Subject = "bank_line";

    public async Task<Result<BankLineRow>> HandleAsync(BookBankLine request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var line = await desk.TakeAsync(request.Id, cancellationToken);
        var used = line.Succeeded ? line.Value.Use(request.Id, desk.MemberId, clock.GetUtcNow()) : line;

        if (!used.Succeeded)
        {
            return Result.Failure<BankLineRow>(used.Errors);
        }

        var other = new Pot(request.Use == BankLineUse.OwnMoney ? Purpose.OwnMoney : Purpose.CompanyCharges);
        var bank = new Pot(Purpose.Company);
        await book.BookAsync(
            new Subject(Subject, request.Id),
            BookingKind.Settled,
            [line.Value.Paisa > 0 ? new Movement(other, bank, line.Value.Paisa) : new Movement(bank, other, -line.Value.Paisa)],
            cancellationToken);
        return BankLineRow.From(line.Value);
    }
}
