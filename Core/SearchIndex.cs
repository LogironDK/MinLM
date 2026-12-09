using MinLM.Models;

namespace MinLM.Core;

/// <summary>
/// Обратный индекс по основам слов с ранжированием BM25.
/// Хранит только ссылки на предложения, поэтому исходный текст не дублируется.
/// </summary>
public sealed class SearchIndex
{
    private const double Bm25K1 = 1.2;
    private const double Bm25B = 0.75;
    private const double ExactPhraseBonus = 4.0;

    private readonly IReadOnlyList<Sentence> _sentences;
    private readonly Dictionary<string, List<int>> _postings;
    private readonly double[] _lengths;
    private readonly double _averageLength;

    public SearchIndex(IReadOnlyList<Sentence> sentences)
    {
        _sentences = sentences;
        _postings = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        _lengths = new double[sentences.Count];

        long totalLength = 0;

        for (int id = 0; id < sentences.Count; id++)
        {
            Sentence sentence = sentences[id];
            _lengths[id] = Math.Max(1, sentence.TokenCount);
            totalLength += sentence.TokenCount;

            foreach (string term in sentence.DistinctTerms)
            {
                if (!_postings.TryGetValue(term, out List<int>? posting))
                {
                    posting = new List<int>();
                    _postings[term] = posting;
                }

                posting.Add(id);
            }
        }

        _averageLength = sentences.Count == 0
            ? 1.0
            : Math.Max(1.0, totalLength / (double)sentences.Count);
    }

    public int SentenceCount => _sentences.Count;

    public int UniqueTermCount => _postings.Count;

    public IReadOnlyList<int> GetPostings(string term) =>
        _postings.TryGetValue(term, out List<int>? posting)
            ? posting
            : Array.Empty<int>();

    public double GetIdf(string term) =>
        _postings.TryGetValue(term, out List<int>? posting)
            ? CalculateIdf(posting.Count)
            : 0.0;

    public IReadOnlyList<SearchHit> Search(string query, int limit = 30)
    {
        if (limit <= 0)
        {
            return Array.Empty<SearchHit>();
        }

        IReadOnlyList<string> terms = TextNormalizer.TokenizeQuery(query);
        if (terms.Count == 0)
        {
            return Array.Empty<SearchHit>();
        }

        var scores = new Dictionary<int, double>();

        foreach (string term in terms)
        {
            if (!_postings.TryGetValue(term, out List<int>? posting))
            {
                continue;
            }

            double idf = CalculateIdf(posting.Count);

            foreach (int id in posting)
            {
                int frequency = 0;
                foreach (string token in _sentences[id].Tokens)
                {
                    if (token == term)
                    {
                        frequency++;
                    }
                }

                if (frequency == 0)
                {
                    continue;
                }

                double norm = 1.0 - Bm25B + Bm25B * (_lengths[id] / _averageLength);
                double contribution = idf * (frequency * (Bm25K1 + 1.0))
                    / (frequency + Bm25K1 * norm);

                scores[id] = scores.TryGetValue(id, out double current)
                    ? current + contribution
                    : contribution;
            }
        }

        if (scores.Count == 0)
        {
            return Array.Empty<SearchHit>();
        }

        string phrase = TextNormalizer.NormalizeForSearch(query);
        if (phrase.Length >= 3)
        {
            foreach (int id in scores.Keys.ToArray())
            {
                if (_sentences[id].NormalizedText.Contains(phrase, StringComparison.Ordinal))
                {
                    scores[id] += ExactPhraseBonus;
                }
            }
        }

        return scores
            .OrderByDescending(pair => pair.Value)
            .ThenBy(pair => pair.Key)
            .Take(limit)
            .Select(pair => new SearchHit(pair.Key, pair.Value))
            .ToArray();
    }

    private double CalculateIdf(int documentFrequency) =>
        Math.Log(1.0 + (_sentences.Count - documentFrequency + 0.5) / (documentFrequency + 0.5));
}
