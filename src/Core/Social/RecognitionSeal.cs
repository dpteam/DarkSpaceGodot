using System;
using System.Collections.Generic;
using DarkSpace.Core.Simulation.Run;

namespace DarkSpace.Core.Social;

/// <summary>Вид «Печати признания» по итогам смены.</summary>
public enum RecognitionSealKind
{
    /// <summary>Печать не присуждена.</summary>
    None = 0,

    /// <summary>Лучший контракт смены («Печать Кормчего»).</summary>
    Contract = 1,

    /// <summary>Максимальная прибыль торговли («Печать Казначея»).</summary>
    Profit = 2,

    /// <summary>Чистое исследование без провалов («Печать Разведчика»).</summary>
    Research = 3,

    /// <summary>Дальний рейс с результатом («Печать Дальнего рейса»).</summary>
    LongHaul = 4,
}

/// <summary>
/// «Печать признания»: глиф, название, описание и критерий получения.
/// </summary>
/// <param name="Kind">Вид печати.</param>
/// <param name="Glyph">Символьный глиф без внешних ассетов.</param>
/// <param name="Title">Название печати.</param>
/// <param name="Description">Шутливое описание в лоре Dark Space.</param>
/// <param name="Criterion">Краткий критерий получения для UI.</param>
public sealed record RecognitionSeal(
    RecognitionSealKind Kind,
    string Glyph,
    string Title,
    string Description,
    string Criterion)
{
    /// <summary>Присуждена ли печать (вид не <see cref="RecognitionSealKind.None"/>).</summary>
    public bool Awarded => Kind != RecognitionSealKind.None;

    /// <summary>Печать отсутствует: рейс не получил награду, штрафа нет.</summary>
    public static RecognitionSeal None { get; } = new(
        RecognitionSealKind.None,
        "·",
        "Без печати",
        "Печать не заслужена. Это не штраф: рейс ничего не отнял, а следующая смена даст новый шанс.",
        "нужны контракты, прибыль, чистое исследование или дальний рейс");
}

/// <summary>
/// Каталог и детерминированный оценщик «Печати признания» по итогам смены.
/// </summary>
/// <remarks>
/// Оценка зависит только от полей <see cref="RunSnapshot"/> и не использует часы,
/// случайность или культуру. Результат детерминирован: одинаковая смена — одна печать.
/// Печать выбирается по наибольшему счёту среди подходящих критериев; при равенстве
/// побеждает порядок каталога (Contract, Profit, Research, LongHaul).
/// </remarks>
public static class RecognitionSealCatalog
{
    /// <summary>Минимум выполненных контрактов для печати Кормчего.</summary>
    public const int ContractMinCompleted = 2;

    /// <summary>Минимальная прибыль торговли для печати Казначея, кр.</summary>
    public const double ProfitMinCredits = 100.0;

    /// <summary>Минимум выполненных контрактов для печати Разведчика.</summary>
    public const int ResearchMinCompleted = 1;

    /// <summary>Минимальная длительность смены для печати Дальнего рейса, с.</summary>
    public const double LongHaulMinElapsedSeconds = 600.0;

    private static readonly RecognitionSeal ContractSeal = Template(
        RecognitionSealKind.Contract,
        "★",
        "Печать Кормчего",
        "Лучший контракт смены: Архитектор засчитал сделку, Орден — репутацию, а Приход — повод для тоста.",
        "2+ выполненных контракта за смену");

    private static readonly RecognitionSeal ProfitSeal = Template(
        RecognitionSealKind.Profit,
        "◆",
        "Печать Казначея",
        "Максимальная прибыль: трюм купил дёшево, продал дорого, а совесть списала разницу на амортизацию.",
        "прибыль от торговли 100+ кр");

    private static readonly RecognitionSeal ResearchSeal = Template(
        RecognitionSealKind.Research,
        "✦",
        "Печать Разведчика",
        "Чистое исследование: контракт сдан, ни одного провала, репутация выросла — Орден даже не успел придраться.",
        "1+ выполненный контракт, 0 провалов и рост репутации");

    private static readonly RecognitionSeal LongHaulSeal = Template(
        RecognitionSealKind.LongHaul,
        "➤",
        "Печать Дальнего рейса",
        "Дальний рейс: десять минут в пустой пустоте, и всё ещё есть что сдавать. Архитектор уважает упорство.",
        "10+ минут смены и есть результат");

    private static readonly RecognitionSeal[] Definitions =
    {
        ContractSeal,
        ProfitSeal,
        ResearchSeal,
        LongHaulSeal,
    };

    /// <summary>Все четыре вида печатей в порядке приоритета.</summary>
    public static IReadOnlyList<RecognitionSeal> All => Definitions;

    /// <summary>
    /// Возвращает описание печати по виду; для <see cref="RecognitionSealKind.None"/>
    /// и неизвестных значений — <see cref="RecognitionSeal.None"/>.
    /// </summary>
    /// <param name="kind">Вид печати.</param>
    /// <returns>Описание печати.</returns>
    public static RecognitionSeal Get(RecognitionSealKind kind)
    {
        for (int i = 0; i < Definitions.Length; i++)
        {
            if (Definitions[i].Kind == kind)
            {
                return Definitions[i];
            }
        }

        return RecognitionSeal.None;
    }

    /// <summary>
    /// Определяет печать признания по итогам закрытой смены.
    /// </summary>
    /// <param name="run">Итоги смены из «Полётного листа».</param>
    /// <returns>Печать или <see cref="RecognitionSeal.None"/>, если смена активна или критерии не выполнены.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="run"/> равен <see langword="null"/>.</exception>
    public static RecognitionSeal Evaluate(RunSnapshot run)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (run.Status == RunStatus.Active)
        {
            return RecognitionSeal.None;
        }

        RecognitionSeal best = RecognitionSeal.None;
        double bestScore = double.NegativeInfinity;

        if (run.MissionsCompleted >= ContractMinCompleted)
        {
            double reward = IsPositiveFinite(run.MissionRewardCredits) ? run.MissionRewardCredits : 0.0;
            double score = (run.MissionsCompleted * 1000.0) + reward;
            if (score > bestScore)
            {
                best = ContractSeal;
                bestScore = score;
            }
        }

        if (IsPositiveFinite(run.TradeProfitCredits) && run.TradeProfitCredits >= ProfitMinCredits)
        {
            double score = run.TradeProfitCredits * 2.0;
            if (score > bestScore)
            {
                best = ProfitSeal;
                bestScore = score;
            }
        }

        if (run.MissionsCompleted >= ResearchMinCompleted && run.MissionsFailed == 0 && run.ReputationDelta > 0)
        {
            double score = 900.0 + (run.MissionsCompleted * 100.0) + (run.ReputationDelta * 25.0);
            if (score > bestScore)
            {
                best = ResearchSeal;
                bestScore = score;
            }
        }

        bool hasResult = run.MissionsCompleted > 0 || IsPositiveFinite(run.EarnedCredits);
        if (hasResult && double.IsFinite(run.ElapsedSeconds) && run.ElapsedSeconds >= LongHaulMinElapsedSeconds)
        {
            double score = 1800.0 + run.ElapsedSeconds;
            if (score > bestScore)
            {
                best = LongHaulSeal;
            }
        }

        return best;
    }

    private static RecognitionSeal Template(
        RecognitionSealKind kind,
        string glyph,
        string title,
        string description,
        string criterion)
        => new(kind, glyph, title, description, criterion);

    private static bool IsPositiveFinite(double value) => double.IsFinite(value) && value > 0.0;
}
