namespace MinLM.Models;

public enum AnswerMode
{
    /// <summary>Словесная цепь Маркова: новый текст из слов и оборотов книги.</summary>
    Generated,

    /// <summary>Только наиболее релевантные цитаты без изменений.</summary>
    Quotes,

    /// <summary>Настоящие предложения книги, упорядоченные цепью Маркова.</summary>
    Chain
}
