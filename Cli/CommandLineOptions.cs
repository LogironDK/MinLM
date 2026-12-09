using MinLM.Models;

namespace MinLM.Cli;

/// <summary>Параметры запуска, разобранные из аргументов командной строки.</summary>
public sealed record CommandLineOptions(
    string? BookPath,
    int? Seed,
    int AnswerLength,
    AnswerMode Mode,
    bool ShowHelp)
{
    public static bool TryParse(
        string[] args,
        out CommandLineOptions options,
        out string? error)
    {
        string? bookPath = null;
        int? seed = null;
        int answerLength = 3;
        AnswerMode mode = AnswerMode.Generated;
        bool showHelp = false;
        error = null;

        for (int index = 0; index < args.Length; index++)
        {
            string argument = args[index];

            switch (argument)
            {
                case "-h":
                case "--help":
                    showHelp = true;
                    break;

                case "-b":
                case "--book":
                    if (!TryReadValue(args, ref index, argument, out bookPath, out error))
                    {
                        options = Default();
                        return false;
                    }

                    break;

                case "-s":
                case "--seed":
                    if (!TryReadValue(args, ref index, argument, out string? seedValue, out error) ||
                        !int.TryParse(seedValue, out int parsedSeed))
                    {
                        error ??= "Зерно случайности должно быть целым числом.";
                        options = Default();
                        return false;
                    }

                    seed = parsedSeed;
                    break;

                case "-l":
                case "--length":
                    if (!TryReadValue(args, ref index, argument, out string? lengthValue, out error) ||
                        !int.TryParse(lengthValue, out int parsedLength) ||
                        parsedLength is < 1 or > 6)
                    {
                        error ??= "Длина ответа должна быть числом от 1 до 6.";
                        options = Default();
                        return false;
                    }

                    answerLength = parsedLength;
                    break;

                case "--mode":
                    if (!TryReadValue(args, ref index, argument, out string? modeValue, out error) ||
                        !TryParseMode(modeValue, out mode))
                    {
                        error ??= "Режим должен быть generated, chain или quotes.";
                        options = Default();
                        return false;
                    }

                    break;

                default:
                    if (argument.StartsWith('-'))
                    {
                        error = $"Неизвестный параметр: {argument}";
                        options = Default();
                        return false;
                    }

                    if (bookPath is not null)
                    {
                        error = "Можно указать только один файл книги.";
                        options = Default();
                        return false;
                    }

                    bookPath = argument;
                    break;
            }
        }

        options = new CommandLineOptions(bookPath, seed, answerLength, mode, showHelp);
        return true;
    }

    public static bool TryParseMode(string? value, out AnswerMode mode)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case "generated":
            case "generate":
            case "gen":
            case "markov":
            case "генерация":
            case "текст":
                mode = AnswerMode.Generated;
                return true;

            case "chain":
            case "sentences":
            case "предложения":
            case "цепочка":
                mode = AnswerMode.Chain;
                return true;

            case "quotes":
            case "quote":
            case "цитаты":
            case "цитата":
                mode = AnswerMode.Quotes;
                return true;

            default:
                mode = AnswerMode.Generated;
                return false;
        }
    }

    private static bool TryReadValue(
        string[] args,
        ref int index,
        string option,
        out string? value,
        out string? error)
    {
        if (index + 1 >= args.Length)
        {
            value = null;
            error = $"После {option} нужно указать значение.";
            return false;
        }

        index++;
        value = args[index];
        error = null;
        return true;
    }

    private static CommandLineOptions Default() =>
        new(null, null, 3, AnswerMode.Generated, false);
}
