using MinLM.Models;

namespace MinLM.Core;

/// <summary>Выбирает парсер по расширению файла.</summary>
public static class BookLoader
{
    public static Book Load(string path)
    {
        if (!File.Exists(path))
        {
            throw new BookLoadException($"Файл не найден: {path}");
        }

        string extension = Path.GetExtension(path).ToLowerInvariant();
        return extension == ".fb2"
            ? Fb2Parser.Parse(path)
            : PlainTextParser.Parse(path);
    }
}
