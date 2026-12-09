using MinLM.Models;

namespace MinLM.Core;

/// <summary>
/// Словесная цепь Маркова второго порядка. Состояние — два последних токена,
/// переход — следующий токен, встреченный в книге. Текст собирается из слов
/// и пунктуации книги, поэтому он похож на оригинал, но не повторяет его дословно.
/// </summary>
public sealed class WordMarkovChain
{
    public const int Order = 2;
    public const int DefaultMaxTokens = 26;
    private const double BackoffChance = 0.35;

    private const string StartToken = "<s>";
    private const string EndToken = "<e>";

    private static readonly HashSet<string> BackoffWords = new(StringComparer.Ordinal)
    {
        "и", "а", "но", "что", "чтобы", "когда", "если", "хотя", "пока", "как",
        "или", "где", "куда", "потому", "поэтому", "затем", "потом", "—", "–"
    };

    private readonly Dictionary<(string First, string Second), List<string>> _transitions;
    private readonly Dictionary<string, List<string>> _backoff;

    private WordMarkovChain(
        Dictionary<(string First, string Second), List<string>> transitions,
        Dictionary<string, List<string>> backoff,
        int transitionCount)
    {
        _transitions = transitions;
        _backoff = backoff;
        TransitionCount = transitionCount;
    }

    /// <summary>Количество различных состояний цепи.</summary>
    public int StateCount => _transitions.Count;

    /// <summary>Количество наблюдённых переходов.</summary>
    public int TransitionCount { get; }

    public static WordMarkovChain Build(IReadOnlyList<Sentence> sentences)
    {
        var transitions = new Dictionary<(string First, string Second), List<string>>();
        var backoff = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        int transitionCount = 0;

        foreach (Sentence sentence in sentences)
        {
            IReadOnlyList<string> tokens = WordTokenizer.Tokenize(sentence.Text);
            if (tokens.Count == 0)
            {
                continue;
            }

            var sequence = new List<string>(tokens.Count + 3)
            {
                StartToken,
                StartToken
            };

            sequence.AddRange(tokens);
            sequence.Add(EndToken);

            for (int index = 0; index <= sequence.Count - 3; index++)
            {
                var state = (sequence[index], sequence[index + 1]);

                if (!transitions.TryGetValue(state, out List<string>? nextTokens))
                {
                    nextTokens = new List<string>();
                    transitions[state] = nextTokens;
                }

                nextTokens.Add(sequence[index + 2]);
                transitionCount++;

                // Резервная цепь первого порядка: используется для разнообразия.
                if (sequence[index + 1] != StartToken &&
                    sequence[index + 2] != EndToken &&
                    sequence[index + 2] != StartToken)
                {
                    if (!backoff.TryGetValue(sequence[index + 1], out List<string>? alternatives))
                    {
                        alternatives = new List<string>();
                        backoff[sequence[index + 1]] = alternatives;
                    }

                    alternatives.Add(sequence[index + 2]);
                }
            }
        }

        return new WordMarkovChain(transitions, backoff, transitionCount);
    }

    public bool TryCreateSeed(
        IReadOnlyList<string> tokens,
        int index,
        out (string First, string Second) seed)
    {
        if (index >= 0 && index + 1 < tokens.Count)
        {
            var candidate = (tokens[index], tokens[index + 1]);

            if (_transitions.ContainsKey(candidate))
            {
                seed = candidate;
                return true;
            }
        }

        seed = default;
        return false;
    }

    /// <summary>
    /// Генерирует одно предложение. Если передан seed, генерация начинается
    /// с указанной пары токенов, иначе — с начала случайного предложения.
    /// </summary>
    public string GenerateSentence(
        Random random,
        (string First, string Second)? seed = null,
        int maxTokens = DefaultMaxTokens)
    {
        var state = seed.HasValue && _transitions.ContainsKey(seed.Value)
            ? seed.Value
            : (StartToken, StartToken);

        var tokens = new List<string>();

        // Если стартовая пара взята из книги, показываем её в начале ответа.
        if (seed.HasValue &&
            seed.Value.First != StartToken &&
            seed.Value.Second != StartToken)
        {
            tokens.Add(seed.Value.First);
            tokens.Add(seed.Value.Second);
        }

        for (int step = 0; step < maxTokens; step++)
        {
            List<string>? candidates = null;

            if (state.Item2 != StartToken &&
                CanUseBackoff(state.Item2) &&
                random.NextDouble() < BackoffChance)
            {
                _backoff.TryGetValue(state.Item2, out candidates);
            }

            if (candidates is null || candidates.Count == 0)
            {
                _transitions.TryGetValue(state, out candidates);
            }

            if (candidates is null || candidates.Count == 0)
            {
                _backoff.TryGetValue(state.Item2, out candidates);
            }

            if (candidates is null || candidates.Count == 0)
            {
                break;
            }

            string next = candidates[random.Next(candidates.Count)];

            if (next == EndToken || next == StartToken)
            {
                break;
            }

            tokens.Add(next);
            state = (state.Item2, next);

            if (tokens.Count >= 4 && WordTokenizer.EndsSentence(next))
            {
                break;
            }
        }

        WordTokenizer.TrimLeadingPunctuation(tokens);

        if (tokens.Count == 0)
        {
            return string.Empty;
        }

        WordTokenizer.CapitalizeFirstLetter(tokens);
        WordTokenizer.EnsureTerminalPunctuation(tokens);

        return WordTokenizer.Detokenize(tokens);
    }

    private static bool CanUseBackoff(string token)
    {
        if (token.Length == 0)
        {
            return false;
        }

        char last = token[^1];
        if (last is ',' or ';' or ':' or '—' or '–')
        {
            return true;
        }

        return BackoffWords.Contains(token.ToLowerInvariant());
    }
}
