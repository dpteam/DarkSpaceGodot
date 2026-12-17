using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Attractors;

/// <summary>
/// Прогресс Архитектора — допуск к Аттракорам. Чистые данные: уровень развития,
/// лицензия/ранг Архитектора, исследовательские очки и лучшая глубина.
/// </summary>
public sealed class ArchitectProgress
{
    /// <summary>Максимальный уровень развития Архитектора.</summary>
    public const int MaxLevel = 10;

    /// <summary>Уровень развития Архитектора 0…10.</summary>
    public int DevelopmentLevel { get; set; }

    /// <summary>Получена ли лицензия/ранг Архитектора.</summary>
    public bool HasArchitectLicense { get; set; }

    /// <summary>Исследовательские очки Архитектора (валюта входа в Аттракторы).</summary>
    public long ResearchPoints { get; set; }

    /// <summary>Сколько Аттракторов очищено в хардкоре.</summary>
    public int ClearedAttractors { get; set; }

    /// <summary>Самая глубокая достигнутая глубина (0 или отрицательное значение −1…−256).</summary>
    public int DeepestDepth { get; set; }

    /// <summary>Возвращает нормализованную копию прогресса.</summary>
    public ArchitectProgress Clamped()
        => new()
        {
            DevelopmentLevel = Math.Clamp(DevelopmentLevel, 0, MaxLevel),
            HasArchitectLicense = HasArchitectLicense,
            ResearchPoints = Math.Clamp(ResearchPoints, 0L, 1_000_000_000_000L),
            ClearedAttractors = Math.Clamp(ClearedAttractors, 0, AttractorIndex.Count),
            DeepestDepth = Math.Clamp(DeepestDepth, -AttractorIndex.Count, 0),
        };

    /// <summary>Копирует значения из другого прогресса.</summary>
    /// <param name="other">Источник.</param>
    public void CopyFrom(ArchitectProgress other)
    {
        ArgumentNullException.ThrowIfNull(other);
        ArchitectProgress normalized = other.Clamped();
        DevelopmentLevel = normalized.DevelopmentLevel;
        HasArchitectLicense = normalized.HasArchitectLicense;
        ResearchPoints = normalized.ResearchPoints;
        ClearedAttractors = normalized.ClearedAttractors;
        DeepestDepth = normalized.DeepestDepth;
    }
}

/// <summary>Результат проверки допуска Архитектора к конкретному Аттрактору.</summary>
/// <param name="Allowed">Разрешён ли вход.</param>
/// <param name="Reason">Причина отказа (или <see cref="AttractorGateDenialReason.None"/>).</param>
/// <param name="RequiredLevel">Требуемый уровень Архитектора.</param>
/// <param name="RequiredTech">Требуемый ранг/технология.</param>
/// <param name="EntryCostCredits">Стоимость входа в исследовательских очках.</param>
/// <param name="MaxDepthSigned">Максимальная доступная глубина для текущего уровня (0…−256).</param>
/// <param name="Message">Короткое сообщение для UI.</param>
/// <param name="Warning">Предупреждение режима.</param>
/// <param name="IsCreativeOverride">Снят ли гейт креативным режимом.</param>
/// <param name="IsHardcoreOnly">Является ли вход хардкорным.</param>
public readonly record struct ArchitectGateResult(
    bool Allowed,
    AttractorGateDenialReason Reason,
    int RequiredLevel,
    string RequiredTech,
    int EntryCostCredits,
    int MaxDepthSigned,
    string Message,
    string Warning,
    bool IsCreativeOverride,
    bool IsHardcoreOnly);

/// <summary>
/// Гейт «уровень Архитектора»: требуемый уровень по глубине, стоимость входа и проверка
/// допуска для хардкорного контура. В креативе гейт снимается с явным предупреждением.
/// </summary>
public static class ArchitectGate
{
    /// <summary>Предупреждение хардкорного контура.</summary>
    public const string HardcoreWarning = "ХАРДКОР · уровень Архитектора · рекорды и ачивки только без смертей";

    /// <summary>Предупреждение креативного режима.</summary>
    public const string CreativeWarning = "КРЕАТИВ: гейт Архитектора снят · поведение хаотично · рекорды и ачивки не начисляются";

