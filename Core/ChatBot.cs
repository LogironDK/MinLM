using MinLM.Models;

namespace MinLM.Core;

/// <summary>
/// «Обученный» бот: хранит книгу, поисковый индекс и две цепи Маркова —
/// по предложениям и по словам.
/// </summary>
public sealed class ChatBot
{
    private readonly AnswerGenerator _generator;

    private ChatBot(
        Book book,
        IReadOnlyList<Sentence> sentences,
        SearchIndex index,
        SentenceMarkovChain chain,
        WordMarkovChain wordChain,
        AnswerGenerator generator)
    {
        Book = book;
        Sentences = sentences;
        Index = index;
        Chain = chain;
        WordChain = wordChain;
        _generator = generator;
    }

    public Book Book { get; }

    public IReadOnlyList<Sentence> Sentences { get; }

    public SearchIndex Index { get; }

    public SentenceMarkovChain Chain { get; }

    public WordMarkovChain WordChain { get; }

    public int CurrentSeed => _generator.CurrentSeed;

    public int AnswerLength
    {
        get => _generator.AnswerLength;
        set => _generator.AnswerLength = Math.Clamp(value, 1, 6);
    }

    public static ChatBot Learn(Book book, int seed, int answerLength)
    {
        IReadOnlyList<Sentence> sentences = CorpusBuilder.Build(book);

        if (sentences.Count == 0)
        {
            throw new BookLoadException(
                "Не удалось найти подходящих предложений. Проверьте, что файл содержит текст книги.");
        }

        var index = new SearchIndex(sentences);
        SentenceMarkovChain chain = SentenceMarkovChain.Build(sentences, index);
        WordMarkovChain wordChain = WordMarkovChain.Build(sentences);
        var generator = new AnswerGenerator(
            sentences,
            index,
            chain,
            wordChain,
            seed,
            answerLength);

        return new ChatBot(book, sentences, index, chain, wordChain, generator);
    }

    public ChatAnswer Ask(string question, AnswerMode mode) =>
        _generator.Generate(question, mode);

    public ChatAnswer RandomPassage(int? length, AnswerMode mode) =>
        _generator.RandomPassage(length, mode);

    public void Reseed(int seed) => _generator.Reseed(seed);

    public LearningStats GetStats()
    {
        int tokenCount = Sentences.Sum(sentence => sentence.TokenCount);

        return new LearningStats(
            Book.Paragraphs.Count,
            Sentences.Count,
            tokenCount,
            Index.UniqueTermCount,
            Chain.EdgeCount,
            Chain.MaxOutDegree,
            WordChain.StateCount,
            WordChain.TransitionCount);
    }
}
