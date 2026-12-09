using MinLM.Models;

namespace MinLM.Core;

/// <summary>
/// Собирает ответ одним из трёх способов:
/// генерация по словесной цепи Маркова, точные цитаты или настоящие
/// предложения книги, упорядоченные цепью Маркова.
/// </summary>
public sealed class AnswerGenerator
{
    private const int CandidateLimit = 40;
    private const int GeneratedAttempts = 12;
    private const int SentenceAttempts = 8;

    private readonly IReadOnlyList<Sentence> _sentences;
    private readonly SearchIndex _index;
    private readonly SentenceMarkovChain _chain;
    private readonly WordMarkovChain _wordChain;
    private readonly HashSet<string> _sourceTexts;
    private Random _random;
    private int _answerLength;

    public AnswerGenerator(
        IReadOnlyList<Sentence> sentences,
        SearchIndex index,
        SentenceMarkovChain chain,
        WordMarkovChain wordChain,
        int seed,
        int answerLength)
    {
        _sentences = sentences;
        _index = index;
        _chain = chain;
        _wordChain = wordChain;
        _sourceTexts = sentences
            .Select(sentence => sentence.NormalizedText)
            .ToHashSet(StringComparer.Ordinal);
        _random = new Random(seed);
        CurrentSeed = seed;
        AnswerLength = answerLength;
    }

    public int AnswerLength
    {
        get => _answerLength;
        set => _answerLength = Math.Clamp(value, 1, 6);
    }

    public int CurrentSeed { get; private set; }

    public void Reseed(int seed)
    {
        CurrentSeed = seed;
        _random = new Random(seed);
    }

    public ChatAnswer Generate(string question, AnswerMode mode)
    {
        IReadOnlyList<SearchHit> hits = _index.Search(question, CandidateLimit);

        return mode switch
        {
            AnswerMode.Quotes => hits.Count == 0
                ? ChatAnswer.Empty("В книге не нашлось предложений по этому запросу.")
                : BuildQuoteAnswer(hits),

            AnswerMode.Chain => hits.Count == 0
                ? ChatAnswer.Empty("В книге не нашлось предложений по этому запросу.")
                : BuildChainAnswer(hits),

            _ => BuildGeneratedAnswer(
                hits,
                TextNormalizer.TokenizeQuery(question),
                AnswerLength)
        };
    }

    public ChatAnswer RandomPassage(int? length, AnswerMode mode)
    {
        int requestedLength = Math.Clamp(length ?? AnswerLength, 1, 6);

        if (mode == AnswerMode.Quotes)
        {
            return BuildRandomQuote(requestedLength);
        }

        if (mode == AnswerMode.Chain)
        {
            int start = _random.Next(_sentences.Count);
            IReadOnlyList<int> path = _chain.Walk(start, requestedLength, _random);
            (IReadOnlyList<Sentence> sentences, IReadOnlyList<int> actualPath) = Materialize(path);
            return new ChatAnswer(sentences, actualPath);
        }

        return BuildGeneratedAnswer(
            Array.Empty<SearchHit>(),
            Array.Empty<string>(),
            requestedLength);
    }

    private ChatAnswer BuildGeneratedAnswer(
        IReadOnlyList<SearchHit> hits,
        IReadOnlyList<string> queryTerms,
        int length)
    {
        length = Math.Clamp(length, 1, 6);

        IReadOnlyList<string> bestParts = Array.Empty<string>();
        int bestMatches = -1;
        int bestWordCount = -1;
        int targetWords = length * 15;

        for (int attempt = 0; attempt < GeneratedAttempts; attempt++)
        {
            var parts = new List<string>(length);
            var usedSentences = new HashSet<string>(StringComparer.Ordinal);
            var usedPrefixes = new HashSet<string>(StringComparer.Ordinal);
            var usedFiveGrams = new HashSet<string>(StringComparer.Ordinal);

            for (int sentenceIndex = 0; sentenceIndex < length; sentenceIndex++)
            {
                string? chosen = null;

                for (int retry = 0; retry < SentenceAttempts; retry++)
                {
                    string sentence = GenerateNovelSentence(hits, usedSentences);
                    if (sentence.Length == 0)
                    {
                        continue;
                    }

                    string normalized = TextNormalizer.NormalizeForSearch(sentence);
                    IReadOnlyList<string> fiveGrams = BuildNGrams(normalized, 5);

                    if (_sourceTexts.Contains(normalized) ||
                        usedSentences.Contains(normalized) ||
                        usedPrefixes.Contains(BuildPrefix(normalized)) ||
                        HasRepeatedNGram(normalized, 3) ||
                        fiveGrams.Any(usedFiveGrams.Contains))
                    {
                        continue;
                    }

                    usedSentences.Add(normalized);
                    usedPrefixes.Add(BuildPrefix(normalized));
                    usedFiveGrams.UnionWith(fiveGrams);
                    chosen = sentence;
                    break;
                }

                if (chosen is null)
                {
                    break;
                }

                parts.Add(chosen);
            }

            if (parts.Count == 0)
            {
                continue;
            }

            string text = string.Join(' ', parts);
            int matches = CountQueryMatches(text, queryTerms);
            int wordCount = WordTokenizer.CountWords(text);

            bool isBetter =
                bestMatches < 0 ||
                matches > bestMatches ||
                (matches == bestMatches &&
                 Math.Abs(wordCount - targetWords) < Math.Abs(bestWordCount - targetWords));

            if (isBetter)
            {
                bestParts = parts;
                bestMatches = matches;
                bestWordCount = wordCount;
            }
        }

        return bestParts.Count == 0
            ? ChatAnswer.Empty("Не удалось собрать текст по цепи Маркова.")
            : new ChatAnswer(string.Join(' ', bestParts));
    }

