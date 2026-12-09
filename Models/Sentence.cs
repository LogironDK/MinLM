namespace MinLM.Models;

/// <summary>
/// Одно предложение книги. Текст хранится в исходном виде — именно он попадает
/// в ответ бота. <see cref="Tokens"/> содержит нормализованные основы слов для поиска.
/// </summary>
public sealed class Sentence
{
    private readonly string[] _distinctTerms;

    public Sentence(
        int id,
        string text,
        string chapter,
        int paragraphId,
        IReadOnlyList<string> tokens,
        string normalizedText)
    {
        Id = id;
        Text = text;
        Chapter = chapter;
        ParagraphId = paragraphId;
        Tokens = tokens;
        NormalizedText = normalizedText;
        _distinctTerms = tokens.Distinct(StringComparer.Ordinal).ToArray();
    }

    public int Id { get; }

    public string Text { get; }

    public string Chapter { get; }

    public int ParagraphId { get; }

    public IReadOnlyList<string> Tokens { get; }

    public IReadOnlyList<string> DistinctTerms => _distinctTerms;

    public string NormalizedText { get; }

    public int TokenCount => Tokens.Count;

    public string ChapterTitle => string.IsNullOrWhiteSpace(Chapter) ? "Основной текст" : Chapter;
}
