namespace DarkSpace.Core.Localization;

/// <summary>
/// Диапазон Unicode-блока, который обязан покрывать шрифт для выбранных языков.
/// </summary>
/// <param name="Name">Человекочитаемое имя блока.</param>
/// <param name="Start">Первый кодпоинт диапазона (включительно).</param>
/// <param name="End">Последний кодпоинт диапазона (включительно).</param>
/// <param name="Purpose">Зачем блок нужен локализации.</param>
public sealed record GlyphBlock(string Name, int Start, int End, string Purpose)
{
    /// <summary>Число кодпоинтов в диапазоне.</summary>
    public int Length => End - Start + 1;

    /// <summary>Проверяет, входит ли кодпоинт в блок.</summary>
    /// <param name="codepoint">Кодпоинт Unicode.</param>
    public bool Contains(int codepoint) => codepoint >= Start && codepoint <= End;
}
