using MinLM.Models;

namespace MinLM.Core;

/// <summary>Превращает абзацы книги в пронумерованные предложения с токенами.</summary>
public static class CorpusBuilder
{
    private const int MinimumSentenceLength = 12;
    private const int MinimumTokenCount = 2;

    public static IReadOnlyList<Sentence> Build(Book book)
    {
        var sentences = new List<Sentence>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int paragraphId = 0;

        foreach (BookParagraph paragraph in book.Paragraphs)
        {
            foreach (string text in SentenceSplitter.Split(paragraph.Text))
            {
                if (text.Length < MinimumSentenceLength)
                {
                    continue;
                }

                IReadOnlyList<string> tokens = TextNormalizer.TokenizeContent(text);
                if (tokens.Count < MinimumTokenCount)
                {
                    continue;
                }

                string normalized = TextNormalizer.NormalizeForSearch(text);
                if (!seen.Add(normalized))
                {
                    continue;
                }

                sentences.Add(new Sentence(
                    sentences.Count,
                    text,
                    paragraph.Chapter,
                    paragraphId,
                    tokens,
                    normalized));
            }

            paragraphId++;
        }

        return sentences;
    }
}
