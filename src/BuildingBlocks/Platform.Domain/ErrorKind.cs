namespace Platform.Domain;

public enum ErrorKind
{
    Invalid,
    Unauthenticated,
    Forbidden,
    NotFound,
    Conflict,
    Limited,
    Unavailable,
}
