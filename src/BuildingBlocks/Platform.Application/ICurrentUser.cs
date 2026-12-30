namespace Platform.Application;

public interface ICurrentUser
{
    Guid? AccountId { get; }

    Guid? SessionId { get; }

    bool HasTwoSteps { get; }

    string? PhoneNumber { get; }
}
