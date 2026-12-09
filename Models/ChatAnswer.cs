namespace MinLM.Models;

/// <summary>
/// Ответ бота. В режимах цитат и предложенческой цепи содержит исходные
/// предложения книги; в режиме генерации — новый текст из слов книги.
/// </summary>
public sealed class ChatAnswer
{
    public ChatAnswer(
        IReadOnlyList<Sentence> sentences,
        IReadOnlyList<int> chainPath,
        string? notice = null)
    {
        Sentences = sentences;
        ChainPath = chainPath;
        Notice = notice;
    }

    public ChatAnswer(string generatedText, string? notice = null)
    {
        GeneratedText = generatedText;
        Sentences = Array.Empty<Sentence>();
        ChainPath = Array.Empty<int>();
        Notice = notice;
    }

    public IReadOnlyList<Sentence> Sentences { get; }

    public IReadOnlyList<int> ChainPath { get; }

    /// <summary>Непустой текст, если ответ сгенерирован словесной цепью.</summary>
    public string? GeneratedText { get; }

    public string? Notice { get; }

    public bool HasSentences => Sentences.Count > 0;

    public bool HasContent => !string.IsNullOrWhiteSpace(GeneratedText) || HasSentences;

    public string Text => GeneratedText ?? string.Join(" ", Sentences.Select(sentence => sentence.Text));

    public static ChatAnswer Empty(string notice) =>
        new(Array.Empty<Sentence>(), Array.Empty<int>(), notice);
}
