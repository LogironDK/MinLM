namespace MinLM.Models;

/// <summary>Результат поиска: идентификатор предложения и его оценка релевантности.</summary>
public readonly record struct SearchHit(int SentenceId, double Score);
