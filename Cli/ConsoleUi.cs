using System.Text;
using MinLM.Core;
using MinLM.Models;

namespace MinLM.Cli;

/// <summary>Всё, что связано с оформлением консольного диалога.</summary>
public static class ConsoleUi
{
    private const string Indent = "     ";

    public static void Configure()
    {
        try
        {
            Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

            if (Console.IsInputRedirected)
            {
                Console.InputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            }
        }
        catch (IOException)
        {
            // Перенаправленный вывод может не поддерживать смену кодировки.
        }
    }

    public static void WriteBanner(ChatBot bot, int seed)
    {
        LearningStats stats = bot.GetStats();

        WriteTitle("MinLM — чат-бот по книге");
        WriteInfo($"Книга: «{bot.Book.Title}» — {bot.Book.Author}");
        WriteInfo(
            $"Предложений: {stats.SentenceCount:N0} · слов: {stats.TokenCount:N0} · " +
            $"переходов: {stats.ChainEdgeCount:N0} (словесных: {stats.WordTransitionCount:N0})");
        WriteInfo($"Зерно случайности: {seed}. Команды — /help, выход — /quit.");
        Console.WriteLine();
    }

    public static void WriteUsage()
    {
        WriteTitle("MinLM — чат-бот по книге в формате FB2");
        Console.WriteLine();
        Console.WriteLine("Использование:");
        Console.WriteLine("  dotnet run -- [путь-к-книге.fb2] [--seed N] [--length N] [--mode generated|chain|quotes]");
        Console.WriteLine();
        Console.WriteLine("Параметры:");
        Console.WriteLine("  -b, --book <путь>      книга в формате .fb2 (поддерживается и .txt)");
        Console.WriteLine("  -s, --seed <число>     зерно случайности для цепей Маркова");
        Console.WriteLine("  -l, --length <1..6>    сколько предложений в ответе (по умолчанию 3)");
        Console.WriteLine("      --mode <режим>     generated — новый текст по словам книги,");
        Console.WriteLine("                         chain — цитаты в порядке цепи, quotes — только цитаты");
        Console.WriteLine("  -h, --help             показать эту справку");
        Console.WriteLine();
        Console.WriteLine("Команды в чате: /help, /about, /stats, /random, /mode, /length,");
        Console.WriteLine("                /seed, /find, /clear, /quit.");
    }

    public static void WriteHelp()
    {
        WriteTitle("Команды");
        Console.WriteLine("  /help              — эта справка");
        Console.WriteLine("  /about             — информация о книге");
        Console.WriteLine("  /stats             — статистика обучения");
        Console.WriteLine("  /random [1..6]     — случайный фрагмент в текущем режиме");
        Console.WriteLine("  /length [1..6]     — длина ответа в предложениях");
        Console.WriteLine("  /seed [число]      — показать или задать зерно случайности");
        Console.WriteLine("  /mode [generated|chain|quotes] — режим ответа");
        Console.WriteLine("  /find <запрос>     — найти предложения в книге");
        Console.WriteLine("  /clear             — очистить экран");
        Console.WriteLine("  /quit              — выйти");
        Console.WriteLine();
    }

    public static void WriteAnswer(ChatAnswer answer, AnswerMode mode)
    {
        if (answer.GeneratedText is not null)
        {
            WriteLabel("Бот: ");
            WriteWrapped(answer.GeneratedText);

            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine(
                $"{Indent}↳ цепь Маркова {WordMarkovChain.Order}-го порядка · слова и обороты из книги");
            Console.ResetColor();
            Console.WriteLine();
            return;
        }

        if (!answer.HasSentences)
        {
            WriteNotice(answer.Notice ?? "Не удалось подобрать цитату.");
            return;
        }

        WriteLabel("Бот: ");
        WriteWrapped($"«{answer.Text}»");

        string chapters = string.Join(
            " · ",
            answer.Sentences
                .Select(sentence => sentence.ChapterTitle)
                .Distinct(StringComparer.Ordinal));

        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"{Indent}↳ {chapters}");

        if (mode == AnswerMode.Chain && answer.ChainPath.Count > 1)
        {
            string path = string.Join(" → ", answer.ChainPath.Select(id => $"#{id}"));
            Console.WriteLine($"{Indent}цепь Маркова: {path}");
        }

