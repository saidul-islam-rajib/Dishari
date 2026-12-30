namespace Platform.Accounts.Application;

public static class AccountSettings
{
    public const string AppRefreshSeconds = "apps.refresh_seconds";
    public const string Countries = "accounts.countries";
    public const string AdultYears = "accounts.adult_years";
    public const string CodeDigits = "codes.digits";
    public const string CodeSeconds = "codes.valid_seconds";
    public const string CodeTries = "codes.tries";
    public const string CodesPerHour = "codes.per_hour";
    public const string AllCodesPerHour = "codes.all_per_hour";
    public const string CodeResendSeconds = "codes.resend_seconds";
    public const string CodeKeepHours = "codes.keep_hours";
    public const string MessageKeepDays = "messages.keep_days";
    public const string MessagesShown = "messages.shown";
    public const string CodeBySms = "codes.sms_on";
    public const string CodeByCall = "codes.call_on";
    public const string CodeByWhatsApp = "codes.whatsapp_on";
    public const string CodeByEmail = "codes.email_on";
    public const string SignUpWith = "accounts.sign_up_with";
    public const string CodeOrder = "codes.order";
    public const string AccessSeconds = "sessions.access_seconds";
    public const string SessionDays = "sessions.days";
    public const string OpenTypes = "accounts.open_types";
    public const string OnePhone = "accounts.one_phone";
    public const string RecoveryWaitHours = "recoveries.wait_hours";
    public const string RecoveryDays = "recoveries.days";
    public const string RecoveryKeepDays = "recoveries.keep_days";
    public const string RideMeetingKeepHours = "rides.keep_hours";
    public const string QuickSignIn = "quick_keys.is_on";
    public const string QuickQuestionSeconds = "quick_keys.question_seconds";
    public const string SecondLockTries = "second_lock.tries";
    public const string SecondLockPauseMinutes = "second_lock.pause_minutes";
    public const string StaffInvitationHours = "staff.invitation_hours";
    public const string StaffTries = "staff.tries";
    public const string StaffLockMinutes = "staff.lock_minutes";
    public const string StaffSessionHours = "staff.session_hours";
}
