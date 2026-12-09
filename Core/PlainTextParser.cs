using System.Text.RegularExpressions;
using MinLM.Models;

namespace MinLM.Core;

/// <summary>Простой загрузчик обычного текста: абзацы разделяются пустыми строками.</summary>
internal static class PlainTextParser
{
    private static readonly Regex ParagraphSeparator = new(@"\r?\n\s*\r?\n", RegexOptions.Compiled);

    public static Book Parse(string path)
    {
        string text;

        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new BookLoadException($"Не удалось прочитать текстовый файл: {exception.Message}", exception);
        }

        string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        string[] blocks = ParagraphSeparator.Split(normalized);

        // Если пустых строк нет, считаем абзацем каждую непустую строку.
        if (blocks.Length <= 1)
        {
            blocks = normalized.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        }

        var paragraphs = new List<BookParagraph>();
        foreach (string block in blocks)
        {
            string paragraph = Regex.Replace(block, @"\s+", " ").Trim();
            if (paragraph.Length > 0)
            {
                paragraphs.Add(new BookParagraph(paragraph, string.Empty));
            }
        }

        if (paragraphs.Count == 0)
        {
            throw new BookLoadException("Текстовый файл не содержит текста.");
        }

        return new Book(Path.GetFileNameWithoutExtension(path), string.Empty, paragraphs);
    }
}