    /// <summary>Требуемый уровень Архитектора для знакового индекса.</summary>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <returns>Уровень 1…10.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона.</exception>
    public static int RequiredLevel(int signedIndex)
    {
        AttractorIndex index = AttractorIndex.FromSigned(signedIndex);
        return index.Ordinal <= 16 ? 1
            : index.Ordinal <= 64 ? 3
            : index.Ordinal <= 128 ? 5
            : index.Ordinal <= 192 ? 7
            : 10;
    }

    /// <summary>Требуемый ранг/технология Архитектора для индекса.</summary>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <returns>Название ранга.</returns>
    public static string RequiredTech(int signedIndex)
    {
        int level = RequiredLevel(signedIndex);
        return level switch
        {
            1 => "Архитектор I · Наблюдатель",
            3 => "Архитектор II · Картограф бездны",
            5 => "Архитектор III · Инженер воронок",
            7 => "Архитектор IV · Проводник разломов",
            _ => "Архитектор V · Хозяин минус-пространства",
        };
    }

    /// <summary>Стоимость входа в исследовательских очках.</summary>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <returns>Стоимость.</returns>
    public static int EntryCostCredits(int signedIndex)
    {
        AttractorIndex index = AttractorIndex.FromSigned(signedIndex);
        return 100 + (index.Ordinal * 10);
    }

    /// <summary>Максимальная доступная глубина (знаковый индекс) для уровня Архитектора.</summary>
    /// <param name="developmentLevel">Уровень 0…10.</param>
    /// <returns>0 (закрыто) или −16…−256.</returns>
    public static int MaxDepthSigned(int developmentLevel)
    {
        int level = Math.Clamp(developmentLevel, 0, ArchitectProgress.MaxLevel);
        return level <= 0 ? 0
            : level <= 2 ? -16
            : level <= 4 ? -64
            : level <= 6 ? -128
            : level <= 9 ? -192
            : -AttractorIndex.Count;
    }

    /// <summary>Проверяет допуск к Аттрактору.</summary>
    /// <param name="progress">Прогресс Архитектора.</param>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <param name="creativeMode">Включён ли креативный режим.</param>
    /// <returns>Результат допуска с сообщением и предупреждением.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="progress"/> равен <see langword="null"/>.</exception>
    public static ArchitectGateResult Evaluate(ArchitectProgress progress, int signedIndex, bool creativeMode = false)
    {
        ArgumentNullException.ThrowIfNull(progress);
        if (!AttractorIndex.TryFromSigned(signedIndex, out AttractorIndex index))
        {
            return new ArchitectGateResult(
                false,
                AttractorGateDenialReason.InvalidIndex,
                0,
                "—",
                0,
                MaxDepthSigned(progress.DevelopmentLevel),
                "ОТКАЗ: индекс " + signedIndex.ToString(CultureInfo.InvariantCulture) + " вне диапазона −1…−256",
                HardcoreWarning,
                false,
                true);
        }

        int level = Math.Clamp(progress.DevelopmentLevel, 0, ArchitectProgress.MaxLevel);
        int required = RequiredLevel(signedIndex);
        string tech = RequiredTech(signedIndex);
        int cost = EntryCostCredits(signedIndex);
        int maxDepth = MaxDepthSigned(level);

        if (creativeMode)
        {
            return new ArchitectGateResult(
                true,
                AttractorGateDenialReason.None,
                required,
                tech,
                cost,
                maxDepth,
                "ДОПУСК (креатив): гейт снят, внутри непонятно что происходит",
                CreativeWarning,
                true,
                false);
        }

        if (!progress.HasArchitectLicense)
        {
            return Denied(
                AttractorGateDenialReason.ArchitectLicenseMissing,
                required,
                tech,
                cost,
                maxDepth,
                "ОТКАЗ: нет ранга Архитектора — сначала получите лицензию Архитектора");
        }

        if (level == 0)
        {
            return Denied(
                AttractorGateDenialReason.ArchitectLevelTooLow,
                required,
                tech,
                cost,
                maxDepth,
                "ОТКАЗ: уровень развития Архитектора " + level.ToString(CultureInfo.InvariantCulture)
                    + " ниже требуемого " + required.ToString(CultureInfo.InvariantCulture));
        }

        if (level < required)
        {
            return Denied(
                AttractorGateDenialReason.DepthLocked,
                required,
                tech,
                cost,
                maxDepth,
                "ОТКАЗ: глубина " + index.ToString() + " закрыта — нужен уровень Архитектора "
                    + required.ToString(CultureInfo.InvariantCulture));
        }

        if (progress.ResearchPoints < cost)
        {
            return Denied(
                AttractorGateDenialReason.ResearchPointsInsufficient,
                required,
                tech,
                cost,
                maxDepth,
                "ОТКАЗ: не хватает очков Архитектора: нужно " + cost.ToString(CultureInfo.InvariantCulture)
                    + ", есть " + Math.Max(0L, progress.ResearchPoints).ToString(CultureInfo.InvariantCulture));
        }

        return new ArchitectGateResult(
            true,
            AttractorGateDenialReason.None,
            required,
            tech,
            cost,
            maxDepth,
            "ДОПУСК: индекс " + index.ToString() + " · уровень Архитектора " + level.ToString(CultureInfo.InvariantCulture)
                + " · вход " + cost.ToString(CultureInfo.InvariantCulture) + " оч.",
            HardcoreWarning,
            false,
            true);
    }