    private string GenerateNovelSentence(
        IReadOnlyList<SearchHit> hits,
        IReadOnlySet<string> usedSentences)
    {
        string candidate = string.Empty;

        for (int attempt = 0; attempt < SentenceAttempts; attempt++)
        {
            (string First, string Second)? seed = PickSeed(hits);
            candidate = _wordChain.GenerateSentence(_random, seed);

            int wordCount = WordTokenizer.CountWords(candidate);
            string normalized = TextNormalizer.NormalizeForSearch(candidate);

            if (wordCount is >= 4 and <= 45 &&
                !_sourceTexts.Contains(normalized) &&
                !usedSentences.Contains(normalized))
            {
                return candidate;
            }
        }

        return candidate;
    }

    private (string First, string Second)? PickSeed(IReadOnlyList<SearchHit> hits)
    {
        if (_sentences.Count == 0)
        {
            return null;
        }

        for (int attempt = 0; attempt < SentenceAttempts; attempt++)
        {
            Sentence source = hits.Count > 0
                ? _sentences[hits[_random.Next(Math.Min(hits.Count, 5))].SentenceId]
                : _sentences[_random.Next(_sentences.Count)];

            IReadOnlyList<string> tokens = WordTokenizer.Tokenize(source.Text);
            if (tokens.Count < 3)
            {
                continue;
            }

            // Стартуем с начала предложения — так ответ связнее.
            // Новизну обеспечивает резервная цепь первого порядка.
            int start = 0;

            if (_wordChain.TryCreateSeed(tokens, start, out (string, string) seed))
            {
                return seed;
            }
        }

        return null;
    }

    private static string BuildPrefix(string normalizedText)
    {
        IReadOnlyList<string> words = TextNormalizer.EnumerateWords(normalizedText);
        return string.Join(' ', words.Take(3));
    }

    private static IReadOnlyList<string> BuildNGrams(string normalizedText, int size)
    {
        IReadOnlyList<string> words = TextNormalizer.EnumerateWords(normalizedText);

        if (words.Count < size)
        {
            return Array.Empty<string>();
        }

        var grams = new List<string>(words.Count - size + 1);

        for (int index = 0; index <= words.Count - size; index++)
        {
            grams.Add(string.Join(' ', words.Skip(index).Take(size)));
        }

        return grams;
    }

    private static bool HasRepeatedNGram(string normalizedText, int size)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (string gram in BuildNGrams(normalizedText, size))
        {
            if (!seen.Add(gram))
            {
                return true;
            }
        }

        return false;
    }

    private ChatAnswer BuildQuoteAnswer(IReadOnlyList<SearchHit> hits)
    {
        var sentences = new List<Sentence>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (SearchHit hit in hits)
        {
            Sentence sentence = _sentences[hit.SentenceId];
            if (!seen.Add(sentence.NormalizedText))
            {
                continue;
            }

            sentences.Add(sentence);

            if (sentences.Count >= AnswerLength)
            {
                break;
            }
        }

        return new ChatAnswer(sentences, Array.Empty<int>());
    }

    private ChatAnswer BuildChainAnswer(IReadOnlyList<SearchHit> hits)
    {
        var bias = new Dictionary<int, double>();

        for (int rank = 0; rank < hits.Count; rank++)
        {
            bias[hits[rank].SentenceId] = 1.0 - rank / (double)hits.Count;
        }

        int start = hits[0].SentenceId;
        IReadOnlyList<int> path = _chain.Walk(
            start,
            AnswerLength,
            _random,
            sentenceId => bias.GetValueOrDefault(sentenceId));

        (IReadOnlyList<Sentence> sentences, IReadOnlyList<int> actualPath) = Materialize(path);
        return new ChatAnswer(sentences, actualPath);
    }

    private ChatAnswer BuildRandomQuote(int length)
    {
        var sentences = new List<Sentence>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int start = _random.Next(_sentences.Count);

        for (int offset = 0; offset < _sentences.Count && sentences.Count < length; offset++)
        {
            Sentence sentence = _sentences[(start + offset) % _sentences.Count];
            if (seen.Add(sentence.NormalizedText))
            {
                sentences.Add(sentence);
            }
        }

        return new ChatAnswer(sentences, Array.Empty<int>());
    }

    private (IReadOnlyList<Sentence> Sentences, IReadOnlyList<int> Path) Materialize(
        IReadOnlyList<int> path)
    {
        var sentences = new List<Sentence>(path.Count);
        var actualPath = new List<int>(path.Count);
        var seenTexts = new HashSet<string>(StringComparer.Ordinal);

        foreach (int sentenceId in path)
        {
            Sentence sentence = _sentences[sentenceId];
            if (!seenTexts.Add(sentence.NormalizedText))
            {
                continue;
            }

            sentences.Add(sentence);
            actualPath.Add(sentenceId);
        }

        return (sentences, actualPath);
    }

    private static int CountQueryMatches(string text, IReadOnlyList<string> queryTerms)
    {
        if (queryTerms.Count == 0)
        {
            return 0;
        }

        var terms = TextNormalizer.TokenizeContent(text)
            .ToHashSet(StringComparer.Ordinal);

        return queryTerms
            .Distinct(StringComparer.Ordinal)
            .Count(terms.Contains);
    }
}
