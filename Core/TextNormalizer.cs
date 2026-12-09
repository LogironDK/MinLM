using System.Text;

namespace MinLM.Core;

/// <summary>
/// Приводит слова к виду, пригодному для поиска: нижний регистр, замена ё → е,
/// удаление стоп-слов и лёгкое усечение русских окончаний.
/// </summary>
public static class TextNormalizer
{
    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        // Союзы, предлоги, частицы
        "и", "а", "но", "да", "нет", "не", "ни", "же", "ли", "бы", "ведь", "вот", "вон",
        "уж", "уже", "еще", "в", "во", "на", "с", "со", "к", "ко", "по", "о", "об", "обо",
        "от", "ото", "до", "из", "изо", "за", "под", "подо", "над", "надо", "при", "про",
        "без", "безо", "для", "через", "между", "перед", "передо", "около", "после", "у",
        "возле", "кроме", "ради", "сквозь", "согласно", "благодаря", "или", "либо", "нежели",

        // Местоимения
        "я", "ты", "он", "она", "оно", "мы", "вы", "они", "меня", "тебя", "его", "ее",
        "нас", "вас", "их", "мне", "тебе", "ему", "ей", "нам", "вам", "им", "мной",
        "тобой", "нами", "вами", "себя", "себе", "собой", "мой", "моя", "мое", "мои",
        "твой", "твоя", "твое", "твои", "наш", "наша", "наше", "наши", "ваш", "ваша",
        "ваше", "ваши", "свой", "своя", "свое", "свои", "это", "этот", "эта", "эти",
        "тот", "та", "то", "те", "такой", "такая", "такое", "такие", "таков", "который",
        "которая", "которое", "которые", "чей", "чья", "чье", "чьи", "весь", "вся",
        "все", "всех", "всем", "всю", "всей", "сам", "сама", "само", "сами", "самый",
        "самая", "самое", "самые",

        // Вопросительные слова
        "кто", "что", "какой", "какая", "какое", "какие", "где", "когда", "куда",
        "откуда", "почему", "зачем", "как", "сколько", "насколько", "чем", "кем",
        "кому", "чему",

        // Глаголы-связки и модальные слова
        "быть", "был", "была", "было", "были", "буду", "будешь", "будет", "будем",
        "будете", "будут", "есть", "является", "являются", "может", "могут", "можешь",
        "могу", "можем", "можете", "мочь", "должен", "должна", "должно", "должны",
        "можно", "нельзя", "нужно", "надо", "следует",

        // Наречия и служебные обороты
        "так", "тоже", "также", "только", "даже", "именно", "теперь", "тогда", "всегда",
        "никогда", "иногда", "часто", "снова", "опять", "сначала", "потом", "наконец",
        "вдруг", "почти", "совсем", "очень", "слишком", "более", "менее", "наиболее",
        "там", "тут", "здесь", "туда", "сюда", "оттуда", "отсюда", "потому", "поэтому",
        "оттого", "зато", "чтобы", "чтоб", "если", "хотя", "пока", "поскольку", "нибудь",

        // Вежливые и командные слова
        "пожалуйста", "спасибо", "привет", "здравствуй", "здравствуйте", "пока",
        "расскажи", "расскажите", "скажи", "скажите", "объясни", "объясните", "ответь",
        "ответьте", "найди", "найдите", "покажи", "покажите", "дай", "дайте",
        "подскажи", "подскажите", "что-то", "кто-то", "где-то", "когда-то",
        "почему-то", "как-то", "что-нибудь", "кто-нибудь",

        // Английские служебные слова
        "the", "a", "an", "and", "or", "but", "is", "are", "was", "were", "be", "been",
        "being", "to", "of", "in", "on", "at", "for", "with", "by", "from", "as", "that",
        "this", "these", "those", "it", "its", "he", "she", "they", "we", "you", "i",
        "me", "him", "her", "them", "us", "my", "your", "his", "their", "our", "not",
        "no", "do", "does", "did", "have", "has", "had", "will", "would", "can", "could",
        "should", "may", "might", "must", "what", "who", "whom", "whose", "which", "when",
        "where", "why", "how", "there", "here", "if", "then", "than", "so", "too", "very",
        "just", "about", "into", "over", "after", "before", "again", "once", "all", "any",
        "both", "each", "few", "more", "most", "other", "some", "such", "only", "own",
        "same", "up", "down", "out", "off", "above", "below", "between", "through",
        "during", "without", "within", "etc"
    };

    private static readonly string[] Suffixes = new[]
    {
        "иями", "ями", "ами", "ого", "его", "ому", "ему", "ыми", "ими", "ием", "иях", "иям",
        "ской", "ская", "ское", "ские", "ских", "ским", "скими", "скую", "ского", "скому",
        "ться", "тся", "ется", "ются", "атся", "ятся", "ешь", "ете", "ишь", "ите", "ует",
        "уют", "ает", "ают", "яет", "яют", "ова", "ево", "ией",
        "ов", "ев", "ей", "ой", "ый", "ий", "ая", "яя", "ое", "ее", "ые", "ие",
        "ах", "ях", "ам", "ям", "ом", "ем", "ую", "юю", "ия", "ию", "ии", "ья", "ье",
        "ьи", "ью", "а", "я", "о", "е", "ы", "и", "у", "ю", "ь", "й"
    }.OrderByDescending(suffix => suffix.Length).ToArray();

    /// <summary>Слова в нижнем регистре, ё заменена на е.</summary>
    public static IReadOnlyList<string> EnumerateWords(string text)
    {
        var words = new List<string>();
        var current = new StringBuilder();

        foreach (char symbol in text)
        {
            if (char.IsLetterOrDigit(symbol))
            {
                char lower = char.ToLowerInvariant(symbol);
                current.Append(lower == 'ё' ? 'е' : lower);
            }
            else if (current.Length > 0)
            {
                words.Add(current.ToString());
                current.Clear();
            }
        }

        if (current.Length > 0)
        {
            words.Add(current.ToString());
        }

        return words;
    }

    /// <summary>Нормализованные слова без стоп-слов, усечённые до основы.</summary>
    public static IReadOnlyList<string> TokenizeContent(string text)
    {
        var tokens = new List<string>();

        foreach (string word in EnumerateWords(text))
        {
            if (word.Length < 2 || StopWords.Contains(word))
            {
                continue;
            }

            string stem = Stem(word);
            if (stem.Length >= 2)
            {
                tokens.Add(stem);
            }
        }

        return tokens;
    }

    /// <summary>Уникальные основы запроса.</summary>
    public static IReadOnlyList<string> TokenizeQuery(string text) =>
        TokenizeContent(text).Distinct(StringComparer.Ordinal).ToArray();

    /// <summary>Текст без пунктуации — для поиска точной фразы.</summary>
    public static string NormalizeForSearch(string text) =>
        string.Join(' ', EnumerateWords(text));

    private static string Stem(string word)
    {
        if (word.Any(char.IsDigit))
        {
            return word;
        }

        foreach (string suffix in Suffixes)
        {
            if (word.Length - suffix.Length < 3)
            {
                continue;
            }

            if (word.EndsWith(suffix, StringComparison.Ordinal))
            {
                return word[..^suffix.Length];
            }
        }

        return word;
    }
}