    private static ArchitectGateResult Denied(
        AttractorGateDenialReason reason,
        int required,
        string tech,
        int cost,
        int maxDepth,
        string message)
        => new(false, reason, required, tech, cost, maxDepth, message, HardcoreWarning, false, true);
}

/// <summary>Оценка маршрута/риска до Аттрактора для карточки и предупреждений UI.</summary>
/// <param name="Allowed">Разрешён ли вход.</param>
/// <param name="Risk">Суммарный риск 0…1.</param>
/// <param name="Jumps">Оценка числа прыжков.</param>
/// <param name="EtaSeconds">Оценка времени, с.</param>
/// <param name="EntryCostCredits">Стоимость входа, оч.</param>
/// <param name="Warning">Предупреждение.</param>
public readonly record struct AttractorTravelEstimate(
    bool Allowed,
    double Risk,
    int Jumps,
    double EtaSeconds,
    int EntryCostCredits,
    string Warning);

/// <summary>Детерминированная оценка маршрута к Аттрактору (без изменения мира).</summary>
public static class AttractorRouteEstimator
{
    /// <summary>Оценивает маршрут и риск по узлу, прогрессу и режиму.</summary>
    /// <param name="node">Аттрактор.</param>
    /// <param name="progress">Прогресс Архитектора.</param>
    /// <param name="creativeMode">Креативный режим.</param>
    /// <returns>Оценка маршрута/риска.</returns>
    public static AttractorTravelEstimate Estimate(AttractorNode node, ArchitectProgress progress, bool creativeMode = false)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(progress);
        ArchitectGateResult gate = ArchitectGate.Evaluate(progress, node.SignedIndex, creativeMode);
        double anomalyRisk = 0.0;
        for (int i = 0; i < node.Anomalies.Count; i++)
        {
            anomalyRisk += AttractorAnomalyCatalog.Get(node.Anomalies[i]).Risk * 0.1;
        }

        double risk = Math.Round(Math.Clamp(node.RiskEstimate + anomalyRisk, 0.0, 0.99), 3);
        int jumps = 1 + (node.Index.Ordinal / 32);
        double eta = Math.Round((jumps * 25.0) + (node.Index.Ordinal * 1.8), 1);
        return new AttractorTravelEstimate(
            gate.Allowed,
            creativeMode ? Math.Round(risk * 0.5, 3) : risk,
            jumps,
            eta,
            gate.EntryCostCredits,
            creativeMode ? ArchitectGate.CreativeWarning : gate.Warning);
    }
}

/// <summary>Итог одного захода в Аттрактор (данные для правил спидраннера и сохранения).</summary>
public sealed class AttractorRunResult
{
    /// <summary>Знаковый индекс −1…−256.</summary>
    public int SignedIndex { get; set; }

    /// <summary>Время захода, с.</summary>
    public double ElapsedSeconds { get; set; }

    /// <summary>Число смертей.</summary>
    public int Deaths { get; set; }

    /// <summary>Достигнутая глубина (знаковый индекс).</summary>
    public int DepthReached { get; set; }

    /// <summary>Собранные кредиты лута.</summary>
    public long LootCredits { get; set; }

    /// <summary>Очищено аномалий.</summary>
    public int AnomaliesCleared { get; set; }

    /// <summary>Режим захода.</summary>
    public AttractorMode Mode { get; set; } = AttractorMode.Hardcore;

