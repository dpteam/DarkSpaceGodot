namespace DarkSpace.Core.Rewards;

// 314ZD3C: хардкор, спидран и испытания на выносливость. Записи не входят в платину
// и проверяются теми же детерминированными рейсовыми метриками, что и основные достижения.
public static partial class AchievementCatalog
{
    private static AchievementDefinition[] BuildHardcore()
    {
        return new[]
        {
            Def(
                "hc_clean_sweep_10",
                "Стальная зачистка",
                "Десять контрактов за одну смену и ни одного провала. Архитектор считает это статистической ошибкой.",
                AchievementTier.Gold,
                "♖",
                AchievementCategory.Hardcore,
                TitleReward("title_steel_sweep", "Стальной зачистчик", "Титул для тех, кто закрывает смену без осечек."),
                "10+ контрактов за смену без провалов",
                Run(AchievementMetric.RunMissionsCompleted, 10),
                Run(AchievementMetric.RunMissionsFailed, 0, AchievementComparison.AtMost)),
            Def(
                "hc_marathon_7200",
                "Марафон 314",
                "Два часа в одной смене. Кофе кончился, терпение — нет, а пустота начала уважать.",
                AchievementTier.Legendary,
                "⛰",
                AchievementCategory.Hardcore,
                FrameReward("frame_marathon", "Рамка марафонца", "Рамка для тех, кто живёт в рейсе дольше, чем на станции."),
                "Закрыть смену длиной 7200+ с",
                Run(AchievementMetric.RunElapsedSeconds, 7200)),
            DefSecret(
                "hc_zero_refuel",
                "Бак как обещание",
                "Смена закрыта с результатом и без единого кредита на заправку. Топливо поверило в вас больше, чем вы.",
                AchievementTier.Gold,
                "⛽",
                AchievementCategory.Hardcore,
                TitleReward("title_dry_tank", "Сухой бак", "Титул для тех, кто доказывает, что топливо — это концепция."),
                "Закрыть смену с результатом без заправки",
                Run(AchievementMetric.RunZeroRefuel, 1)),
            Def(
                "hc_sprint_quota_300",
                "Спринт до квоты",
                "Квота выполнена за пять минут. Диспетчер не успел дописать введение к вашему отчёту.",
                AchievementTier.Legendary,
                "⛷",
                AchievementCategory.Hardcore,
                FrameReward("frame_sprinter", "Рамка спринтера", "Рамка для тех, кто читает таймер быстрее контракта."),
                "Выполнить квоту за 300 с или быстрее",
                Run(AchievementMetric.RunQuotaMet, 1),
                Run(AchievementMetric.RunElapsedSeconds, 300, AchievementComparison.AtMost)),
            Def(
                "hc_no_fail_5",
                "Пять без единой осечки",
                "Пять контрактов за смену и ни одного провала. Даже мелкий шрифт не нашёл, что возразить.",
                AchievementTier.Silver,
                "⛑",
                AchievementCategory.Hardcore,
                RecordReward("record_no_fail_five", "Пять без осечек", "Запись в журнале: 5 контрактов за смену без провалов."),
                "5 контрактов за смену без провалов",
                Run(AchievementMetric.RunMissionsCompleted, 5),
                Run(AchievementMetric.RunMissionsFailed, 0, AchievementComparison.AtMost)),
            Def(
                "hc_jumps_run_10",
                "Прыжковый марафон",
                "Десять прыжков за одну смену. Навигатор уже просит отпуск, а вы всё ещё ищете короткий путь.",
                AchievementTier.Gold,
                "⛵",
                AchievementCategory.Hardcore,
                TitleReward("title_jump_master", "Мастер прыжков", "Титул для тех, кто считает гиперпрыжок обычным шагом."),
                "Совершить 10 прыжков за смену",
                Run(AchievementMetric.RunJumpsMade, 10)),
            Def(
                "hc_landings_run_5",
                "Посадочный конвейер",
                "Пять посадок за смену. Колёса ещё не остыли, а вы уже снова в небе.",
                AchievementTier.Gold,
                "⛳",
                AchievementCategory.Hardcore,
                RecordReward("record_landing_conveyor", "Посадочный конвейер", "Запись в журнале: 5 посадок за одну смену."),
                "Совершить 5 посадок за смену",
                Run(AchievementMetric.RunLandings, 5)),
            Def(
                "hc_combat_run_5",
                "Один против всех",
                "Пять побед в бою за смену. Пираты уже спрашивают у диспетчера, есть ли у вас перерыв.",
                AchievementTier.Legendary,
                "⛺",
                AchievementCategory.Hardcore,
                TitleReward("title_arena_veteran", "Ветеран арены", "Титул для тех, кто выходит из боя только по расписанию."),
                "Одержать 5 побед за смену",
                Run(AchievementMetric.RunCombatWins, 5)),
            Def(
                "hc_clean_streak_100",
                "Стальная серия",
                "Сто чистых смен подряд. Бухгалтерия сдалась и повесила ваш портрет в отделе сверок.",
                AchievementTier.Legendary,
                "♚",
                AchievementCategory.Hardcore,
                FrameReward("frame_steel_streak", "Рамка стальной серии", "Рамка для тех, у кого слово твёрже корпуса."),
                "100 чистых смен подряд",
                Stat(AchievementMetric.CleanRunStreakBest, 100)),
            Def(
                "hc_deep_credits_10000",
                "Глубокий рейс",
                "Десять тысяч кредитов за одну смену. Это уже не подработка, а отдельная экономика.",
                AchievementTier.Legendary,
                "♕",
                AchievementCategory.Hardcore,
                TitleReward("title_deep_runner", "Глубокий рейс", "Титул для тех, кто приносит домой целую бухгалтерию."),
                "Заработать 10 000 кр. за смену",
                Run(AchievementMetric.RunEarnedCredits, 10000)),
        };
    }
}