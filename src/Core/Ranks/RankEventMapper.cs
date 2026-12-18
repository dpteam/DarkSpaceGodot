using System;

namespace DarkSpace.Core.Ranks;

/// <summary>
/// Мост между реальными событиями мира (полёт, торговля, исследование, достижения) и
/// событиями модуля знаков отличия <see cref="RankEventKind"/>.
/// </summary>
/// <remarks>
/// <para>
/// Маппер — чистые данные без движка, системных часов и случайности: игровая секунда и величины
/// приходят от вызывающей стороны. Он не читает снимки мира напрямую, чтобы ядро рангов
/// не зависело от подсистемы симуляции.
/// </para>
/// <para>
/// Часть событий полёт пишет напрямую из дельт снимка (торговля, прыжки, посадки, стыковки,
/// диковинки). Такие виды перечислены в <see cref="IsObservedDirectly"/>: события достижений
/// для них повторно не начисляются, иначе счётчики удваивались бы.
/// </para>
/// </remarks>
public static class RankEventMapper
{
    /// <summary>
    /// События, которые интеграция полёта пишет напрямую из снимков мира; дублирование через
    /// достижения для них запрещено.
    /// </summary>
    /// <param name="kind">Проверяемое событие.</param>
    /// <returns><see langword="true"/>, если вид уже наблюдается напрямую.</returns>
    public static bool IsObservedDirectly(RankEventKind kind) => kind is
        RankEventKind.TradeDealClosed
        or RankEventKind.TradeProfitEarned
        or RankEventKind.PlanetCharted
        or RankEventKind.SystemVisited
        or RankEventKind.PlanetLanded
        or RankEventKind.CurioDiscovered
        or RankEventKind.MegaStationDocked;

    /// <summary>Закрытая торговая сделка (один товар в сделке).</summary>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public static RankEvent TradeDealClosed(long gameSecond)
        => new(RankEventKind.TradeDealClosed, 1, gameSecond);

    /// <summary>Торговая прибыль в кредитах (счётчик события измеряется в кредитах).</summary>
    /// <param name="credits">Прибыль в кредитах; отрицательные и нечисловые значения дают 0.</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public static RankEvent TradeProfit(double credits, long gameSecond)
        => new(RankEventKind.TradeProfitEarned, ProfitUnits(credits), gameSecond);

    /// <summary>Посещённая звёздная система (прыжок между системами/галактиками).</summary>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public static RankEvent SystemVisited(long gameSecond)
        => new(RankEventKind.SystemVisited, 1, gameSecond);

    /// <summary>Посадка на планету.</summary>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public static RankEvent PlanetLanded(long gameSecond)
        => new(RankEventKind.PlanetLanded, 1, gameSecond);

    /// <summary>Планета нанесена на карту (например, планета-аномалия диковинки).</summary>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public static RankEvent PlanetCharted(long gameSecond)
        => new(RankEventKind.PlanetCharted, 1, gameSecond);

    /// <summary>Открыта диковинка.</summary>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public static RankEvent CurioDiscovered(long gameSecond)
        => new(RankEventKind.CurioDiscovered, 1, gameSecond);

    /// <summary>Стыковка с мегастанцией (в том числе 3D-хаб станции).</summary>
    /// <param name="gameSecond">Игровая секунда события.</param>
    public static RankEvent MegaStationDocked(long gameSecond)
        => new(RankEventKind.MegaStationDocked, 1, gameSecond);

    /// <summary>
    /// Переводит открытое достижение в событие рангов через <see cref="RankBadgeDefinition.LinkedAchievementId"/>.
    /// </summary>
    /// <param name="achievementId">Идентификатор достижения (может быть пустым).</param>
    /// <param name="gameSecond">Игровая секунда события.</param>
    /// <returns>Событие рангов или <see langword="null"/>, если достижение не связано со знаком.</returns>
    public static RankEvent? Achievement(string? achievementId, long gameSecond)
    {
        RankEventKind? kind = AchievementEventKind(achievementId);
        return kind is { } value ? new RankEvent(value, 1, gameSecond) : null;
    }

    /// <summary>
    /// Возвращает вид события рангов, связанный с достижением, или <see langword="null"/>.
    /// </summary>
    /// <param name="achievementId">Идентификатор достижения (может быть пустым).</param>
    public static RankEventKind? AchievementEventKind(string? achievementId)
    {
        if (string.IsNullOrEmpty(achievementId))
        {
            return null;
        }

        for (int i = 0; i < RankBadgeCatalog.Count; i++)
        {
            RankBadgeDefinition definition = RankBadgeCatalog.All[i];
            if (string.Equals(definition.LinkedAchievementId, achievementId, StringComparison.Ordinal))
            {
                return definition.EventKind;
            }
        }

        return null;
    }

    /// <summary>
    /// Преобразует прибыль в кредитах в приращение счётчика события с защитой от переполнения.
    /// </summary>
    /// <param name="credits">Прибыль в кредитах.</param>
    /// <returns>Целые кредиты в границах одного события; 0 для нечисловых и неположительных величин.</returns>
    public static long ProfitUnits(double credits)
    {
        if (!double.IsFinite(credits) || credits < 1.0)
        {
            return 0L;
        }

        if (credits >= RankLimits.MaxEventAmount)
        {
            return RankLimits.MaxEventAmount;
        }

        return (long)Math.Floor(credits);
    }
}