        Console.ResetColor();
        Console.WriteLine();
    }

    public static void WriteSearchResults(
        IReadOnlyList<SearchHit> hits,
        ChatBot bot)
    {
        if (hits.Count == 0)
        {
            WriteNotice("Совпадений в книге не найдено.");
            return;
        }

        WriteTitle($"Найдено: {hits.Count}");
        Console.WriteLine();

        for (int index = 0; index < hits.Count; index++)
        {
            SearchHit hit = hits[index];
            Sentence sentence = bot.Sentences[hit.SentenceId];

            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.Write($"  {index + 1}. [{hit.Score:F2}] ");
            Console.ResetColor();
            Console.WriteLine($"«{sentence.Text}»");

            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine($"     {sentence.ChapterTitle}");
            Console.ResetColor();
        }

        Console.WriteLine();
    }

    public static void WriteStats(ChatBot bot)
    {
        LearningStats stats = bot.GetStats();
        int chapterCount = bot.Sentences
            .Select(sentence => sentence.ChapterTitle)
            .Distinct(StringComparer.Ordinal)
            .Count();

        WriteTitle("Статистика обучения");
        Console.WriteLine($"  Книга:        «{bot.Book.Title}»");
        Console.WriteLine($"  Автор:        {bot.Book.Author}");
        Console.WriteLine($"  Абзацев:      {stats.ParagraphCount:N0}");
        Console.WriteLine($"  Глав:         {chapterCount:N0}");
        Console.WriteLine($"  Предложений:  {stats.SentenceCount:N0}");
        Console.WriteLine($"  Слов:         {stats.TokenCount:N0}");
        Console.WriteLine($"  Основ слов:   {stats.UniqueTermCount:N0}");
        Console.WriteLine($"  Переходов цепи предложений: {stats.ChainEdgeCount:N0}");
        Console.WriteLine($"  Макс. ветвление: {stats.MaxChainDegree}");
        Console.WriteLine($"  Состояний словесной цепи:   {stats.WordStateCount:N0}");
        Console.WriteLine($"  Переходов словесной цепи:   {stats.WordTransitionCount:N0}");
        Console.WriteLine();
    }

    public static void WriteAbout(ChatBot bot, AnswerMode mode)
    {
        string modeName = mode switch
        {
            AnswerMode.Generated => "generated (новый текст по цепочке слов)",
            AnswerMode.Chain => "chain (цитаты в порядке цепи Маркова)",
            _ => "quotes (только цитаты)"
        };

        WriteTitle($"«{bot.Book.Title}»");
        Console.WriteLine($"  Автор: {bot.Book.Author}");
        Console.WriteLine($"  Предложений в памяти: {bot.Sentences.Count:N0}");
        Console.WriteLine($"  Режим: {modeName}, {bot.AnswerLength} предл. в ответе");
        Console.WriteLine();
    }

    public static void WriteUserPrompt()
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.Write("Вы: ");
        Console.ResetColor();
    }

    public static void WriteInfo(string message)
    {
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine(message);
        Console.ResetColor();
    }

    public static void WriteNotice(string message)
    {
        Console.ForegroundColor = ConsoleColor.DarkYellow;
        Console.WriteLine($"Бот: {message}");
        Console.ResetColor();
        Console.WriteLine();
    }

    public static void WriteError(string message)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine(message);
        Console.ResetColor();
    }

    public static void WriteTitle(string title)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine(title);
        Console.ResetColor();
    }

    private static void WriteLabel(string label)
    {
        Console.ForegroundColor = ConsoleColor.Green;
        Console.Write(label);
        Console.ResetColor();
    }

    private static void WriteWrapped(string text)
    {
        int width = GetWidth() - Indent.Length;
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var line = new StringBuilder();

        foreach (string word in words)
        {
            if (line.Length > 0 && line.Length + 1 + word.Length > width)
            {
                Console.WriteLine(line.ToString());
                Console.Write(Indent);
                line.Clear();
            }

            if (line.Length > 0)
            {
                line.Append(' ');
            }

            line.Append(word);
        }

        if (line.Length > 0)
        {
            Console.WriteLine(line.ToString());
        }

        Console.ResetColor();
    }

    private static int GetWidth()
    {
        try
        {
            if (!Console.IsOutputRedirected)
            {
                return Math.Clamp(Console.WindowWidth, 50, 110);
            }
        }
        catch (IOException)
        {
            // Оставляем ширину по умолчанию.
        }

        return 100;
    }
}
