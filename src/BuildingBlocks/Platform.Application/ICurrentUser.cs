namespace Platform.Application;

public interface ICurrentUser
{
    Guid? AccountId { get; }
}
