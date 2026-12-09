using MinLM.Core;
using MinLM.Models;

namespace MinLM.Cli;

/// <summary>Интерактивный диалог: вопросы, команды и вывод ответов.</summary>
public sealed class ChatSession
{
    private readonly ChatBot _bot;
    private AnswerMode _mode;
    private bool _running = true;

    public ChatSession(ChatBot bot, AnswerMode mode)
    {
        _bot = bot;
        _mode = mode;
    }

    public void Run()
    {
        while (_running)
        {
            ConsoleUi.WriteUserPrompt();

            string? input;
            try
            {
                input = Console.ReadLine();
            }
            catch (IOException)
            {
                break;
            }

            if (input is null)
            {
                Console.WriteLine();
                break;
            }

            input = input.Trim();
            if (input.Length == 0)
            {
                continue;
            }

            if (input[0] == '/')
            {
                if (!ExecuteCommand(input))
                {
                    break;
                }

                continue;
            }

            Ask(input);
        }
    }

    private void Ask(string question)
    {
        try
        {
            ChatAnswer answer = _bot.Ask(question, _mode);
            ConsoleUi.WriteAnswer(answer, _mode);
        }
        catch (Exception exception)
        {
            ConsoleUi.WriteError($"Ошибка при построении ответа: {exception.Message}");
        }
    }

    /// <summary>Возвращает false, если пора завершать работу.</summary>
    private bool ExecuteCommand(string input)
    {
        int separator = input.IndexOf(' ');
        string command = (separator < 0 ? input : input[..separator]).ToLowerInvariant();
        string argument = separator < 0 ? string.Empty : input[(separator + 1)..].Trim();

        switch (command)
        {
            case "/help":
            case "/?":
                ConsoleUi.WriteHelp();
                return true;

            case "/about":
                ConsoleUi.WriteAbout(_bot, _mode);
                return true;

            case "/stats":
                ConsoleUi.WriteStats(_bot);
                return true;

            case "/random":
                RandomPassage(argument);
                return true;

            case "/length":
                SetLength(argument);
                return true;

            case "/seed":
                SetSeed(argument);
                return true;

            case "/mode":
                SetMode(argument);
                return true;

            case "/find":
                Find(argument);
                return true;

            case "/clear":
                Clear();
                return true;

            case "/quit":
            case "/exit":
            case "/q":
                return false;

            default:
                ConsoleUi.WriteError($"Неизвестная команда: {command}. Справка — /help.");
                return true;
        }
    }

    private void RandomPassage(string argument)
    {
        int length = _bot.AnswerLength;

        if (argument.Length > 0 &&
            (!int.TryParse(argument, out length) || length is < 1 or > 6))
        {
            ConsoleUi.WriteError("Укажите длину от 1 до 6, например: /random 4");
            return;
        }

        ChatAnswer answer = _bot.RandomPassage(length, _mode);
        ConsoleUi.WriteAnswer(answer, _mode);
    }

    private void SetLength(string argument)
    {
        if (argument.Length == 0)
        {
            ConsoleUi.WriteInfo($"Длина ответа: {_bot.AnswerLength} предл.");
            return;
        }

        if (!int.TryParse(argument, out int length) || length is < 1 or > 6)
        {
            ConsoleUi.WriteError("Длина ответа должна быть от 1 до 6.");
            return;
        }

        _bot.AnswerLength = length;
        ConsoleUi.WriteInfo($"Длина ответа: {_bot.AnswerLength} предл.");
    }

    private void SetSeed(string argument)
    {
        if (argument.Length == 0)
        {
            ConsoleUi.WriteInfo($"Текущее зерно: {_bot.CurrentSeed}");
            return;
        }

        if (!int.TryParse(argument, out int seed))
        {
            ConsoleUi.WriteError("Зерно должно быть целым числом.");
            return;
        }

        _bot.Reseed(seed);
        ConsoleUi.WriteInfo($"Новое зерно: {_bot.CurrentSeed}");
    }

    private void SetMode(string argument)
    {
        if (argument.Length == 0)
        {
            ConsoleUi.WriteInfo($"Текущий режим: {DescribeMode(_mode)}");
            return;
        }

        if (!CommandLineOptions.TryParseMode(argument, out AnswerMode mode))
        {
            ConsoleUi.WriteError("Режим должен быть generated, chain или quotes.");
            return;
        }

        _mode = mode;
        ConsoleUi.WriteInfo($"Режим: {DescribeMode(_mode)}");
    }

    private void Find(string argument)
    {
        if (argument.Length == 0)
        {
            ConsoleUi.WriteError("Укажите запрос: /find маяк");
            return;
        }

        IReadOnlyList<SearchHit> hits = _bot.Index.Search(argument, 5);
        ConsoleUi.WriteSearchResults(hits, _bot);
    }

    private static void Clear()
    {
        try
        {
            Console.Clear();
        }
        catch (IOException)
        {
            // Если вывод перенаправлен, очищать нечего.
        }
    }

    private static string DescribeMode(AnswerMode mode) => mode switch
    {
        AnswerMode.Generated => "generated (новый текст по цепочке слов)",
        AnswerMode.Chain => "chain (цитаты в порядке цепи Маркова)",
        _ => "quotes (только цитаты)"
    };
}
