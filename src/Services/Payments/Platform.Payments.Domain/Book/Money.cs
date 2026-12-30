namespace Platform.Payments.Domain.Book;

public static class Money
{
    public const long PaisaInTaka = 100;

    public static long FromTaka(int taka) => taka * PaisaInTaka;
}
