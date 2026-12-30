using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Payments.Application.Access;
using Platform.Payments.Application.Transfers;
using Platform.Payments.Application.Ways;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Company;
using Platform.Payments.Domain.Transfers;

namespace Platform.Payments.Application.Company;

public sealed record AskCompanyAccount(string? Holder, string? Bank, string? Branch, string? Number, string? Reason)
    : ICommand<CompanyRoom>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeCompany);

    public AuditSubject Audit => new("company.ask", Bank ?? string.Empty, Reason);
}

public sealed class AskCompanyAccountValidator : AbstractValidator<AskCompanyAccount>
{
    public const int LongestText = 120;

    public AskCompanyAccountValidator(IPayWays ways)
    {
        RuleFor(request => request.Holder).NeedsText(LongestText);
        RuleFor(request => request.Bank).NeedsText(LongestText);
        RuleFor(request => request.Branch).NeedsText(LongestText);
        RuleFor(request => request.Number)
            .Must(number => ways.IsNumber(ways.Find(CompanyDesk.Way)!, number)).WithErrorCode(RequestErrorCodes.WrongFormat);
    }
}

public sealed class AskCompanyAccountHandler(
    CompanyDesk desk, ICompanyAccountStore accounts, IIdentifierSource identifiers, TimeProvider clock)
    : IRequestHandler<AskCompanyAccount, CompanyRoom>
{
    private const int ShownDigits = 4;

    public async Task<Result<CompanyRoom>> HandleAsync(AskCompanyAccount request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await accounts.LockAsync(cancellationToken);

        if (await accounts.IsOneWaitingAsync(cancellationToken))
        {
            return new Error(CompanyErrorCodes.AlreadyAsked, ErrorKind.Conflict);
        }

        var receiver = new Receiver(CompanyDesk.Way, request.Number!, request.Holder!.Trim(), new Dictionary<string, string>
        {
            [CompanyDesk.BankField] = request.Bank!.Trim(),
            [CompanyDesk.BranchField] = request.Branch!.Trim(),
        });
        accounts.Add(new CompanyAccount(
            new CompanyAccountId(identifiers.Next()),
            desk.Lock(receiver),
            request.Number![^ShownDigits..],
            request.Bank.Trim(),
            desk.MemberId,
            clock.GetUtcNow()));
        return await desk.ShowAsync(cancellationToken);
    }
}

public sealed record ApproveCompanyAccount(Guid Id) : ICommand<CompanyRoom>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeCompany);

    public AuditSubject Audit => new("company.approve", Id.ToString(), null) { NeedsReason = false };
}

public sealed class ApproveCompanyAccountHandler(
    CompanyDesk desk, TransferDesk transfers, IPaymentCompany company, ISettings settings, TimeProvider clock)
    : IRequestHandler<ApproveCompanyAccount, CompanyRoom>
{
    public async Task<Result<CompanyRoom>> HandleAsync(ApproveCompanyAccount request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!company.IsOpen)
        {
            return new Error(CompanyErrorCodes.Closed, ErrorKind.Unavailable);
        }

        var account = await desk.TakeAsync(request.Id, cancellationToken);
        var approved = account.Succeeded ? account.Value.Approve(desk.MemberId, clock.GetUtcNow()) : account;

        if (!approved.Succeeded)
        {
            return Result.Failure<CompanyRoom>(approved.Errors);
        }

        var paisa = Money.FromTaka((await settings.ReadAsync(cancellationToken)).WholeNumber(PaymentsSettings.TestTaka));
        transfers.Pay(TransferKind.Test, request.Id, paisa, desk.ReadReceiver(account.Value));
        return await desk.ShowAsync(cancellationToken);
    }
}

public sealed record RefuseCompanyAccount(Guid Id, string? Reason) : ICommand<CompanyRoom>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeCompany);

    public AuditSubject Audit => new("company.refuse", Id.ToString(), Reason);
}

public sealed class RefuseCompanyAccountHandler(CompanyDesk desk, TimeProvider clock)
    : IRequestHandler<RefuseCompanyAccount, CompanyRoom>
{
    public async Task<Result<CompanyRoom>> HandleAsync(RefuseCompanyAccount request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = await desk.TakeAsync(request.Id, cancellationToken);
        var refused = account.Succeeded ? account.Value.Refuse(desk.MemberId, clock.GetUtcNow()) : account;
        return refused.Succeeded ? await desk.ShowAsync(cancellationToken) : Result.Failure<CompanyRoom>(refused.Errors);
    }
}
