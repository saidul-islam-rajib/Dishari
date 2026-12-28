namespace Platform.Domain;

public interface IIdentifierSource
{
    Guid Next();
}
