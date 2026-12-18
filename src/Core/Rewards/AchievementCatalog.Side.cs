namespace DarkSpace.Core.Rewards;

// Побочные ветки: торговля, исследования и бой. Это дополнительные цели для тех,
// кому мало основных смен; для платины они не требуются.
public static partial class AchievementCatalog
{
    private static AchievementDefinition[] BuildSide()
    {
        return new[]
        {
            Def(
                "side_trade_deals_500",
                "Биржевой бродяга",
                "Пятьсот сделок. Рынок уже здоровается с вами по имени, а трюм — по тоннажу.",
                AchievementTier.Gold,
                "♢",
                AchievementCategory.Trade,
                RecordReward("record_trade_veteran", "Биржевой бродяга", "Запись в журнале: пятьсот торговых сделок."),
                "Совершить 500 торговых сделок",
                Stat(AchievementMetric.TradeDeals, 500)),
            Def(
                "side_commodities_10",
                "Весь каталог",
                "Десять разных товаров за карьеру. От продовольствия до ксено-артефактов — и всё это пахнет по-разному.",
                AchievementTier.Silver,
                "♥",
                AchievementCategory.Trade,
                TitleReward("title_commodity_completionist", "Коллекционер трюма", "Титул для тех, кто пробует рынок на вкус."),
                "Торговать 10 разными товарами",
                Stat(AchievementMetric.DistinctCommoditiesTraded, 10)),
            Def(
                "side_curiosities_30",
                "Каталог чудес",
                "Тридцать открытых диковинок. Ваша карта уже похожа на путеводитель по чужим ошибкам.",
                AchievementTier.Gold,
                "♡",
                AchievementCategory.Exploration,
                RecordReward("record_curiosity_catalog", "Каталог чудес", "Запись в журнале: тридцать открытых диковинок."),
                "Открыть 30 диковинок космоса",
                Stat(AchievementMetric.CuriositiesDiscovered, 30)),
            Def(
                "side_landings_50",
                "Посадочный журнал",
                "Пятьдесят посадок на чужие миры. Ни одной сломанной опоры — по крайней мере, в официальной версии.",
                AchievementTier.Gold,
                "♟",
                AchievementCategory.Exploration,
                TitleReward("title_landing_log", "Хранитель посадочного журнала", "Титул для тех, кто садится мягко и часто."),
                "Совершить 50 посадок",
                Stat(AchievementMetric.Landings, 50)),
            Def(
                "side_combat_50",
                "Ас пустоты",
                "Пятьдесят побед в бою. Пираты уже обходят вашу систему по карте, а не по звёздам.",
                AchievementTier.Legendary,
                "♘",
                AchievementCategory.Combat,
                FrameReward("frame_ace", "Рамка аса", "Рамка для тех, чей позывной знают без представления."),
                "Одержать 50 побед в бою",
                Stat(AchievementMetric.CombatWins, 50)),
            Def(
                "side_disasters_25",
                "Пожарный по призванию",
                "Двадцать пять пережитых бедствий. Реактор уже сдался и просто предупреждает из вежливости.",
                AchievementTier.Gold,
                "♗",
                AchievementCategory.Combat,
                TitleReward("title_firefighter", "Пожарный по призванию", "Титул для тех, кто тушит всё, включая панику."),
                "Пережить 25 бедствий",
                Stat(AchievementMetric.DisastersSurvived, 25)),
        };
    }
}