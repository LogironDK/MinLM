namespace MinLM.Core;

/// <summary>Ошибка чтения или разбора книги.</summary>
public sealed class BookLoadException : Exception
{
    public BookLoadException(string message)
        : base(message)
    {
    }

    public BookLoadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
