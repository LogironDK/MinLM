using MinLM.Core;
using MinLM.Models;

namespace MinLM.Cli;

/// <summary>Запуск приложения: аргументы, загрузка книги, обучение и диалог.</summary>
public static class ChatApplication
{
    public static int Run(string[] args)
    {
        ConsoleUi.Configure();

        if (!CommandLineOptions.TryParse(args, out CommandLineOptions options, out string? error))
        {
            ConsoleUi.WriteError(error ?? "Не удалось разобрать аргументы.");
            Console.WriteLine();
            ConsoleUi.WriteUsage();
            return 1;
        }

        if (options.ShowHelp)
        {
            ConsoleUi.WriteUsage();
            return 0;
        }

        string? bookPath = ResolveBookPath(options.BookPath);
        if (bookPath is null)
        {
            return 0;
        }

        try
        {
            ConsoleUi.WriteInfo($"Читаю книгу: {bookPath}");
            Book book = BookLoader.Load(bookPath);

            ConsoleUi.WriteInfo(
                $"Абзацев: {book.Paragraphs.Count:N0}. Строю индекс и цепь Маркова...");

            int seed = options.Seed ?? Environment.TickCount;
            ChatBot bot = ChatBot.Learn(book, seed, options.AnswerLength);

            Console.WriteLine();
            ConsoleUi.WriteBanner(bot, bot.CurrentSeed);

            new ChatSession(bot, options.Mode).Run();
            return 0;
        }
        catch (BookLoadException exception)
        {
            ConsoleUi.WriteError(exception.Message);
            return 1;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ConsoleUi.WriteError($"Ошибка доступа к файлу: {exception.Message}");
            return 1;
        }
        catch (Exception exception)
        {
            ConsoleUi.WriteError($"Непредвиденная ошибка: {exception.Message}");
            return 1;
        }
    }

    private static string? ResolveBookPath(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            return MakeFullPath(explicitPath);
        }

        IReadOnlyList<string> found = FindBooksInCurrentDirectory();

        if (found.Count == 1)
        {
            ConsoleUi.WriteInfo($"Найдена книга: {Path.GetFileName(found[0])}");
            return found[0];
        }

        if (found.Count > 1)
        {
            ConsoleUi.WriteInfo($"В текущей папке найдено книг: {found.Count}.");
            ConsoleUi.WriteInfo("Укажите нужную (например: " + Path.GetFileName(found[0]) + ").");
        }

        return AskForPath();
    }

    private static IReadOnlyList<string> FindBooksInCurrentDirectory()
    {
        try
        {
            string directory = Environment.CurrentDirectory;

            return Directory.GetFiles(directory, "*.fb2", SearchOption.TopDirectoryOnly)
                .Concat(Directory.GetFiles(directory, "*.txt", SearchOption.TopDirectoryOnly))
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Array.Empty<string>();
        }
    }

    private static string? AskForPath()
    {
        ConsoleUi.WriteInfo("Укажите путь к книге (.fb2 или .txt). Пустая строка — выход:");

        while (true)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.Write("Книга: ");
            Console.ResetColor();

            string? input = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(input))
            {
                return null;
            }

            string candidate = input.Trim().Trim('"');
            string fullPath;

            try
            {
                fullPath = Path.GetFullPath(candidate);
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                ConsoleUi.WriteError("Некорректный путь. Попробуйте ещё раз.");
                continue;
            }

            if (File.Exists(fullPath))
            {
                return fullPath;
            }

            ConsoleUi.WriteError($"Файл не найден: {fullPath}");
        }
    }

    private static string MakeFullPath(string path)
    {
        string candidate = path.Trim().Trim('"');

        try
        {
            return Path.GetFullPath(candidate);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            return candidate;
        }
    }
}
