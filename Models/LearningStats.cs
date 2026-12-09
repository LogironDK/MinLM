namespace MinLM.Models;

public sealed record LearningStats(
    int ParagraphCount,
    int SentenceCount,
    int TokenCount,
    int UniqueTermCount,
    int ChainEdgeCount,
    int MaxChainDegree,
    int WordStateCount,
    int WordTransitionCount);
