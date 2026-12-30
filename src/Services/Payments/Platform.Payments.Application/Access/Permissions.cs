namespace Platform.Payments.Application.Access;

public static class Permissions
{
    public const string ViewMoney = "money.view";
    public const string ApproveMoney = "money.approve";
    public const string GiveRefunds = "refunds.give";
    public const string CloseDifferences = "daily_check.close";
    public const string ManageBankList = "bank_list.manage";
    public const string ChangeCompany = "company_account.change";
}
