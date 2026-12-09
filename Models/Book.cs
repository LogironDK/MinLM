namespace MinLM.Models;

/// <summary>Разобранная книга: метаданные и абзацы в порядке следования.</summary>
public sealed class Book
{
    public Book(string? title, string? author, IReadOnlyList<BookParagraph> paragraphs)
    {
        Title = Normalize(title, "Без названия");
        Author = Normalize(author, "Неизвестный автор");
        Paragraphs = paragraphs;
    }

    public string Title { get; }

    public string Author { get; }

    public IReadOnlyList<BookParagraph> Paragraphs { get; }

    private static string Normalize(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
}
