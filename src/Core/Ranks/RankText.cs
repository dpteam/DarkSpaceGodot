using System;

namespace DarkSpace.Core.Ranks;

/// <summary>Русские подписи модуля знаков отличия и рангов для UI и критериев.</summary>
public static class RankText
{
    /// <summary>Название раздела каталога.</summary>
    /// <param name="category">Раздел.</param>
    public static string CategoryTitle(RankBadgeCategory category) => category switch
    {
        RankBadgeCategory.Wars => "Войны",
        RankBadgeCategory.Alliances => "Союзы",
        RankBadgeCategory.Discoveries => "Открытия",
        RankBadgeCategory.Trade => "Торговля",
        RankBadgeCategory.Exploration => "Исследование",
        RankBadgeCategory.Combat => "Бой",
        RankBadgeCategory.Religion => "Религия",
        RankBadgeCategory.Coop => "Кооперация",
        RankBadgeCategory.Attractors => "Аттракторы",
        RankBadgeCategory.MegaStations => "Мегастанции",
        RankBadgeCategory.Special => "Особые",
        _ => "Прочее",
    };

    /// <summary>Короткое название раздела для вкладок 640×480.</summary>
    /// <param name="category">Раздел.</param>
    public static string CategoryShortTitle(RankBadgeCategory category) => category switch
    {
        RankBadgeCategory.Wars => "Войны",
        RankBadgeCategory.Alliances => "Союзы",
        RankBadgeCategory.Discoveries => "Откр.",
        RankBadgeCategory.Trade => "Торг.",
        RankBadgeCategory.Exploration => "Иссл.",
        RankBadgeCategory.Combat => "Бой",
        RankBadgeCategory.Religion => "Рел.",
        RankBadgeCategory.Coop => "Кооп",
        RankBadgeCategory.Attractors => "Аттр.",
        RankBadgeCategory.MegaStations => "Мега",
        RankBadgeCategory.Special => "Особ.",
        _ => "Проч.",
    };

    /// <summary>Название критерия (события) для строки прогресса.</summary>
    /// <param name="kind">Событие.</param>
    public static string EventTitle(RankEventKind kind) => kind switch
    {
        RankEventKind.WarDeclared => "объявленные войны",
        RankEventKind.WarWon => "победы в войнах",
        RankEventKind.AllianceFormed => "заключённые союзы",
        RankEventKind.TreatyHonored => "соблюдённые договоры",
        RankEventKind.DiscoveryMade => "сделанные открытия",
        RankEventKind.CurioDiscovered => "открытые диковинки",
        RankEventKind.ArtifactRecovered => "найденные артефакты",
        RankEventKind.TradeDealClosed => "закрытые торговые сделки",
        RankEventKind.TradeProfitEarned => "торговая прибыль, кр.",
        RankEventKind.ContrabandRun => "контрабандные рейсы",
        RankEventKind.PlanetCharted => "нанесённые на карту планеты",
        RankEventKind.SystemVisited => "посещённые звёздные системы",
        RankEventKind.PlanetLanded => "посадки на планеты",
        RankEventKind.PirateDefeated => "побеждённые пираты",
        RankEventKind.DuelWon => "победы в дуэлях",
        RankEventKind.BattleWon => "выигранные бои",
        RankEventKind.PilgrimageMade => "совершённые паломничества",
        RankEventKind.RitualPerformed => "проведённые обряды",
        RankEventKind.ConvertMade => "обращённые верующие",
        RankEventKind.CoopAssistGiven => "помощь напарникам",
        RankEventKind.CoopMissionCompleted => "совместные задания",
        RankEventKind.CoopRescueMade => "спасения напарников",
        RankEventKind.AttractorGalaxyVisited => "посещённые Аттракторы",
        RankEventKind.AttractorAnomalyFound => "найденные аномалии Аттракторов",
        RankEventKind.AttractorDeepCleared => "глубокие заходы в Аттракторы",
        RankEventKind.MegaStationDocked => "стыковки с мегастанциями",
        RankEventKind.MegaStationSecretFound => "найденные тайны мегастанций",
        RankEventKind.SharperTrick => "подлог или обман системы",
        RankEventKind.SectantAllied => "союз с сектантами",
        RankEventKind.SectantEradicated => "уничтожение сектантов",
        RankEventKind.CaptainPromoted => "признание капитаном",
        _ => "неизвестное событие",
    };

    /// <summary>Название вида косметической награды.</summary>
    /// <param name="kind">Вид награды.</param>
    public static string RewardKindTitle(RankRewardKind kind) => kind switch
    {
        RankRewardKind.BadgeTitle => "титул знака",
        RankRewardKind.RankTitle => "титул ранга",
        _ => "награда",
    };

    /// <summary>Подпись степени знака: «3 / 5» или «максимум».</summary>
    /// <param name="degree">Текущая степень.</param>
    /// <param name="maxDegree">Максимальная степень.</param>
    public static string DegreeLabel(int degree, int maxDegree)
    {
        int safeMax = maxDegree < 1 ? 1 : maxDegree;
        int safeDegree = Math.Clamp(degree, 0, safeMax);
        return safeDegree.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + " / "
            + safeMax.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
