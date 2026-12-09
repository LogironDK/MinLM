using System.Text;

namespace MinLM.Core;

/// <summary>
/// Делит текст на токены для словесной цепи Маркова.
/// Слово хранится вместе с хвостовой пунктуацией («маяка.», «утра,»),
/// поэтому при обратной сборке запятые и точки встают на свои места.
/// </summary>
public static class WordTokenizer
{
    private static readonly HashSet<char> OpeningMarks = new() { '«', '„', '“', '"', '\'', '(', '[', '{' };
    private static readonly HashSet<char> ClosingMarks = new() { '»', '”', '’', ')', ']', '}' };

    public static IReadOnlyList<string> Tokenize(string text)
    {
        var tokens = new List<string>();
        var word = new StringBuilder();

        for (int index = 0; index < text.Length; index++)
        {
            char symbol = text[index];

            if (char.IsLetterOrDigit(symbol))
            {
                word.Append(symbol);
                continue;
            }

            bool joinsWord =
                word.Length > 0 &&
                symbol is '\'' or '’' or '-' &&
                index + 1 < text.Length &&
                char.IsLetterOrDigit(text[index + 1]);

            if (joinsWord)
            {
                word.Append(symbol);
                continue;
            }

            FlushWord(tokens, word);

            if (char.IsWhiteSpace(symbol))
            {
                continue;
            }

            if (IsTrailingPunctuation(symbol) && tokens.Count > 0 && CanAttachTo(tokens[^1]))
            {
                tokens[^1] += symbol;
            }
            else
            {
                tokens.Add(symbol.ToString());
            }
        }

        FlushWord(tokens, word);
        return tokens;
    }

    public static string Detokenize(IReadOnlyList<string> tokens)
    {
        var builder = new StringBuilder();

        for (int index = 0; index < tokens.Count; index++)
        {
            string token = tokens[index];
            if (token.Length == 0)
            {
                continue;
            }

            bool addSpace =
                index > 0 &&
                !StartsWithClosingMark(token) &&
                !IsOpeningMark(tokens[index - 1]);

            if (addSpace && builder.Length > 0)
            {
                builder.Append(' ');
            }

            builder.Append(token);
        }

        return builder.ToString();
    }

    /// <summary>Заканчивается ли токен концом предложения.</summary>
    public static bool EndsSentence(string token)
    {
        int index = token.Length - 1;

        while (index >= 0 && ClosingMarks.Contains(token[index]))
        {
            index--;
        }

        if (index < 0)
        {
            return false;
        }

        if (token[index] is '!' or '?' or '…')
        {
            return true;
        }

        if (token[index] != '.')
        {
            return false;
        }

        // «т.», «д.», «г.» и инициалы не должны обрывать предложение.
        return token.Length > 2;
    }

    public static void CapitalizeFirstLetter(List<string> tokens)
    {
        for (int tokenIndex = 0; tokenIndex < tokens.Count; tokenIndex++)
        {
            string token = tokens[tokenIndex];

            for (int charIndex = 0; charIndex < token.Length; charIndex++)
            {
                if (!char.IsLetter(token[charIndex]))
                {
                    continue;
                }

                if (char.IsLower(token[charIndex]))
                {
                    tokens[tokenIndex] = token[..charIndex] +
                        char.ToUpperInvariant(token[charIndex]) +
                        token[(charIndex + 1)..];
                }

                return;
            }
        }
    }

    public static void TrimLeadingPunctuation(List<string> tokens)
    {
        while (tokens.Count > 0 && StartsWithClosingMark(tokens[0]))
        {
            tokens.RemoveAt(0);
        }
    }

    public static void EnsureTerminalPunctuation(List<string> tokens)
    {
        if (tokens.Count == 0)
        {
            return;
        }

        if (!EndsSentence(tokens[^1]))
        {
            tokens.Add(".");
        }
    }

    public static int CountWords(string text)
    {
        int count = 0;

        foreach (string word in TextNormalizer.EnumerateWords(text))
        {
            if (word.Length > 0)
            {
                count++;
            }
        }

        return count;
    }

    private static void FlushWord(List<string> tokens, StringBuilder word)
    {
        if (word.Length == 0)
        {
            return;
        }

        tokens.Add(word.ToString());
        word.Clear();
    }

    private static bool CanAttachTo(string token) =>
        token.Length > 0 &&
        (char.IsLetterOrDigit(token[^1]) ||
         IsTrailingPunctuation(token[^1]) ||
         ClosingMarks.Contains(token[^1]));

    private static bool IsTrailingPunctuation(char symbol) =>
        symbol is '.' or ',' or '!' or '?' or ';' or ':' or '…' or '»' or '”' or '’' or ')' or ']' or '}';

    private static bool StartsWithClosingMark(string token) =>
        token.Length > 0 && IsTrailingPunctuation(token[0]);

    private static bool IsOpeningMark(string token) =>
        token.Length == 1 && OpeningMarks.Contains(token[0]);
}
