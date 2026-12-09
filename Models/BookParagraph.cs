namespace MinLM.Models;

/// <summary>Абзац книги вместе с названием главы, к которой он относится.</summary>
public sealed record BookParagraph(string Text, string Chapter)
{
    public string ChapterTitle => string.IsNullOrWhiteSpace(Chapter) ? "Основной текст" : Chapter;
}
