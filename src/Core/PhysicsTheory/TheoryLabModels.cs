using System;
using System.Collections.Generic;

namespace DarkSpace.Core.PhysicsTheory;

/// <summary>Награда за успешную научную мини-игру.</summary>
/// <param name="Credits">Кредиты, начисляемые вызывающей стороной.</param>
/// <param name="DataPoints">Научные данные.</param>
/// <param name="Artifacts">Артефакты.</param>
/// <param name="UnderstandingGain">Прирост понимания первой связанной теории.</param>
/// <param name="Blueprints">Идентификаторы узлов древа, чертежи которых выдаются на высшей оценке.</param>
public sealed record TheoryLabReward(
    double Credits,
    double DataPoints,
    int Artifacts,
    int UnderstandingGain,
    IReadOnlyList<string> Blueprints);

/// <summary>Штраф за провал научной мини-игры.</summary>
/// <param name="CreditsLoss">Потеря кредитов.</param>
/// <param name="DataLoss">Потеря научных данных.</param>
/// <param name="UnderstandingLoss">Потеря уровней понимания.</param>
/// <param name="Severity">Уровень риска провала.</param>
public sealed record TheoryLabPenalty(
    double CreditsLoss,
    double DataLoss,
    int UnderstandingLoss,
    TheoryRiskLevel Severity);

/// <summary>Описание научной лаборатории или мини-игры (только данные, без UI).</summary>
/// <remarks>
/// Активность не запускает сцену и не рисует 3D. Она описывает сложность, фазы, допуск,
/// награды и провал; представление и ввод появятся в следующих фазах.
/// </remarks>
/// <param name="Id">Стабильный идентификатор активности.</param>
/// <param name="Name">Русское название.</param>
/// <param name="Kind">Вид мини-игры.</param>
/// <param name="Description">Краткое описание для кодекса.</param>
/// <param name="PlainExplanation">Объяснение «по-простому».</param>
/// <param name="RelatedTheoryIds">Связанные теории кодекса.</param>
/// <param name="Difficulty">Сложность 1..5.</param>
/// <param name="PhaseCount">Число фаз/этапов.</param>
/// <param name="Tolerance">Допуск настройки в диапазоне (0; 1].</param>
/// <param name="DurationGameSeconds">Нормативная длительность в игровых секундах.</param>
/// <param name="MinimumGrade">Минимальная оценка успеха 0..5.</param>
/// <param name="Reward">Награда за успех.</param>
/// <param name="FailureChance">Вероятность аварии при провале [0; 1].</param>
/// <param name="Penalty">Штраф при аварии.</param>
/// <param name="Hints">Подсказки для игрока.</param>
/// <param name="FailureNotes">Пояснения типичных ошибок.</param>
public sealed record TheoryLabActivity(
    string Id,
    string Name,
    TheoryLabKind Kind,
    string Description,
    string PlainExplanation,
    IReadOnlyList<string> RelatedTheoryIds,
    int Difficulty,
    int PhaseCount,
    double Tolerance,
    double DurationGameSeconds,
    int MinimumGrade,
    TheoryLabReward Reward,
    double FailureChance,
    TheoryLabPenalty Penalty,
    IReadOnlyList<string> Hints,
    IReadOnlyList<string> FailureNotes)
{
    /// <summary>Максимальная оценка мини-игры.</summary>
    public int MaximumGrade => TheoryLabScoring.MaximumGrade;

    /// <summary>У активности есть ненулевой шанс аварии.</summary>
    public bool HasFailureChance => FailureChance > 0.0;
}

/// <summary>Результат прохождения научной мини-игры.</summary>
/// <param name="LabId">Идентификатор активности.</param>
/// <param name="Success">Успех по минимальной оценке.</param>
/// <param name="Grade">Оценка 0..5.</param>
/// <param name="Performance">Нормализованное качество прохождения 0..1.</param>
/// <param name="CreditsEarned">Заработанные кредиты.</param>
/// <param name="DataEarned">Заработанные данные.</param>
/// <param name="ArtifactsEarned">Заработанные артефакты.</param>
/// <param name="UnderstandingGain">Прирост понимания связанной теории.</param>
/// <param name="EarnedBlueprints">Чертежи, выданные на высшей оценке.</param>
/// <param name="AccidentTriggered">Сработала ли детерминированная авария.</param>
/// <param name="Risk">Уровень риска аварии.</param>
/// <param name="Penalty">Применённый штраф или <see langword="null"/>.</param>
public sealed record TheoryLabOutcome(
    string LabId,
    bool Success,
    int Grade,
    double Performance,
    double CreditsEarned,
    double DataEarned,
    int ArtifactsEarned,
    int UnderstandingGain,
    IReadOnlyList<string> EarnedBlueprints,
    bool AccidentTriggered,
    TheoryRiskLevel Risk,
    TheoryLabPenalty? Penalty);

/// <summary>Сохранённая запись о прохождениях лаборатории.</summary>
/// <param name="LabId">Идентификатор активности.</param>
/// <param name="BestGrade">Лучшая оценка 0..5.</param>
/// <param name="Attempts">Число попыток.</param>
/// <param name="BestPerformance">Лучшее качество 0..1.</param>
/// <param name="LastSuccess">Успешна ли последняя попытка.</param>
public sealed record TheoryLabRecord(
    string LabId,
    int BestGrade,
    int Attempts,
    double BestPerformance,
    bool LastSuccess)
{
    /// <summary>Была ли хотя бы одна попытка.</summary>
    public bool HasAttempts => Attempts > 0;
}

/// <summary>Активная сессия научной мини-игры.</summary>
/// <param name="LabId">Идентификатор активности.</param>
/// <param name="PhaseIndex">Текущая фаза 0..PhaseCount−1.</param>
/// <param name="Performance">Текущее качество прохождения 0..1.</param>
/// <param name="AttemptIndex">Номер попытки для детерминированной аварии.</param>
/// <param name="ElapsedGameSeconds">Прошедшее игровое время с начала сессии.</param>
/// <param name="StartedGameSeconds">Игровое время старта сессии.</param>
public sealed record TheoryLabSession(
    string LabId,
    int PhaseIndex,
    double Performance,
    int AttemptIndex,
    double ElapsedGameSeconds,
    double StartedGameSeconds);