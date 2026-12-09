using System.Text;
using System.Xml;
using System.Xml.Linq;
using MinLM.Models;

namespace MinLM.Core;

/// <summary>
/// Читает FB2 без привязки к пространству имён: элементы ищутся по локальному имени.
/// Текст берётся из body, сноски (body name="notes") пропускаются.
/// </summary>
internal static class Fb2Parser
{
    private const string NotesBodyName = "notes";

    public static Book Parse(string path)
    {
        XDocument document;

        try
        {
            document = XDocument.Load(path, LoadOptions.PreserveWhitespace);
        }
        catch (Exception exception) when (exception is XmlException or IOException or UnauthorizedAccessException)
        {
            throw new BookLoadException($"Не удалось прочитать FB2-файл: {exception.Message}", exception);
        }

        XElement root = document.Root
            ?? throw new BookLoadException("FB2-файл пуст.");

        (string title, string author) = ReadDescription(root, path);
        var paragraphs = new List<BookParagraph>();

        foreach (XElement body in root.Elements().Where(element => element.Name.LocalName == "body"))
        {
            string? bodyName = body.Attribute("name")?.Value;
            if (string.Equals(bodyName, NotesBodyName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Collect(body, string.Empty, paragraphs);
        }

        if (paragraphs.Count == 0)
        {
            throw new BookLoadException("В FB2-файле не найден текст книги.");
        }

        return new Book(title, author, paragraphs);
    }

    private static void Collect(XElement element, string chapter, List<BookParagraph> paragraphs)
    {
        foreach (XElement child in element.Elements())
        {
            switch (child.Name.LocalName)
            {
                case "title":
                    string title = ReadTitle(child);
                    if (title.Length > 0)
                    {
                        chapter = title;
                    }

                    break;

                case "p":
                case "v":
                case "subtitle":
                case "text-author":
                    AddParagraph(child.Value, chapter, paragraphs);
                    break;

                case "binary":
                    break;

                default:
                    Collect(child, chapter, paragraphs);
                    break;
            }
        }
    }

    private static void AddParagraph(string value, string chapter, List<BookParagraph> paragraphs)
    {
        string text = CollapseWhitespace(value);
        if (text.Length > 0)
        {
            paragraphs.Add(new BookParagraph(text, chapter));
        }
    }

    private static string ReadTitle(XElement title)
    {
        string[] parts = title.Elements()
            .Select(element => CollapseWhitespace(element.Value))
            .Where(part => part.Length > 0)
            .ToArray();

        return parts.Length > 0
            ? string.Join(' ', parts)
            : CollapseWhitespace(title.Value);
    }

    private static (string Title, string Author) ReadDescription(XElement root, string path)
    {
        XElement? description = root.Elements()
            .FirstOrDefault(element => element.Name.LocalName == "description");

        XElement? titleInfo = description?
            .Descendants()
            .FirstOrDefault(element => element.Name.LocalName == "title-info");

        string title = ReadChildText(titleInfo, "book-title")
            ?? Path.GetFileNameWithoutExtension(path);

        string author = ReadAuthors(titleInfo);
        return (title, author);
    }

    private static string ReadAuthors(XElement? titleInfo)
    {
        if (titleInfo is null)
        {
            return string.Empty;
        }

        var authors = new List<string>();

        foreach (XElement author in titleInfo.Elements().Where(element => element.Name.LocalName == "author"))
        {
            string[] parts =
            {
                ReadChildText(author, "first-name") ?? string.Empty,
                ReadChildText(author, "middle-name") ?? string.Empty,
                ReadChildText(author, "last-name") ?? string.Empty
            };

            string name = string.Join(' ', parts.Where(part => part.Length > 0)).Trim();
            if (name.Length == 0)
            {
                name = ReadChildText(author, "nickname") ?? string.Empty;
            }

            if (name.Length > 0)
            {
                authors.Add(name);
            }
        }

        return string.Join(", ", authors);
    }

    private static string? ReadChildText(XElement? parent, string childName)
    {
        string? value = parent?
            .Elements()
            .FirstOrDefault(element => element.Name.LocalName == childName)
            ?.Value;

        return string.IsNullOrWhiteSpace(value) ? null : CollapseWhitespace(value);
    }

    private static string CollapseWhitespace(string value)
    {
        var builder = new StringBuilder(value.Length);
        bool pendingSpace = false;

        foreach (char symbol in value)
        {
            if (char.IsWhiteSpace(symbol))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(symbol);
        }

        return builder.ToString().Trim();
    }
}
