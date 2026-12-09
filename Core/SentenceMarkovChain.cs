using MinLM.Models;

namespace MinLM.Core;

/// <summary>
/// Цепь Маркова, состояния которой — предложения книги.
/// Переходы: к следующему предложению, через одно (в пределах главы)
/// и к предложениям, связанным редким общим словом.
/// Благодаря этому ответ всегда состоит из настоящих предложений книги,
/// но их порядок выбирается вероятностно.
/// </summary>
public sealed class SentenceMarkovChain
{
    private const double SequentialWeight = 2.0;
    private const double SkipWeight = 0.35;
    private const double TopicalWeight = 0.5;
    private const int TopicalTermsPerSentence = 2;
    private const int TopicalTargetsPerTerm = 2;
    private const int GraphSeed = 20240517;

    private readonly List<Transition>[] _edges;

    private SentenceMarkovChain(List<Transition>[] edges, int edgeCount)
    {
        _edges = edges;
        EdgeCount = edgeCount;
        MaxOutDegree = edges.Length == 0 ? 0 : edges.Max(list => list.Count);
    }

    public int NodeCount => _edges.Length;

    public int EdgeCount { get; }

    public int MaxOutDegree { get; }

    public static SentenceMarkovChain Build(IReadOnlyList<Sentence> sentences, SearchIndex index)
    {
        var edges = new List<Transition>[sentences.Count];
        for (int id = 0; id < edges.Length; id++)
        {
            edges[id] = new List<Transition>(6);
        }

        for (int id = 0; id < sentences.Count; id++)
        {
            if (id + 1 < sentences.Count)
            {
                AddEdge(edges, id, id + 1, SequentialWeight);
            }

            if (id + 2 < sentences.Count &&
                string.Equals(sentences[id].Chapter, sentences[id + 2].Chapter, StringComparison.Ordinal))
            {
                AddEdge(edges, id, id + 2, SkipWeight);
            }
        }

        var random = new Random(GraphSeed);

        for (int id = 0; id < sentences.Count; id++)
        {
            AddTopicalEdges(edges, id, sentences[id], index, random);
        }

        int edgeCount = edges.Sum(list => list.Count);
        return new SentenceMarkovChain(edges, edgeCount);
    }

    /// <summary>
    /// Случайное блуждание по цепи. <paramref name="bias"/> повышает вероятность
    /// выбрать предложение, релевантное вопросу.
    /// </summary>
    public IReadOnlyList<int> Walk(
        int start,
        int length,
        Random random,
        Func<int, double>? bias = null)
    {
        var path = new List<int> { start };
        var visited = new HashSet<int> { start };

        int current = start;

        for (int step = 1; step < length; step++)
        {
            List<Transition> options = _edges[current]
                .Where(transition => !visited.Contains(transition.Target))
                .ToList();

            if (options.Count == 0)
            {
                break;
            }

            var weights = new double[options.Count];

            for (int index = 0; index < options.Count; index++)
            {
                double relevance = bias?.Invoke(options[index].Target) ?? 0.0;
                relevance = Math.Clamp(relevance, 0.0, 1.0);
                weights[index] = options[index].Weight * (1.0 + 4.0 * relevance);
            }

            int chosen = PickWeighted(weights, random);
            current = options[chosen].Target;

            path.Add(current);
            visited.Add(current);
        }

        return path;
    }

    private static void AddTopicalEdges(
        List<Transition>[] edges,
        int sourceId,
        Sentence sentence,
        SearchIndex index,
        Random random)
    {
        var terms = sentence.DistinctTerms
            .Select(term => new { Term = term, Postings = index.GetPostings(term) })
            .Where(item => item.Postings.Count > 1)
            .OrderByDescending(item => index.GetIdf(item.Term))
            .Take(TopicalTermsPerSentence);

        foreach (var term in terms)
        {
            for (int attempt = 0; attempt < TopicalTargetsPerTerm * 3; attempt++)
            {
                int target = term.Postings[random.Next(term.Postings.Count)];

                if (target != sourceId)
                {
                    AddEdge(edges, sourceId, target, TopicalWeight);
                }

                if (edges[sourceId].Count >= 6)
                {
                    break;
                }
            }
        }
    }

    private static void AddEdge(List<Transition>[] edges, int source, int target, double weight)
    {
        if (source == target)
        {
            return;
        }

        foreach (Transition transition in edges[source])
        {
            if (transition.Target == target)
            {
                return;
            }
        }

        edges[source].Add(new Transition(target, weight));
    }

    private static int PickWeighted(double[] weights, Random random)
    {
        double total = weights.Sum();
        double roll = random.NextDouble() * total;
        double accumulated = 0.0;

        for (int index = 0; index < weights.Length; index++)
        {
            accumulated += weights[index];
            if (roll <= accumulated)
            {
                return index;
            }
        }

        return weights.Length - 1;
    }

    private readonly record struct Transition(int Target, double Weight);
}
