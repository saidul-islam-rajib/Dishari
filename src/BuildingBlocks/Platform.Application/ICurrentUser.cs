namespace Platform.Application;

public interface ICurrentUser
{
    Guid? AccountId { get; }

    Guid? SessionId { get; }
}