    /// <summary>Заход завершён (не прерван).</summary>
    public bool IsCompleted { get; set; }

    /// <summary>Заход без смертей (хардкор, завершён, 0 смертей).</summary>
    public bool IsNoDeath => Mode == AttractorMode.Hardcore && IsCompleted && Deaths == 0;

    /// <summary>Возвращает нормализованную копию захода.</summary>
    public AttractorRunResult Clamped()
        => new()
        {
            SignedIndex = Math.Clamp(SignedIndex, -AttractorIndex.Count, -1),
            ElapsedSeconds = double.IsFinite(ElapsedSeconds) ? Math.Clamp(ElapsedSeconds, 0.0, 86_400.0) : 0.0,
            Deaths = Math.Clamp(Deaths, 0, 9999),
            DepthReached = Math.Clamp(DepthReached, -AttractorIndex.Count, 0),
            LootCredits = Math.Clamp(LootCredits, 0L, 1_000_000_000L),
            AnomaliesCleared = Math.Clamp(AnomaliesCleared, 0, 64),
            Mode = Mode == AttractorMode.Creative ? AttractorMode.Creative : AttractorMode.Hardcore,
            IsCompleted = IsCompleted,
        };
}

/// <summary>Итог проверки захода правилами хардкорного спидраннерского контура.</summary>
/// <param name="Accepted">Принят ли заход.</param>
/// <param name="CountsForRecords">Идёт ли в рекорды.</param>
/// <param name="CountsForAchievements">Идёт ли в достижения.</param>
/// <param name="Message">Сообщение для UI.</param>
public readonly record struct AttractorRunOutcome(
    bool Accepted,
    bool CountsForRecords,
    bool CountsForAchievements,
    string Message);

/// <summary>
/// Правила хардкорного спидраннерского контура Аттракторов: рекорды и достижения
/// начисляются только в хардкоре; креативные заходы безопасны для сохранений, но
/// не считаются рекордами.
/// </summary>
public static class AttractorSpeedrunRules
{
    /// <summary>Список модификаторов хардкора для UI/доки.</summary>
    public static IReadOnlyList<string> Modifiers { get; } = Array.AsReadOnly(new[]
    {
        "без автосохранения внутри Аттрактора",
        "без масштабирования сложности под игрока",
        "смерть отбрасывает к входу и обнуляет заход без смертей",
        "рекорды и ачивки — только в хардкоре и только завершённые заходы",
        "креатив снимает гейт, но не даёт рекордов",
    });

    /// <summary>Проверяет заход по правилам контура.</summary>
    /// <param name="result">Итог захода.</param>
    /// <returns>Решение о зачёте и сообщение.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="result"/> равен <see langword="null"/>.</exception>
    public static AttractorRunOutcome Evaluate(AttractorRunResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (!AttractorIndex.TryFromSigned(result.SignedIndex, out AttractorIndex index))
        {
            return new AttractorRunOutcome(false, false, false, "ОТКАЗ: некорректный индекс Аттрактора");
        }

        if (result.Mode == AttractorMode.Creative)
        {
            return new AttractorRunOutcome(true, false, false, "КРЕАТИВ: заход сохранён как безопасный, рекорды и ачивки не начислены");
        }

        if (!result.IsCompleted)
        {
            return new AttractorRunOutcome(false, false, false, "ЗАХОД НЕ ЗАВЕРШЁН: рекорд не записан");
        }

        if (!double.IsFinite(result.ElapsedSeconds) || result.ElapsedSeconds <= 0.0)
        {
            return new AttractorRunOutcome(false, false, false, "ОТКАЗ: некорректное время захода");
        }

        if (result.Deaths < 0 || result.AnomaliesCleared < 0)
        {
            return new AttractorRunOutcome(false, false, false, "ОТКАЗ: отрицательные счётчики захода");
        }

        string suffix = result.Deaths == 0 ? " · без смертей" : " · смертей: " + result.Deaths.ToString(CultureInfo.InvariantCulture);
        return new AttractorRunOutcome(
            true,
            true,
            true,
            "ХАРДКОР-ЗАХОД ПРИНЯТ: −" + index.Ordinal.ToString(CultureInfo.InvariantCulture)
                + " за " + result.ElapsedSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " с" + suffix);
    }
}
