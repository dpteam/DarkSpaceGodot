using SysMath = System.Math;

namespace DarkSpace.Core.MathCore;

/// <summary>Награда за решение математической головоломки.</summary>
/// <param name="Credits">Кредиты (неотрицательное число).</param>
/// <param name="ArtifactId">Идентификатор артефакта-формулы или <see langword="null"/>.</param>
/// <param name="ConstantId">Идентификатор открываемой константы или <see langword="null"/>.</param>
public sealed record MathPuzzleReward(int Credits, string? ArtifactId, string? ConstantId);

/// <summary>
/// Описание головоломки на константы, пропорции или бифуркации Фейгенбаума.
/// </summary>
/// <param name="Id">Стабильный идентификатор.</param>
/// <param name="Kind">Тип головоломки.</param>
/// <param name="Title">Короткое название.</param>
/// <param name="Prompt">Текст задания.</param>
/// <param name="Hints">Подсказки от мягкой к прямой (минимум одна).</param>
/// <param name="Answer">Правильный числовой ответ.</param>
/// <param name="Tolerance">Абсолютный допуск проверки ответа.</param>
/// <param name="Unit">Единица измерения для интерфейса (может быть пустой).</param>
/// <param name="Difficulty">Сложность 1..5.</param>
/// <param name="Reward">Награда за решение.</param>
/// <param name="Tags">Теги каталога констант.</param>
/// <param name="ConstantId">Связанная константа или <see langword="null"/>.</param>
public sealed record MathPuzzleDefinition(
    string Id,
    MathPuzzleKind Kind,
    string Title,
    string Prompt,
    IReadOnlyList<string> Hints,
    double Answer,
    double Tolerance,
    string Unit,
    int Difficulty,
    MathPuzzleReward Reward,
    MathConstantTag Tags,
    string? ConstantId)
{
    /// <summary>Проверяет ответ с учётом допуска.</summary>
    /// <param name="value">Ответ игрока.</param>
    /// <returns><see langword="true"/>, если ответ конечен и близок к эталону.</returns>
    public bool CheckAnswer(double value)
        => double.IsFinite(value) && SysMath.Abs(value - Answer) <= Tolerance;
}