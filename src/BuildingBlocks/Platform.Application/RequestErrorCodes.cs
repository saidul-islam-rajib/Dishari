namespace Platform.Application;

public static class RequestErrorCodes
{
    public const string SignInRequired = "request.sign_in_required";
    public const string NotAllowed = "request.not_allowed";
    public const string TwoStepsRequired = "request.two_steps_required";
    public const string Required = "request.required";
    public const string TooLong = "request.too_long";
    public const string TooShort = "request.too_short";
    public const string OutOfRange = "request.out_of_range";
    public const string WrongFormat = "request.wrong_format";
    public const string Malformed = "request.malformed";
    public const string ChangedMeanwhile = "request.changed_meanwhile";
    public const string TooMany = "request.too_many";
    public const string TooManyPeople = "request.too_many_people";
    public const string ServiceOff = "request.service_off";
    public const string Paused = "request.paused";
    public const string UpdateApp = "request.update_app";
    public const string Unknown = "request.unknown";
    public const string Unexpected = "request.unexpected";
}
