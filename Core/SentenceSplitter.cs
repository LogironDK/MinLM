namespace MinLM.Core;

/// <summary>
/// Делит абзац на предложения, учитывая сокращения, инициалы, десятичные числа
/// и закрывающие кавычки после точки.
/// </summary>
public static class SentenceSplitter
{
    private static readonly HashSet<string> Abbreviations = new(StringComparer.Ordinal)
    {
        "г", "гг", "в", "вв", "т", "тт", "п", "пп", "стр", "с", "см", "ср", "напр",
        "др", "пр", "проф", "акад", "им", "ул", "д", "кв", "рис", "гл", "ч", "кн",
        "изд", "ред", "пер", "рус", "англ", "нем", "фр", "лат", "тыс", "млн", "млрд",
        "руб", "коп", "н", "э", "т.е", "т.д", "т.п", "т.к", "etc", "e.g", "i.e",
        "mr", "mrs", "ms", "dr", "prof", "st", "vs", "no", "fig", "pp"
    };

    public static IReadOnlyList<string> Split(string text)
    {
        var sentences = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return sentences;
        }

        int start = 0;

        for (int i = 0; i < text.Length; i++)
        {
            if (!IsTerminator(text[i]))
            {
                continue;
            }

            int end = i + 1;
            while (end < text.Length && (IsTerminator(text[end]) || IsClosingMark(text[end])))
            {
                end++;
            }

            // Точка внутри числа или адреса: 3.14, example.com
            if (end < text.Length && !char.IsWhiteSpace(text[end]))
            {
                i = end - 1;
                continue;
            }

            int next = end;
            while (next < text.Length && char.IsWhiteSpace(text[next]))
            {
                next++;
            }

            if (next >= text.Length)
            {
                AddSentence(sentences, text, start, end);
                start = text.Length;
                break;
            }

            if (!LooksLikeSentenceStart(text[next]))
            {
                i = end - 1;
                continue;
            }

            if (IsAbbreviationOrInitial(text, i))
            {
                i = end - 1;
                continue;
            }

            AddSentence(sentences, text, start, end);
            start = next;
            i = next - 1;
        }

        AddSentence(sentences, text, start, text.Length);
        return sentences;
    }

    private static void AddSentence(List<string> sentences, string text, int start, int end)
    {
        if (end <= start)
        {
            return;
        }

        string sentence = text[start..end].Trim();
        if (sentence.Length > 0)
        {
            sentences.Add(sentence);
        }
    }

    private static bool LooksLikeSentenceStart(char symbol) =>
        char.IsUpper(symbol) || char.IsDigit(symbol) ||
        symbol is '«' or '„' or '"' or '\'' or '(' or '…';

    private static bool IsTerminator(char symbol) =>
        symbol is '.' or '!' or '?' or '…';

    private static bool IsClosingMark(char symbol) =>
        symbol is '"' or '\'' or '»' or '”' or ')' or ']' or '}' or '’';

    private static bool IsAbbreviationOrInitial(string text, int terminatorIndex)
    {
        int end = terminatorIndex - 1;
        while (end >= 0 && char.IsWhiteSpace(text[end]))
        {
            end--;
        }

        int begin = end;
        while (begin >= 0 && (char.IsLetterOrDigit(text[begin]) || text[begin] == '.'))
        {
            begin--;
        }

        string raw = text[(begin + 1)..(end + 1)].Trim('.');
        if (raw.Length == 0)
        {
            return false;
        }

        if (raw.Length == 1 && char.IsUpper(raw[0]))
        {
            return true;
        }

        string lower = raw.ToLowerInvariant().Replace('ё', 'е');
        return Abbreviations.Contains(lower);
    }
}
