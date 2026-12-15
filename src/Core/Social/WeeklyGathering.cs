namespace DarkSpace.Core.Social;

/// <summary>Тематика недельной сходки.</summary>
public enum GatheringTheme
{
    /// <summary>Торговая сходка: рынок, трюм и прибыль.</summary>
    Trade = 0,

    /// <summary>Исследовательская сходка: разведка и чистые маршруты.</summary>
    Survey = 1,

    /// <summary>Дальний рейс: долгая смена и упорство.</summary>
    LongHaul = 2,
}

/// <summary>
/// Детерминированная «Сходка недели»: тема, цели, описание и косметическая награда.
/// </summary>
/// <param name="WeekNumber">Абсолютный номер недели от эпохи.</param>
/// <param name="IsoYear">ISO-год недели.</param>
/// <param name="IsoWeek">ISO-неделя в году.</param>
/// <param name="Code">Код сходки вида <c>СХ-2026-W51</c>.</param>
/// <param name="Seed">Детерминированный сид сходки от worldSeed, недели и кода.</param>
/// <param name="Theme">Тематика сходки.</param>
/// <param name="ThemeId">Строковый идентификатор темы (trade/survey/long-haul).</param>
/// <param name="ThemeTitle">Заголовок темы для UI.</param>
/// <param name="Title">Название сходки.</param>
/// <param name="ModifierTitle">Название тематического устава.</param>
/// <param name="Description">Шутливое описание в лоре Dark Space.</param>
/// <param name="TargetSystem">Целевая система.</param>
/// <param name="TargetPlanet">Целевая планета.</param>
/// <param name="TargetCommodity">Целевой товар.</param>
/// <param name="TargetCommodityId">Идентификатор целевого товара в каталоге.</param>
/// <param name="RewardGlyph">Символьный глиф награды.</param>
/// <param name="RewardTitle">Название награды.</param>
/// <param name="RewardDescription">Описание награды: косметика, запись и печать без силы и кредитов.</param>
public sealed record WeeklyGathering(
    int WeekNumber,
    int IsoYear,
    int IsoWeek,
    string Code,
    ulong Seed,
    GatheringTheme Theme,
    string ThemeId,
    string ThemeTitle,
    string Title,
    string ModifierTitle,
    string Description,
    string TargetSystem,
    string TargetPlanet,
    string TargetCommodity,
    int TargetCommodityId,
    string RewardGlyph,
    string RewardTitle,
    string RewardDescription)
{
    /// <summary>Есть ли штраф за пропуск недели (всегда <see langword="false"/>: сходка не сгорает).</summary>
    public const bool PenaltyForMissedWeek = false;

    /// <summary>Текст-напоминание, что награду можно догнать позже.</summary>
    public const string CatchUpNote = "Сходка не сгорает: сыграть её и получить награду можно в любой день.";

    /// <summary>Доступно ли догнать награду позже (всегда <see langword="true"/>).</summary>
    public bool IsCatchUpAvailable => true;
}
