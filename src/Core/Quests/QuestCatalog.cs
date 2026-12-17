using System;
using System.Collections.Generic;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;

namespace DarkSpace.Core.Quests;

/// <summary>
/// Каталог заданий и активностей Phase 1: все типы (сюжет, побочные, личные, фракционные,
/// религия, расследования, разведка, доставка, эскорт, охота, спасение, ремонт, дипломатия,
/// крафт, кулинария, торговля, археология, исследование, гонки, сезонные события).
/// </summary>
/// <remarks>
/// Каталог — чистые данные без зависимости от движка и UI-фреймворков и без системных часов. Все определения
/// детерминированы; генератор лишь выбирает и форматирует их по сидам и условиям контекста.
/// Существующие контракты «Смены» (модуль Simulation.Missions) не затрагиваются.
/// </remarks>
public static class QuestCatalog
{
    private static readonly QuestDefinition[] Definitions = Build();
    private static readonly Dictionary<string, QuestDefinition> Index = BuildIndex();

    /// <summary>Все определения каталога.</summary>
    public static IReadOnlyList<QuestDefinition> All => Definitions;

    /// <summary>Находит определение по id или <see langword="null"/>.</summary>
    /// <param name="id">Id определения.</param>
    public static QuestDefinition? Get(string? id)
        => !string.IsNullOrEmpty(id) && Index.TryGetValue(id, out QuestDefinition? definition) ? definition : null;

    /// <summary>Все определения заданного типа.</summary>
    /// <param name="type">Тип задания.</param>
    public static List<QuestDefinition> ByType(QuestType type)
    {
        var result = new List<QuestDefinition>();
        for (int i = 0; i < Definitions.Length; i++)
        {
            if (Definitions[i].Type == type)
            {
                result.Add(Definitions[i]);
            }
        }

        return result;
    }

    /// <summary>Все определения заданной категории журнала.</summary>
    /// <param name="kind">Категория журнала.</param>
    public static List<QuestDefinition> ByKind(QuestKind kind)
    {
        var result = new List<QuestDefinition>();
        for (int i = 0; i < Definitions.Length; i++)
        {
            if (Definitions[i].Kind == kind)
            {
                result.Add(Definitions[i]);
            }
        }

        return result;
    }

    /// <summary>Проверяет целостность каталога и цепочек; возвращает список проблем (пусто — всё верно).</summary>
    public static IReadOnlyList<string> Validate()
    {
        var issues = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Definitions.Length; i++)
        {
            QuestDefinition definition = Definitions[i];
            if (!seen.Add(definition.Id))
            {
                issues.Add("Дублирующийся id определения: " + definition.Id);
            }

            if (definition.Objectives is null || definition.Objectives.Count == 0)
            {
                issues.Add("Нет целей у задания: " + definition.Id);
            }
            else
            {
                var objectiveIds = new HashSet<string>(StringComparer.Ordinal);
                for (int j = 0; j < definition.Objectives.Count; j++)
                {
                    if (!objectiveIds.Add(definition.Objectives[j].Id))
                    {
                        issues.Add("Дублирующаяся цель " + definition.Objectives[j].Id + " в " + definition.Id);
                    }
                }
            }

            if (definition.Choices is not null && definition.Choices.Count > 0)
            {
                var choiceIds = new HashSet<string>(StringComparer.Ordinal);
                for (int j = 0; j < definition.Choices.Count; j++)
                {
                    if (!choiceIds.Add(definition.Choices[j].Id))
                    {
                        issues.Add("Дублирующийся выбор " + definition.Choices[j].Id + " в " + definition.Id);
                    }
                }
            }

            if (definition.Type == QuestType.PersonalNpc && definition.Kind != QuestKind.Personal)
            {
                issues.Add("Личное поручение должно иметь категорию Personal: " + definition.Id);
            }
        }

        for (int t = 0; t < QuestTypes.All.Length; t++)
        {
            if (ByType(QuestTypes.All[t]).Count == 0)
            {
                issues.Add("В каталоге нет ни одного задания типа " + QuestTypes.All[t] + ".");
            }
        }

        foreach (QuestChainDefinition chain in QuestChainCatalog.All)
        {
            var chapterIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < chain.Chapters.Count; i++)
            {
                QuestChapterDefinition chapter = chain.Chapters[i];
                if (!chapterIds.Add(chapter.Id))
                {
                    issues.Add("Дублирующаяся глава " + chapter.Id + " в цепочке " + chain.Id);
                }

                for (int q = 0; q < chapter.QuestIds.Count; q++)
                {
                    if (Get(chapter.QuestIds[q]) is null)
                    {
                        issues.Add("Глава " + chapter.Id + " ссылается на несуществующее задание " + chapter.QuestIds[q]);
                    }
                }
            }

            for (int i = 0; i < chain.Chapters.Count; i++)
            {
                QuestChapterDefinition chapter = chain.Chapters[i];
                for (int n = 0; n < chapter.NextChapterIds.Count; n++)
                {
                    if (!chapterIds.Contains(chapter.NextChapterIds[n]))
                    {
                        issues.Add("Глава " + chapter.Id + " ссылается на несуществующую следующую главу " + chapter.NextChapterIds[n]);
                    }
                }

                for (int b = 0; b < chapter.Branches.Count; b++)
                {
                    string next = chapter.Branches[b].NextChapterId;
                    if (next.Length > 0 && !chapterIds.Contains(next))
                    {
                        issues.Add("Ветка " + chapter.Branches[b].Id + " ссылается на несуществующую главу " + next);
                    }
                }
            }
        }

        return issues;
    }

    private static Dictionary<string, QuestDefinition> BuildIndex()
    {
        var map = new Dictionary<string, QuestDefinition>(StringComparer.Ordinal);
        for (int i = 0; i < Definitions.Length; i++)
        {
            map[Definitions[i].Id] = Definitions[i];
        }

        return map;
    }

    private static QuestDefinition StoryEchoSignal() => new()
    {
        Id = "story-echo-signal",
        Title = "Эхо Архитектора",
        Summary = "Расследовать повторяющийся сигнал на орбитальных руинах.",
        Description = "Маяк на древних руинах передаёт один и тот же фрагмент чертежа. Снимите сигнал и найдите источник раньше, чем за дело возьмутся другие.",
        Lore = "Великий Архитектор не отвечает на молитвы. Но эхо его чертежей иногда отвечает само.",
        Type = QuestType.Story,
        Kind = QuestKind.Story,
        Difficulty = 25,
        RecommendedLevel = 1,
        ChainId = "ark-echo",
        ChapterIndex = 1,
        Marker = new QuestMarker { LocationId = "ruin-beacon-01", LocationName = "Орбитальные руины", LocationKind = QuestLocationKind.Ruin, AnchorKey = "system:0/ruin:beacon-01", Label = "Маяк руин", StreamRadiusMeters = 6000.0, HasLocalPosition = true },
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "scan-echo", Kind = QuestObjectiveKind.Scan, Description = "Снять сигнал маяка", TargetId = "ruin-beacon-echo", TargetName = "Маяк руин", RequiredCount = 1, LocationHint = "орбита руин" },
            new QuestObjectiveDefinition { Id = "investigate-log", Kind = QuestObjectiveKind.Investigate, Description = "Найти журнал маяка", TargetId = "beacon-log", RequiredCount = 1, Optional = true },
        },
        Rewards = new QuestReward
        {
            Credits = 600,
            Reputation = { new QuestReputationDelta { Faction = FactionId.GreatArchitectCult, Amount = 8 } },
            Items = { new QuestItemStack { ItemId = "echo-fragment", Quantity = 1 } },
            UnlockId = "ark-echo-2",
            Title = "Слушающий Эхо",
        },
        Penalty = new QuestPenalty { Credits = 150, Reputation = { new QuestReputationDelta { Faction = FactionId.GreatArchitectCult, Amount = -4 } }, Description = "Сигнал затихнет, а Приход спишет расходы на вас." },
        DeadlineSeconds = 720.0,
        Risk = QuestRiskLevel.Low,
        Culture = QuestCulture.Devout,
        Faith = QuestFaith.Architect,
        Hooks = new QuestHooks
        {
            MarkovTag = "quest.story.echo",
            MarkovEmotion = "awe",
            TtsText = "Эхо Архитектора не отвечает на молитвы. Но оно отвечает на правильный вопрос.",
            DiaryEntry = "Сигнал с руин оказался фрагментом чертежа. Кто-то ждал, что я его услышу.",
            MediaHeadline = "Пилот снял загадочный сигнал с орбитальных руин",
            AchievementId = "quest-story-echo",
        },
    };

    private static QuestDefinition StoryPilgrimRoad() => new()
    {
        Id = "story-pilgrim-road",
        Title = "Приход к Разрыву",
        Summary = "Донести реликвию Прихода до храма — или оставить её себе.",
        Description = "Паломники Прихода просят сопроводить реликвию в храм на орбите. По дороге становится ясно, что реликвия важнее, чем кажется.",
        Lore = "Приход учит: реликвия — это не вещь, а вопрос, который вещь задаёт.",
        Type = QuestType.Story,
        Kind = QuestKind.Story,
        Difficulty = 35,
        RecommendedLevel = 1,
        ChainId = "ark-echo",
        ChapterIndex = 2,
        Marker = new QuestMarker { LocationId = "temple-ark", LocationName = "Храм Прихода", LocationKind = QuestLocationKind.Temple, AnchorKey = "system:0/station:temple-ark", Label = "Храм Прихода", StreamRadiusMeters = 4500.0, HasLocalPosition = true },
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "collect-relic", Kind = QuestObjectiveKind.Collect, Description = "Забрать реликвию у паломников", TargetId = "ark-relic", TargetName = "Реликвия Прихода", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "deliver-relic", Kind = QuestObjectiveKind.Deliver, Description = "Доставить реликвию в храм", TargetId = "ark-relic", TargetName = "Храм Прихода", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "talk-priest", Kind = QuestObjectiveKind.Talk, Description = "Поговорить со жрецом", TargetId = "temple-priest", Optional = true },
        },
        Rewards = new QuestReward
        {
            Credits = 450,
            Reputation = { new QuestReputationDelta { Faction = FactionId.GreatArchitectCult, Amount = 6 } },
            Items = { new QuestItemStack { ItemId = "pilgrim-blessing", Quantity = 1 } },
        },
        Penalty = new QuestPenalty { Reputation = { new QuestReputationDelta { Faction = FactionId.GreatArchitectCult, Amount = -6 } }, Description = "Приход запомнит, кто не дошёл до храма." },
        Choices =
        {
            new QuestChoiceDefinition
            {
                Id = "help",
                Label = "Помочь паломникам",
                Description = "Отнести реликвию в храм.",
                BranchId = "help",
                Consequence = new QuestConsequence
                {
                    Reputation = { new QuestReputationDelta { Faction = FactionId.GreatArchitectCult, Amount = 10 } },
                    RelationDelta = 15,
                    ReligionDelta = 10,
                    Flag = "ark-helped",
                    NextQuestId = "story-dark-rift",
                    MediaHeadline = "Пилигримы благодарят пилота за возвращённую реликвию",
                    DiaryEntry = "Реликвия вернулась в храм. Жрецы смотрят на Разрыв иначе.",
                    Summary = "Реликвия в храме.",
                },
            },
            new QuestChoiceDefinition
            {
                Id = "keep",
                Label = "Оставить реликвию себе",
                Description = "Продать или сохранить реликвию. Приход будет недоволен.",
                BranchId = "keep",
                Consequence = new QuestConsequence
                {
                    CreditsDelta = 400,
                    Reputation = { new QuestReputationDelta { Faction = FactionId.GreatArchitectCult, Amount = -8 } },
                    RelationDelta = -10,
                    ReligionDelta = -8,
                    Flag = "ark-kept",
                    NextQuestId = "story-dark-rift",
                    MediaHeadline = "Реликвия Прихода исчезла по дороге к храму",
                    DiaryEntry = "Реликвия осталась у меня. Жрецы молчат, но смотрят.",
                    Summary = "Реликвия осталась у пилота.",
                },
            },
        },
        DeadlineSeconds = 840.0,
        Risk = QuestRiskLevel.Medium,
        Culture = QuestCulture.Devout,
        Faith = QuestFaith.Architect,
        Hooks = new QuestHooks
        {
            MarkovTag = "quest.story.pilgrim",
            MarkovEmotion = "reverent",
            TtsText = "Реликвия не тяжелее совести. Обычно.",
            DiaryEntry = "Паломники Прихода доверили мне реликвию. Это или честь, или проверка.",
            MediaHeadline = "Приход ищет пилота для сопровождения реликвии",
            AchievementId = "quest-story-pilgrim",
        },
    };

    private static QuestDefinition StoryDarkRift() => new()
    {
        Id = "story-dark-rift",
        Title = "Тёмный Разрыв",
        Summary = "Добраться до разлома, снять данные и удержать маяки.",
        Description = "Сигнал ведёт к Тёмному Разрыву. Приборы фиксируют аномалию, а рядом кружат те, кто хочет закрыть её первыми.",
        Lore = "Тёмный Разрыв не злится и не милосерден. Он просто открыт.",
        Type = QuestType.Story,
        Kind = QuestKind.Story,
        Difficulty = 55,
        RecommendedLevel = 2,
        ChainId = "ark-echo",
        ChapterIndex = 3,
        Marker = new QuestMarker { LocationId = "dark-rift-01", LocationName = "Тёмный Разрыв", LocationKind = QuestLocationKind.DeepSpace, AnchorKey = "system:0/anomaly:dark-rift", Label = "Тёмный Разрыв", StreamRadiusMeters = 9000.0, HasLocalPosition = true },
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "survey-rift", Kind = QuestObjectiveKind.Scan, Description = "Просканировать Тёмный Разрыв", TargetId = "dark-rift-core", TargetName = "Тёмный Разрыв", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "defend-beacon", Kind = QuestObjectiveKind.Defend, Description = "Удержать маяки от диверсантов", TargetId = "rift-beacon", TargetName = "Маяк Разрыва", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "escort-surveyor", Kind = QuestObjectiveKind.Escort, Description = "Вывести научную группу из зоны", TargetId = "surveyor-team", Optional = true },
        },
        Rewards = new QuestReward
        {
            Credits = 900,
            Reputation = { new QuestReputationDelta { Faction = FactionId.OrderOfKeepers, Amount = 8 } },
            Items = { new QuestItemStack { ItemId = "rift-telemetry", Quantity = 1 } },
            UnlockId = "ark-echo-4",
        },
        Penalty = new QuestPenalty { Credits = 200, RelationDelta = -5, WantedDelta = 1, Description = "Данные утеряны, а патруль заподозрил пилота в диверсии." },
        Choices =
        {
            new QuestChoiceDefinition
            {
                Id = "seal",
                Label = "Запечатать разрыв",
                Description = "Стабилизировать маяки и закрыть трещину.",
                BranchId = "seal",
                Consequence = new QuestConsequence
                {
                    Flag = "ark-sealed",
                    Reputation = { new QuestReputationDelta { Faction = FactionId.EmpireOfDawn, Amount = 8 } },
                    NextQuestId = "story-beyond-rift",
                    MediaHeadline = "Тёмный Разрыв временно стабилен",
                    DiaryEntry = "Разрыв затянулся. На несколько часов это точно.",
                    Summary = "Разрыв запечатан.",
                },
            },
            new QuestChoiceDefinition
            {
                Id = "study",
                Label = "Изучить разрыв",
                Description = "Собрать максимум данных ценой риска.",
                BranchId = "study",
                Consequence = new QuestConsequence
                {
                    Flag = "ark-studied",
                    Reputation = { new QuestReputationDelta { Faction = FactionId.OrderOfKeepers, Amount = 10 } },
                    NextQuestId = "story-beyond-rift",
                    MediaHeadline = "Учёные получили данные из Тёмного Разрыва",
                    DiaryEntry = "Приборы записали шёпот Разрыва. Записи пахнут озоном.",
                    Summary = "Разрыв изучен.",
                },
            },
        },
        DeadlineSeconds = 900.0,
        Risk = QuestRiskLevel.High,
        Culture = QuestCulture.Scientific,
        Faith = QuestFaith.Keepers,
        Hooks = new QuestHooks
        {
            MarkovTag = "quest.story.rift",
            MarkovEmotion = "fearful",
            TtsText = "Тёмный Разрыв не злится. Это почему-то хуже.",
            DiaryEntry = "У Разрыва я чувствовал, что на меня смотрят изнутри приборов.",
            MediaHeadline = "Аномалия на краю системы признана Тёмным Разрывом",
            AchievementId = "quest-story-rift",
        },
    };

    private static QuestDefinition StoryBeyondRift() => new()
    {
        Id = "story-beyond-rift",
        Title = "Свет за Разрывом",
        Summary = "Установить контакт с голосом за Разрывом или сохранить молчание.",
        Description = "По ту сторону разрыва отвечает голос. Он не похож на Архитектора, но тоже чего-то ждёт.",
        Lore = "У каждого разрыва есть два берега. Вопрос лишь в том, какой ты выберешь называть своим.",
        Type = QuestType.Story,
        Kind = QuestKind.Story,
        Difficulty = 70,
        RecommendedLevel = 3,
        ChainId = "ark-echo",
        ChapterIndex = 4,
        Marker = new QuestMarker { LocationId = "rift-far-shore", LocationName = "Дальний берег Разрыва", LocationKind = QuestLocationKind.DeepSpace, AnchorKey = "system:0/anomaly:dark-rift/far", Label = "Голос за Разрывом", StreamRadiusMeters = 7000.0, HasLocalPosition = true },
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "talk-envoy", Kind = QuestObjectiveKind.Talk, Description = "Выслушать голос за Разрывом", TargetId = "rift-envoy", TargetName = "Голос", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "diplomacy-choice", Kind = QuestObjectiveKind.Choice, Description = "Принять решение", TargetId = "ark-ending", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 1200,
            Reputation = { new QuestReputationDelta { Faction = FactionId.EmpireOfDawn, Amount = 6 } },
            Title = "Голос за Разрывом",
        },
        Penalty = new QuestPenalty { RelationDelta = -10, Description = "Молчание за Разрывом осталось неуслышанным." },
        Choices =
        {
            new QuestChoiceDefinition
            {
                Id = "dawn",
                Label = "Ответить на сигнал",
                Description = "Открыть канал и оставить Разрыв под присмотром.",
                BranchId = "dawn",
                Consequence = new QuestConsequence
                {
                    Flag = "ark-dawn",
                    Reputation = { new QuestReputationDelta { Faction = FactionId.EmpireOfDawn, Amount = 12 } },
                    MediaHeadline = "Пилот установил контакт за Тёмным Разрывом",
                    DiaryEntry = "Я ответил. Тишина ответила мне. Кажется, теперь нас двое.",
                    AchievementId = "story-ark-echo-dawn",
                    Summary = "Контакт установлен.",
                },
            },
            new QuestChoiceDefinition
            {
                Id = "silence",
                Label = "Сохранить молчание",
                Description = "Закрыть канал и передать координаты только тем, кому доверяешь.",
                BranchId = "silence",
                Consequence = new QuestConsequence
                {
                    Flag = "ark-silence",
                    Reputation = { new QuestReputationDelta { Faction = FactionId.OrderOfKeepers, Amount = 12 } },
                    MediaHeadline = "Координаты Тёмного Разрыва не опубликованы",
                    DiaryEntry = "Я промолчал. Иногда молчание — это тоже карта.",
                    AchievementId = "story-ark-echo-silence",
                    Summary = "Молчание сохранено.",
                },
            },
        },
        DeadlineSeconds = 600.0,
        Risk = QuestRiskLevel.Extreme,
        Culture = QuestCulture.Martial,
        Faith = QuestFaith.Keepers,
        Hooks = new QuestHooks
        {
            MarkovTag = "quest.story.beyond",
            MarkovEmotion = "awed",
            TtsText = "За Разрывом не пустота. Там кто-то очень терпеливо ждёт ответа.",
            DiaryEntry = "Голос за Разрывом не назвал себя. Он спросил, готов ли я назвать себя.",
            MediaHeadline = "Что скрывает Тёмный Разрыв: версии очевидцев",
            AchievementId = "quest-story-beyond",
        },
    };

    private static QuestDefinition SideLostCargo() => new()
    {
        Id = "side-lost-cargo",
        Title = "Пропавший груз",
        Summary = "Найти контейнер с лекарствами, пропавший по дороге к доку.",
        Description = "Контейнер с лекарствами не дошёл до станции. Докер помнит номер контейнера и обещает награду.",
        Type = QuestType.Side,
        Kind = QuestKind.Side,
        Difficulty = 20,
        ChainId = "station-debts",
        ChapterIndex = 1,
        Marker = new QuestMarker { LocationId = "dock-cargo-7", LocationName = "Грузовой док", LocationKind = QuestLocationKind.Station, AnchorKey = "station:cargo-7", Label = "Контейнер с лекарствами", StreamRadiusMeters = 900.0, HasLocalPosition = true },
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "find-container", Kind = QuestObjectiveKind.Visit, Description = "Найти контейнер в доке", TargetId = "cargo-7", TargetName = "Контейнер №7", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "deliver-container", Kind = QuestObjectiveKind.Deliver, Description = "Вернуть контейнер на станцию", TargetId = "cargo-7", TargetName = "Склад станции", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 350,
            RelationDelta = 12,
            Items = { new QuestItemStack { ItemId = "medical-kit", Quantity = 1 } },
        },
        Penalty = new QuestPenalty { Credits = 80, Description = "Лекарства так и не доехали до больных." },
        DeadlineSeconds = 480.0,
        Risk = QuestRiskLevel.Low,
        Culture = QuestCulture.Frontier,
        Hooks = new QuestHooks
        {
            MarkovTag = "quest.side.cargo",
            DiaryEntry = "Нашёл пропавший контейнер. Внутри была записка: «Не открывать до Архитектора».",
            MediaHeadline = "Пропавшие лекарства вернулись на станцию",
            AchievementId = "quest-side-cargo",
        },
    };

    private static QuestDefinition SideOldDebt() => new()
    {
        Id = "side-old-debt",
        Title = "Старый долг",
        Summary = "Выслушать старого должника и решить, простить ли долг станции.",
        Description = "Тот, кто когда-то занял у станции топливо, вернулся. Он готов отдать долг делом, а не кредитами.",
        Type = QuestType.Side,
        Kind = QuestKind.Side,
        Difficulty = 25,
        ChainId = "station-debts",
        ChapterIndex = 2,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "talk-debtor", Kind = QuestObjectiveKind.Talk, Description = "Поговорить с должником", TargetId = "old-debtor", TargetName = "Старый должник", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "collect-fuel", Kind = QuestObjectiveKind.Collect, Description = "Принять топливо в счёт долга", TargetId = "debt-fuel", RequiredCount = 2, Optional = true },
        },
        Rewards = new QuestReward
        {
            Credits = 250,
            RelationDelta = 10,
            Reputation = { new QuestReputationDelta { Faction = FactionId.FreeTradersGuild, Amount = 5 } },
            Title = "Надёжный контрагент",
        },
        Penalty = new QuestPenalty { RelationDelta = -5, Description = "Долг остался висеть в журнале станции." },
        DeadlineSeconds = 420.0,
        Risk = QuestRiskLevel.Low,
        Culture = QuestCulture.Mercantile,
        Hooks = new QuestHooks
        {
            MarkovTag = "quest.side.debt",
            DiaryEntry = "Старый должник расплатился топливом. В этот раз — честно.",
            MediaHeadline = "Станция закрыла старый долг",
        },
    };

    private static QuestDefinition PersonalMissingApprentice() => new()
    {
        Id = "personal-missing-apprentice",
        Title = "Пропавший подмастерье",
        Summary = "Найти подмастерье, не вернувшегося из мастерской.",
        Description = "Мастер просит найти подмастерье, который ушёл за деталями и не вернулся. Дело личное: парень обещал вернуться до закрытия смены.",
        Type = QuestType.PersonalNpc,
        Kind = QuestKind.Personal,
        Difficulty = 35,
        RecommendedLevel = 1,
        ReturnToNpc = true,
        Theme = PersonalQuestTheme.MissingPerson,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "search-workshop", Kind = QuestObjectiveKind.Investigate, Description = "Обыскать мастерскую", TargetId = "workshop", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "find-apprentice", Kind = QuestObjectiveKind.Rescue, Description = "Найти подмастерье", TargetId = "apprentice", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "return-npc", Kind = QuestObjectiveKind.Return, Description = "Вернуться к заказчику с отчётом", TargetId = "issuer", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 220,
            RelationDelta = 30,
            GiftId = "master-toolkit",
        },
        Penalty = new QuestPenalty { RelationDelta = -20, Description = "Подмастерье пропал, а мастер не дождался ответа." },
        DeadlineSeconds = 540.0,
        Risk = QuestRiskLevel.Low,
        Culture = QuestCulture.Frontier,
        IntroLine = "Мой подмастерье ушёл за деталями и пропал. Помоги найти его — я в долгу не останусь.",
        AcceptLine = "Спасибо! Он обычно ходит через старую мастерскую.",
        DeclineLine = "Понимаю. Придётся искать самому.",
        ReturnLine = "Ты нашёл его? Что с ним?",
        ThankLine = "Живой! Держи, это тебе за честность.",
        Hooks = new QuestHooks { MarkovTag = "quest.personal.apprentice", DiaryEntry = "Подмастерье нашёлся в старой мастерской.", MediaHeadline = "Пропавший подмастерье найден" },
    };

    private static QuestDefinition FactionPatrolLedger() => new()
    {
        Id = "faction-patrol-ledger",
        Title = "Патрульный журнал",
        Summary = "Проверить журнал кордона Ордена Хранителей.",
        Description = "Орден подозревает, что часть записей кордона подделана. Нужен независимый пилот, который сверит данные.",
        Type = QuestType.Faction,
        Kind = QuestKind.Side,
        Difficulty = 40,
        Requirements = new QuestRequirement { Faction = FactionId.OrderOfKeepers, MinReputation = 50, MinLevel = 1 },
        Culture = QuestCulture.Scientific,
        Faith = QuestFaith.Keepers,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "dock-outpost", Kind = QuestObjectiveKind.Dock, Description = "Стыковаться с кордоном", TargetId = "keeper-outpost", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "inspect-ledger", Kind = QuestObjectiveKind.Investigate, Description = "Сверить журнал", TargetId = "patrol-ledger", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 500,
            Reputation = { new QuestReputationDelta { Faction = FactionId.OrderOfKeepers, Amount = 12 } },
            UnlockId = "keeper-ledger",
        },
        Penalty = new QuestPenalty { Reputation = { new QuestReputationDelta { Faction = FactionId.OrderOfKeepers, Amount = -6 } } },
        DeadlineSeconds = 600.0,
        Risk = QuestRiskLevel.Medium,
    };

    private static QuestDefinition FactionCaravanEscort() => new()
    {
        Id = "faction-caravan-escort",
        Title = "Караван Гильдии",
        Summary = "Сопроводить торговый караван до соседней орбиты.",
        Description = "Гильдия вольных торговцев просит прикрыть караван. Пираты любят одинокие грузовые баржи.",
        Type = QuestType.Faction,
        Kind = QuestKind.Side,
        Difficulty = 45,
        Requirements = new QuestRequirement { Faction = FactionId.FreeTradersGuild, MinReputation = 25 },
        Culture = QuestCulture.Mercantile,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "meet-caravan", Kind = QuestObjectiveKind.Dock, Description = "Встретить караван", TargetId = "guild-caravan", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "escort-caravan", Kind = QuestObjectiveKind.Escort, Description = "Сопроводить караван", TargetId = "guild-caravan", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 650,
            Reputation = { new QuestReputationDelta { Faction = FactionId.FreeTradersGuild, Amount = 10 } },
            Items = { new QuestItemStack { ItemId = "guild-seal", Quantity = 1 } },
        },
        Penalty = new QuestPenalty { Reputation = { new QuestReputationDelta { Faction = FactionId.FreeTradersGuild, Amount = -8 } }, RelationDelta = -8 },
        DeadlineSeconds = 720.0,
        Risk = QuestRiskLevel.High,
    };

    private static QuestDefinition FactionRustBounty() => new()
    {
        Id = "faction-rust-bounty",
        Title = "Ржавый налёт",
        Summary = "Отогнать рейдеров «Ржавых» от торгового коридора.",
        Description = "Свободные Кланы снова пробуют брать дань с коридора. Империя платит за порядок, Гильдия — за тишину.",
        Type = QuestType.Faction,
        Kind = QuestKind.Side,
        Difficulty = 60,
        Requirements = new QuestRequirement { MinLevel = 2, MinReputation = 100 },
        Culture = QuestCulture.Martial,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "defend-corridor", Kind = QuestObjectiveKind.Defend, Description = "Удержать коридор", TargetId = "trade-corridor", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "bounty-raider", Kind = QuestObjectiveKind.Bounty, Description = "Уничтожить рейдерский катер", TargetId = "raider-captain", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 900,
            Reputation = { new QuestReputationDelta { Faction = FactionId.EmpireOfDawn, Amount = 12 } },
            AchievementId = "quest-faction-rust-bounty",
        },
        Penalty = new QuestPenalty { Credits = 200, Reputation = { new QuestReputationDelta { Faction = FactionId.EmpireOfDawn, Amount = -8 } }, WantedDelta = 1 },
        DeadlineSeconds = 600.0,
        Risk = QuestRiskLevel.High,
    };

    private static QuestDefinition ReligionPilgrimageAsh() => new()
    {
        Id = "religion-pilgrimage-ash",
        Title = "Паломничество к Пепельному храму",
        Summary = "Посетить храм Прихода и зажечь лампаду.",
        Description = "Приход просит пилигримов донести лампаду до Пепельного храма. Путь недалёк, но требует уважения к обряду.",
        Type = QuestType.Religion,
        Kind = QuestKind.Side,
        Difficulty = 30,
        Requirements = new QuestRequirement { Faith = QuestFaith.Architect },
        Culture = QuestCulture.Devout,
        Faith = QuestFaith.Architect,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "visit-temple", Kind = QuestObjectiveKind.Visit, Description = "Посетить Пепельный храм", TargetId = "ash-temple", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "light-lamp", Kind = QuestObjectiveKind.Build, Description = "Зажечь лампаду", TargetId = "ash-lamp", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "pray", Kind = QuestObjectiveKind.Choice, Description = "Выбрать слова молитвы", TargetId = "ash-prayer", Optional = true },
        },
        Rewards = new QuestReward
        {
            Credits = 300,
            Reputation = { new QuestReputationDelta { Faction = FactionId.GreatArchitectCult, Amount = 14 } },
            Items = { new QuestItemStack { ItemId = "ash-blessing", Quantity = 1 } },
            UnlockId = "ash-pilgrimage",
        },
        Penalty = new QuestPenalty { Reputation = { new QuestReputationDelta { Faction = FactionId.GreatArchitectCult, Amount = -6 } } },
        DeadlineSeconds = 720.0,
        Risk = QuestRiskLevel.Low,
    };

    private static QuestDefinition ReligionVigilAncestors() => new()
    {
        Id = "religion-vigil-ancestors",
        Title = "Ночь предков",
        Summary = "Провести обряд поминовения у старых камней.",
        Description = "Старейшины просят провести ночь у камней предков. Говорят, если прислушаться, они отвечают на вопросы о будущем.",
        Type = QuestType.Religion,
        Kind = QuestKind.Side,
        Difficulty = 35,
        Requirements = new QuestRequirement { Faith = QuestFaith.Ancestors },
        Culture = QuestCulture.Devout,
        Faith = QuestFaith.Ancestors,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "visit-stones", Kind = QuestObjectiveKind.Visit, Description = "Прийти к камням предков", TargetId = "ancestor-stones", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "vigil", Kind = QuestObjectiveKind.TimeTrial, Description = "Провести обряд до рассвета", TargetId = "ancestor-vigil", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 350,
            Reputation = { new QuestReputationDelta { Faction = FactionId.RustRaiders, Amount = 5 } },
            GiftId = "ancestor-charm",
        },
        Penalty = new QuestPenalty { RelationDelta = -10, Description = "Обряд прерван — старейшины недовольны." },
        DeadlineSeconds = 600.0,
        Risk = QuestRiskLevel.Low,
    };

    private static QuestDefinition InvestigationMissingMiner() => new()
    {
        Id = "investigation-missing-miner",
        Title = "Тихий рудник",
        Summary = "Выяснить, почему шахтёрская смена не вышла на связь.",
        Description = "Смена шахтёров молчит вторые сутки. На поверхности тихо, слишком тихо для работающего рудника.",
        Type = QuestType.Investigation,
        Kind = QuestKind.Side,
        Difficulty = 50,
        Requirements = new QuestRequirement { MinLevel = 1 },
        Culture = QuestCulture.Frontier,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "land-mine", Kind = QuestObjectiveKind.Land, Description = "Приземлиться у рудника", TargetId = "quiet-mine", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "find-clues", Kind = QuestObjectiveKind.Investigate, Description = "Найти три улики", TargetId = "mine-clue", RequiredCount = 3 },
            new QuestObjectiveDefinition { Id = "talk-foreman", Kind = QuestObjectiveKind.Talk, Description = "Найти бригадира", TargetId = "mine-foreman", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 700,
            Reputation = { new QuestReputationDelta { Faction = FactionId.OrderOfKeepers, Amount = 6 } },
            Items = { new QuestItemStack { ItemId = "mine-evidence", Quantity = 1 } },
            AchievementId = "quest-investigation-mine",
        },
        Penalty = new QuestPenalty { Credits = 100, RelationDelta = -5 },
        DeadlineSeconds = 840.0,
        Risk = QuestRiskLevel.Medium,
        Hooks = new QuestHooks
        {
            MarkovTag = "quest.investigation.mine",
            DiaryEntry = "На руднике всё тихо. Слишком тихо. Улики указывают на сифон, а не на обвал.",
            MediaHeadline = "Пилот раскрыл тайну тихого рудника",
        },
    };

    private static QuestDefinition InvestigationCounterfeitRelic() => new()
    {
        Id = "investigation-counterfeit-relic",
        Title = "Поддельная реликвия",
        Summary = "Проверить слух о подделке на рынке реликвий.",
        Description = "На рынке продают «настоящую» реликвию Архитектора. Орден Хранителей хочет знать, настоящая ли она.",
        Type = QuestType.Investigation,
        Kind = QuestKind.Side,
        Difficulty = 45,
        Culture = QuestCulture.Mercantile,
        Faith = QuestFaith.Keepers,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "visit-market", Kind = QuestObjectiveKind.Visit, Description = "Прийти на рынок реликвий", TargetId = "relic-market", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "examine-relic", Kind = QuestObjectiveKind.Investigate, Description = "Осмотреть реликвию", TargetId = "counterfeit-relic", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "report-keeper", Kind = QuestObjectiveKind.Return, Description = "Доложить хранителю", TargetId = "keeper-contact", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 550,
            Reputation = { new QuestReputationDelta { Faction = FactionId.OrderOfKeepers, Amount = 8 } },
            Items = { new QuestItemStack { ItemId = "relic-appraisal", Quantity = 1 } },
        },
        Penalty = new QuestPenalty { Reputation = { new QuestReputationDelta { Faction = FactionId.OrderOfKeepers, Amount = -5 } } },
        DeadlineSeconds = 600.0,
        Risk = QuestRiskLevel.Low,
    };

    private static QuestDefinition SurveyRimAnomaly() => new()
    {
        Id = "survey-rim-anomaly",
        Title = "Аномалия на краю",
        Summary = "Снять телеметрию с аномалии на внешней орбите.",
        Description = "На краю системы мерцает объект, которого нет в каталоге. Снимите телеметрию и не приближайтесь слишком близко.",
        Type = QuestType.Survey,
        Kind = QuestKind.Activity,
        Difficulty = 30,
        Repeat = QuestRepeatMode.Repeatable,
        RepeatCooldownSeconds = 300.0,
        Culture = QuestCulture.Scientific,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "scan-anomaly", Kind = QuestObjectiveKind.Scan, Description = "Сканировать аномалию", TargetId = "rim-anomaly", RequiredCount = 1, LocationHint = "внешняя орбита" },
        },
        Rewards = new QuestReward
        {
            Credits = 400,
            Reputation = { new QuestReputationDelta { Faction = FactionId.OrderOfKeepers, Amount = 5 } },
            Items = { new QuestItemStack { ItemId = "anomaly-telemetry", Quantity = 1 } },
        },
        Penalty = new QuestPenalty { Credits = 60, Description = "Данные потеряны при сближении с аномалией." },
        DeadlineSeconds = 300.0,
        Risk = QuestRiskLevel.Low,
        Tags = { "repeatable", "survey" },
    };

    private static QuestDefinition SurveyPlanetBiome() => new()
    {
        Id = "survey-planet-biome",
        Title = "Биом под линзой",
        Summary = "Собрать данные о биоме планеты с орбиты и поверхности.",
        Description = "Учёным нужны свежие данные о биоме. Чем больше образцов, тем точнее карта.",
        Type = QuestType.Survey,
        Kind = QuestKind.Side,
        Difficulty = 25,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "scan-orbit", Kind = QuestObjectiveKind.Scan, Description = "Сканировать планету с орбиты", TargetId = "biome-planet", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "collect-samples", Kind = QuestObjectiveKind.Collect, Description = "Собрать образцы флоры", TargetId = "biome-sample", RequiredCount = 2 },
        },
        Rewards = new QuestReward
        {
            Credits = 420,
            Items = { new QuestItemStack { ItemId = "biome-report", Quantity = 1 } },
        },
        Penalty = new QuestPenalty { Credits = 50 },
        DeadlineSeconds = 480.0,
        Risk = QuestRiskLevel.Low,
    };

    private static QuestDefinition DeliveryMedicalRun() => new()
    {
        Id = "delivery-medical-run",
        Title = "Медицинский рейс",
        Summary = "Доставить медикаменты на соседнюю станцию.",
        Description = "Больнице на соседней станции срочно нужны медикаменты. Груз лёгкий, совесть — тяжёлая.",
        Type = QuestType.Delivery,
        Kind = QuestKind.Activity,
        Difficulty = 20,
        Repeat = QuestRepeatMode.Repeatable,
        RepeatCooldownSeconds = 240.0,
        Culture = QuestCulture.Frontier,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "pickup-meds", Kind = QuestObjectiveKind.Collect, Description = "Забрать медикаменты", TargetId = "medical-crate", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "deliver-meds", Kind = QuestObjectiveKind.Deliver, Description = "Доставить медикаменты", TargetId = "clinic-station", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 320,
            Reputation = { new QuestReputationDelta { Faction = FactionId.FreeTradersGuild, Amount = 4 } },
            RelationDelta = 5,
        },
        Penalty = new QuestPenalty { Credits = 60, Description = "Медикаменты испортились по дороге." },
        DeadlineSeconds = 300.0,
        Risk = QuestRiskLevel.Low,
        Tags = { "repeatable", "delivery" },
    };

    private static QuestDefinition DeliveryCourierLoop() => new()
    {
        Id = "delivery-courier-loop",
        Title = "Курьерская петля",
        Summary = "Развезти посылки по трём докам станции.",
        Description = "Курьерская служба станции ищет пилота на обходной маршрут. Три дока, три посылки, один срок.",
        Type = QuestType.Delivery,
        Kind = QuestKind.Activity,
        Difficulty = 20,
        Repeat = QuestRepeatMode.Repeatable,
        Requirements = new QuestRequirement { MinLevel = 0 },
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "dock-a", Kind = QuestObjectiveKind.Dock, Description = "Док А", TargetId = "dock-a", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "dock-b", Kind = QuestObjectiveKind.Dock, Description = "Док Б", TargetId = "dock-b", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "deliver-loop", Kind = QuestObjectiveKind.Deliver, Description = "Сдать посылки", TargetId = "courier-desk", RequiredCount = 1 },
        },
        Rewards = new QuestReward { Credits = 260, RelationDelta = 4 },
        Penalty = new QuestPenalty { Credits = 40 },
        DeadlineSeconds = 240.0,
        Risk = QuestRiskLevel.Low,
        Tags = { "repeatable", "courier" },
    };

    private static QuestDefinition EscortMiningConvoy() => new()
    {
        Id = "escort-mining-convoy",
        Title = "Конвой рудокопов",
        Summary = "Сопроводить рудокопов через опасный сектор.",
        Description = "Рудокопы везут оборудование через сектор, где пропадают сигналы. Им нужен кто-то с пушками и терпением.",
        Type = QuestType.Escort,
        Kind = QuestKind.Side,
        Difficulty = 45,
        Requirements = new QuestRequirement { MinLevel = 1 },
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "escort-convoy", Kind = QuestObjectiveKind.Escort, Description = "Сопровождать конвой", TargetId = "mining-convoy", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "defend-convoy", Kind = QuestObjectiveKind.Defend, Description = "Отбить нападение", TargetId = "mining-convoy", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 620,
            Items = { new QuestItemStack { ItemId = "raw-ore-crate", Quantity = 2 } },
            RelationDelta = 10,
        },
        Penalty = new QuestPenalty { Credits = 120, RelationDelta = -10 },
        DeadlineSeconds = 660.0,
        Risk = QuestRiskLevel.High,
    };

    private static QuestDefinition BountyRustPack() => new()
    {
        Id = "bounty-rust-pack",
        Title = "Стая «Ржавых»",
        Summary = "Выследить и обезвредить пиратскую стаю.",
        Description = "Стая рейдеров терроризирует местные маршруты. За головы платят, за молчание — тоже.",
        Type = QuestType.Bounty,
        Kind = QuestKind.Activity,
        Difficulty = 50,
        Repeat = QuestRepeatMode.Repeatable,
        RepeatCooldownSeconds = 420.0,
        Requirements = new QuestRequirement { MinLevel = 1 },
        Culture = QuestCulture.Martial,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "track-pack", Kind = QuestObjectiveKind.Investigate, Description = "Выследить стаю", TargetId = "rust-pack", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "defeat-pack", Kind = QuestObjectiveKind.Bounty, Description = "Обезвредить рейдеров", TargetId = "rust-pack", RequiredCount = 3 },
        },
        Rewards = new QuestReward
        {
            Credits = 780,
            Reputation = { new QuestReputationDelta { Faction = FactionId.EmpireOfDawn, Amount = 6 } },
            Items = { new QuestItemStack { ItemId = "raider-beacon", Quantity = 1 } },
        },
        Penalty = new QuestPenalty { Credits = 100, WantedDelta = 1 },
        DeadlineSeconds = 540.0,
        Risk = QuestRiskLevel.High,
        Tags = { "repeatable", "bounty" },
    };

    private static QuestDefinition BountyGiantFauna() => new()
    {
        Id = "bounty-giant-fauna",
        Title = "Гигантская фауна",
        Summary = "Собрать данные о крупной фауне и отогнать её от поселения.",
        Description = "Гигант подошёл слишком близко к поселению. Учёные просят образцы, жители — тишины.",
        Type = QuestType.Bounty,
        Kind = QuestKind.Side,
        Difficulty = 45,
        Culture = QuestCulture.Nomadic,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "scan-fauna", Kind = QuestObjectiveKind.Scan, Description = "Просканировать гиганта", TargetId = "giant-fauna", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "defend-settlement", Kind = QuestObjectiveKind.Defend, Description = "Отогнать гиганта от поселения", TargetId = "fauna-settlement", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 560,
            Items = { new QuestItemStack { ItemId = "fauna-sample", Quantity = 1 } },
            RelationDelta = 8,
        },
        Penalty = new QuestPenalty { RelationDelta = -12, Description = "Поселение пострадало от гиганта." },
        DeadlineSeconds = 600.0,
        Risk = QuestRiskLevel.Medium,
    };

    private static QuestDefinition RescueCollapsedShaft() => new()
    {
        Id = "rescue-collapsed-shaft",
        Title = "Завал в шахте",
        Summary = "Вытащить горняков из заваленной шахты.",
        Description = "В шахте обвал. Связи нет, воздуха мало, а горняки ещё живы — если поторопиться.",
        Type = QuestType.Rescue,
        Kind = QuestKind.Side,
        Difficulty = 40,
        Requirements = new QuestRequirement { MinLevel = 1 },
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "land-shaft", Kind = QuestObjectiveKind.Land, Description = "Приземлиться у шахты", TargetId = "collapsed-shaft", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "rescue-miners", Kind = QuestObjectiveKind.Rescue, Description = "Вывести горняков", TargetId = "trapped-miners", RequiredCount = 2 },
        },
        Rewards = new QuestReward
        {
            Credits = 600,
            Items = { new QuestItemStack { ItemId = "miner-token", Quantity = 1 } },
            RelationDelta = 20,
            AchievementId = "quest-rescue-miners",
        },
        Penalty = new QuestPenalty { RelationDelta = -20, Description = "Горняки не дождались помощи." },
        DeadlineSeconds = 360.0,
        Risk = QuestRiskLevel.High,
        Hooks = new QuestHooks { DiaryEntry = "Шахта обвалилась, но горняки живы. Главное — успеть.", MediaHeadline = "Пилот спас горняков из завала" },
    };

    private static QuestDefinition RepairRelayTower() => new()
    {
        Id = "repair-relay-tower",
        Title = "Ремонт ретранслятора",
        Summary = "Починить ретранслятор, чтобы станция снова услышала соседей.",
        Description = "Ретранслятор на орбите молчит. Инженер говорит, что нужна всего одна деталь — и немного смелости.",
        Type = QuestType.Repair,
        Kind = QuestKind.Activity,
        Difficulty = 30,
        Repeat = QuestRepeatMode.Repeatable,
        RepeatCooldownSeconds = 300.0,
        Culture = QuestCulture.Scientific,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "collect-coil", Kind = QuestObjectiveKind.Collect, Description = "Принести катушку", TargetId = "relay-coil", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "build-repair", Kind = QuestObjectiveKind.Build, Description = "Собрать ретранслятор", TargetId = "relay-tower", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 380,
            RelationDelta = 6,
            Items = { new QuestItemStack { ItemId = "repair-manual", Quantity = 1 } },
        },
        Penalty = new QuestPenalty { Credits = 60, Description = "Ретранслятор так и остался молчать." },
        DeadlineSeconds = 360.0,
        Risk = QuestRiskLevel.Low,
        Tags = { "repeatable", "repair" },
    };

    private static QuestDefinition RepairSalvageWreck() => new()
    {
        Id = "repair-salvage-wreck",
        Title = "Обломки у рифа",
        Summary = "Разобрать старый корабль на запчасти.",
        Description = "На орбите висит остов грузовика. Пока его не растащили, можно успеть на запчасти.",
        Type = QuestType.Repair,
        Kind = QuestKind.Side,
        Difficulty = 35,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "dock-wreck", Kind = QuestObjectiveKind.Dock, Description = "Пристыковаться к обломкам", TargetId = "salvage-wreck", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "collect-salvage", Kind = QuestObjectiveKind.Collect, Description = "Собрать обломки", TargetId = "salvage-part", RequiredCount = 3 },
        },
        Rewards = new QuestReward
        {
            Credits = 450,
            Items = { new QuestItemStack { ItemId = "salvage-parts", Quantity = 2 } },
        },
        Penalty = new QuestPenalty { Credits = 50 },
        DeadlineSeconds = 480.0,
        Risk = QuestRiskLevel.Medium,
    };

    private static QuestDefinition DiplomacyTradeTalks() => new()
    {
        Id = "diplomacy-trade-talks",
        Title = "Переговоры в нейтральном доке",
        Summary = "Провести переговоры между Гильдией и Свободными Кланами.",
        Description = "Стороны согласились говорить только через посредника. Посредником почему-то выбрали вас.",
        Type = QuestType.Diplomacy,
        Kind = QuestKind.Side,
        Difficulty = 55,
        Requirements = new QuestRequirement { MinLevel = 2, MinReputation = 75 },
        Culture = QuestCulture.Mercantile,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "dock-talks", Kind = QuestObjectiveKind.Dock, Description = "Прибыть в нейтральный док", TargetId = "neutral-dock", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "talk-guild", Kind = QuestObjectiveKind.Talk, Description = "Выслушать Гильдию", TargetId = "guild-envoy", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "talk-clans", Kind = QuestObjectiveKind.Talk, Description = "Выслушать Кланы", TargetId = "clans-envoy", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "choice-deal", Kind = QuestObjectiveKind.Choice, Description = "Заключить сделку", TargetId = "trade-deal", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 800,
            Reputation = { new QuestReputationDelta { Faction = FactionId.FreeTradersGuild, Amount = 10 }, new QuestReputationDelta { Faction = FactionId.RustRaiders, Amount = 6 } },
            Title = "Посредник",
            UnlockId = "neutral-dock-pass",
        },
        Penalty = new QuestPenalty { Reputation = { new QuestReputationDelta { Faction = FactionId.FreeTradersGuild, Amount = -6 } }, RelationDelta = -6 },
        Choices =
        {
            new QuestChoiceDefinition
            {
                Id = "tariff",
                Label = "Снизить пошлины",
                Description = "Торговля оживёт, но контрабандисты тоже.",
                Consequence = new QuestConsequence { Flag = "talks-tariff", CreditsDelta = 100, Summary = "Пошлины снижены." },
            },
            new QuestChoiceDefinition
            {
                Id = "patrol",
                Label = "Усилить патрули",
                Description = "Безопаснее, но торговцы недовольны.",
                Consequence = new QuestConsequence { Flag = "talks-patrol", Reputation = { new QuestReputationDelta { Faction = FactionId.EmpireOfDawn, Amount = 5 } }, Summary = "Патрули усилены." },
            },
        },
        DeadlineSeconds = 720.0,
        Risk = QuestRiskLevel.Medium,
    };

    private static QuestDefinition CraftReactorCoil() => new()
    {
        Id = "craft-reactor-coil",
        Title = "Катушка для реактора",
        Summary = "Собрать катушку для старого реактора станции.",
        Description = "Реактор станции капризен, как её жильцы. Инженеру нужна новая катушка.",
        Type = QuestType.Craft,
        Kind = QuestKind.Activity,
        Difficulty = 30,
        Repeat = QuestRepeatMode.Repeatable,
        RepeatCooldownSeconds = 360.0,
        Culture = QuestCulture.Frontier,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "collect-parts", Kind = QuestObjectiveKind.Collect, Description = "Собрать детали", TargetId = "coil-part", RequiredCount = 2 },
            new QuestObjectiveDefinition { Id = "build-coil", Kind = QuestObjectiveKind.Build, Description = "Собрать катушку", TargetId = "reactor-coil", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 340,
            Items = { new QuestItemStack { ItemId = "reactor-coil", Quantity = 1 } },
            RelationDelta = 5,
        },
        Penalty = new QuestPenalty { Credits = 50 },
        DeadlineSeconds = 420.0,
        Risk = QuestRiskLevel.Low,
        Tags = { "repeatable", "craft" },
    };

    private static QuestDefinition CookingMarketStew() => new()
    {
        Id = "cooking-market-stew",
        Title = "Рыночная похлёбка",
        Summary = "Приготовить сытную похлёбку для рыночных торговцев.",
        Description = "На рынке конкурс: чья похлёбка накормит больше народу и не отравит судей. Обычно второе важнее.",
        Type = QuestType.Cooking,
        Kind = QuestKind.Activity,
        Difficulty = 25,
        Repeat = QuestRepeatMode.Repeatable,
        RepeatCooldownSeconds = 300.0,
        Culture = QuestCulture.Mercantile,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "collect-veg", Kind = QuestObjectiveKind.Collect, Description = "Собрать овощи и специи", TargetId = "stew-ingredient", RequiredCount = 3 },
            new QuestObjectiveDefinition { Id = "cook-stew", Kind = QuestObjectiveKind.Cook, Description = "Приготовить похлёбку", TargetId = "market-stew", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "serve-stew", Kind = QuestObjectiveKind.Deliver, Description = "Отнести судьям", TargetId = "stew-judge", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 280,
            Items = { new QuestItemStack { ItemId = "hot-stew", Quantity = 1 } },
            RelationDelta = 6,
        },
        Penalty = new QuestPenalty { Credits = 40, Description = "Судьи остались голодными." },
        DeadlineSeconds = 360.0,
        Risk = QuestRiskLevel.Low,
        Tags = { "repeatable", "cooking", "contest" },
    };

    private static QuestDefinition CookingSpicedBrew() => new()
    {
        Id = "cooking-spiced-brew",
        Title = "Пряный отвар",
        Summary = "Сварить пряный отвар по старому рецепту.",
        Description = "Бармен ищет того, кто сможет сварить отвар строго по рецепту бабушки. Главное — не переусердствовать со специями.",
        Type = QuestType.Cooking,
        Kind = QuestKind.Activity,
        Difficulty = 20,
        Repeat = QuestRepeatMode.Repeatable,
        RepeatCooldownSeconds = 240.0,
        Culture = QuestCulture.Nomadic,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "collect-spice", Kind = QuestObjectiveKind.Collect, Description = "Собрать специи", TargetId = "brew-spice", RequiredCount = 2 },
            new QuestObjectiveDefinition { Id = "brew-drink", Kind = QuestObjectiveKind.Brew, Description = "Сварить отвар", TargetId = "spiced-brew", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 240,
            Items = { new QuestItemStack { ItemId = "spiced-brew", Quantity = 1 } },
            RelationDelta = 4,
        },
        Penalty = new QuestPenalty { Credits = 30 },
        DeadlineSeconds = 300.0,
        Risk = QuestRiskLevel.None,
        Tags = { "repeatable", "cooking", "brew" },
    };

    private static QuestDefinition TradeGrainContract() => new()
    {
        Id = "trade-grain-contract",
        Title = "Зерновой контракт",
        Summary = "Закупить зерно подешевле и продать подороже.",
        Description = "Гильдия ищет пилота, который разберётся с зерновым контрактом. Главное — не привезти то, что уже проросло.",
        Type = QuestType.Trade,
        Kind = QuestKind.Activity,
        Difficulty = 25,
        Repeat = QuestRepeatMode.Repeatable,
        RepeatCooldownSeconds = 360.0,
        Culture = QuestCulture.Mercantile,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "collect-grain", Kind = QuestObjectiveKind.Collect, Description = "Закупить зерно", TargetId = "grain-crate", RequiredCount = 2 },
            new QuestObjectiveDefinition { Id = "deliver-grain", Kind = QuestObjectiveKind.Deliver, Description = "Продать зерно на рынке", TargetId = "grain-buyer", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 300,
            Reputation = { new QuestReputationDelta { Faction = FactionId.FreeTradersGuild, Amount = 4 } },
        },
        Penalty = new QuestPenalty { Credits = 80, Description = "Зерно пришлось списать." },
        DeadlineSeconds = 420.0,
        Risk = QuestRiskLevel.Low,
        Tags = { "repeatable", "trade" },
    };

    private static QuestDefinition ArchaeologyKeepersVault() => new()
    {
        Id = "archaeology-keepers-vault",
        Title = "Хранилище Хранителей",
        Summary = "Исследовать древнее хранилище и найти реликвию.",
        Description = "Под руинами найдено хранилище с символами Ордена. Внутри может быть мануал — или ловушка.",
        Type = QuestType.Archaeology,
        Kind = QuestKind.Side,
        Difficulty = 50,
        Requirements = new QuestRequirement { MinLevel = 1 },
        Culture = QuestCulture.Scientific,
        Faith = QuestFaith.Keepers,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "land-ruins", Kind = QuestObjectiveKind.Land, Description = "Приземлиться у руин", TargetId = "keepers-vault", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "investigate-vault", Kind = QuestObjectiveKind.Investigate, Description = "Изучить хранилище", TargetId = "vault-seal", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "collect-relic", Kind = QuestObjectiveKind.Collect, Description = "Забрать реликвию", TargetId = "keepers-relic", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 650,
            Reputation = { new QuestReputationDelta { Faction = FactionId.OrderOfKeepers, Amount = 8 } },
            Items = { new QuestItemStack { ItemId = "keepers-relic", Quantity = 1 } },
            AchievementId = "quest-archaeology-vault",
        },
        Penalty = new QuestPenalty { Credits = 100, RelationDelta = -5 },
        DeadlineSeconds = 720.0,
        Risk = QuestRiskLevel.Medium,
        Hooks = new QuestHooks { DiaryEntry = "Хранилище Хранителей открылось. Внутри пахло старым маслом и тайной.", MediaHeadline = "Найдено хранилище Ордена Хранителей" },
    };

    private static QuestDefinition ArchaeologyFossilSite() => new()
    {
        Id = "archaeology-fossil-site",
        Title = "Кости древних",
        Summary = "Раскопать окаменелости в пустынном каньоне.",
        Description = "В каньоне нашли странные кости. Местные говорят, что это останки тех, кто строил первые маяки.",
        Type = QuestType.Archaeology,
        Kind = QuestKind.Side,
        Difficulty = 35,
        Culture = QuestCulture.Nomadic,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "visit-canyon", Kind = QuestObjectiveKind.Visit, Description = "Прийти в каньон", TargetId = "fossil-canyon", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "collect-fossil", Kind = QuestObjectiveKind.Collect, Description = "Собрать окаменелости", TargetId = "fossil-bone", RequiredCount = 2 },
        },
        Rewards = new QuestReward
        {
            Credits = 420,
            Items = { new QuestItemStack { ItemId = "fossil-fragment", Quantity = 1 } },
        },
        Penalty = new QuestPenalty { Credits = 50 },
        DeadlineSeconds = 600.0,
        Risk = QuestRiskLevel.Low,
    };

    private static QuestDefinition ExplorationPhotoGrove() => new()
    {
        Id = "exploration-photo-grove",
        Title = "Фотоохота: Светящаяся роща",
        Summary = "Сфотографировать редкую светящуюся рощу.",
        Description = "В роще распускаются светящиеся деревья. Кадр получится только на рассвете.",
        Type = QuestType.Exploration,
        Kind = QuestKind.Activity,
        Difficulty = 20,
        Repeat = QuestRepeatMode.Repeatable,
        RepeatCooldownSeconds = 300.0,
        Culture = QuestCulture.Frontier,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "find-grove", Kind = QuestObjectiveKind.Visit, Description = "Найти светящуюся рощу", TargetId = "glow-grove", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "photo-grove", Kind = QuestObjectiveKind.Photo, Description = "Сделать снимок рощи", TargetId = "glow-grove", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 260,
            Items = { new QuestItemStack { ItemId = "grove-photo", Quantity = 1 } },
            RelationDelta = 4,
        },
        Penalty = new QuestPenalty { Credits = 30 },
        DeadlineSeconds = 360.0,
        Risk = QuestRiskLevel.Low,
        Tags = { "repeatable", "photo", "exploration" },
    };

    private static QuestDefinition ExplorationCuriousSpire() => new()
    {
        Id = "exploration-curious-spire",
        Title = "Любопытный шпиль",
        Summary = "Проверить странный шпиль, которого нет на картах.",
        Description = "С орбиты виден шпиль, торчащий из облаков. На картах его нет. Такое обычно заканчивается интересно.",
        Type = QuestType.Exploration,
        Kind = QuestKind.Side,
        Difficulty = 30,
        Culture = QuestCulture.Scientific,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "visit-spire", Kind = QuestObjectiveKind.Visit, Description = "Пройти к шпилю", TargetId = "curious-spire", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "photo-spire", Kind = QuestObjectiveKind.Photo, Description = "Сделать снимок шпиля", TargetId = "curious-spire", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 300,
            Items = { new QuestItemStack { ItemId = "spire-photo", Quantity = 1 } },
            UnlockId = "spire-map-mark",
        },
        Penalty = new QuestPenalty { Credits = 40 },
        DeadlineSeconds = 480.0,
        Risk = QuestRiskLevel.Low,
    };

    private static QuestDefinition ExplorationNomadTrail() => new()
    {
        Id = "exploration-nomad-trail",
        Title = "Тропа кочевников",
        Summary = "Пройти по старой кочевой тропе и отметить ориентиры.",
        Description = "Кочевники просят пройти по старой тропе и проверить, целы ли ориентиры. Тропа помнит больше, чем карты.",
        Type = QuestType.Exploration,
        Kind = QuestKind.Side,
        Difficulty = 25,
        Requirements = new QuestRequirement { Culture = QuestCulture.Nomadic },
        Culture = QuestCulture.Nomadic,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "visit-trail", Kind = QuestObjectiveKind.Visit, Description = "Найти начало тропы", TargetId = "nomad-trail", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "photo-cairn", Kind = QuestObjectiveKind.Photo, Description = "Сфотографировать ориентир", TargetId = "trail-cairn", RequiredCount = 2 },
        },
        Rewards = new QuestReward
        {
            Credits = 320,
            RelationDelta = 10,
            Items = { new QuestItemStack { ItemId = "trail-map", Quantity = 1 } },
        },
        Penalty = new QuestPenalty { RelationDelta = -8 },
        DeadlineSeconds = 600.0,
        Risk = QuestRiskLevel.Low,
    };

    private static QuestDefinition ExplorationBloodOath() => new()
    {
        Id = "side-blood-oath",
        Title = "Клятва крови",
        Summary = "Исполнить воинский обряд чужой расы.",
        Description = "Воины-союзники требуют уважения к обряду: пройти испытание и не потерять лицо.",
        Type = QuestType.Side,
        Kind = QuestKind.Side,
        Difficulty = 45,
        Requirements = new QuestRequirement { Culture = QuestCulture.Martial, RaceIndex = 3 },
        Culture = QuestCulture.Martial,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "visit-arena", Kind = QuestObjectiveKind.Visit, Description = "Прийти на арену", TargetId = "oath-arena", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "duel", Kind = QuestObjectiveKind.Defend, Description = "Выстоять в поединке", TargetId = "oath-champion", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 480,
            RelationDelta = 15,
            Title = "Принятый воин",
        },
        Penalty = new QuestPenalty { RelationDelta = -15, Description = "Клятва не принесена — воины отвернулись." },
        DeadlineSeconds = 600.0,
        Risk = QuestRiskLevel.Medium,
    };

    private static QuestDefinition RaceCanyonCircuit() => new()
    {
        Id = "race-canyon-circuit",
        Title = "Каньонная петля",
        Summary = "Пройти гоночную трассу в каньоне за отведённое время.",
        Description = "Гонщики станции ждут смельчаков. Трасса короткая, но узкая, а скалы не двигаются.",
        Type = QuestType.Race,
        Kind = QuestKind.Activity,
        Difficulty = 35,
        Repeat = QuestRepeatMode.Repeatable,
        RepeatCooldownSeconds = 180.0,
        Culture = QuestCulture.Martial,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "race-start", Kind = QuestObjectiveKind.Dock, Description = "Выйти на старт", TargetId = "canyon-start", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "race-circuit", Kind = QuestObjectiveKind.Race, Description = "Пройти трассу", TargetId = "canyon-circuit", RequiredCount = 1, TimeLimitSeconds = 90.0 },
        },
        Rewards = new QuestReward
        {
            Credits = 300,
            Items = { new QuestItemStack { ItemId = "race-badge", Quantity = 1 } },
            RelationDelta = 5,
        },
        Penalty = new QuestPenalty { Credits = 50, Description = "Трасса не покорилась." },
        DeadlineSeconds = 180.0,
        FailOnTimeout = true,
        Risk = QuestRiskLevel.Medium,
        Tags = { "repeatable", "race", "timetrial" },
    };

    private static QuestDefinition RaceCourierSprint() => new()
    {
        Id = "race-courier-sprint",
        Title = "Курьерский спринт",
        Summary = "Уложиться в жёсткий лимит времени на доставке.",
        Description = "Курьеры спорят, кто быстрее. Приз — не только кредиты, но и место в таблице станции.",
        Type = QuestType.Race,
        Kind = QuestKind.Activity,
        Difficulty = 30,
        Repeat = QuestRepeatMode.Repeatable,
        RepeatCooldownSeconds = 180.0,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "sprint-run", Kind = QuestObjectiveKind.TimeTrial, Description = "Уложиться в 60 секунд", TargetId = "courier-sprint", RequiredCount = 1, TimeLimitSeconds = 60.0 },
        },
        Rewards = new QuestReward
        {
            Credits = 260,
            AchievementId = "quest-race-sprint",
        },
        Penalty = new QuestPenalty { Credits = 30 },
        DeadlineSeconds = 120.0,
        Risk = QuestRiskLevel.Low,
        Tags = { "repeatable", "speedrun", "timetrial" },
    };

    private static QuestDefinition SeasonalHarvestFestival() => new()
    {
        Id = "seasonal-harvest-festival",
        Title = "Осенний общий стол",
        Summary = "Помочь станции с осенним сбором: еда, доставка, гости.",
        Description = "Осень на станции — время общего стола. Принесите продукты, помогите с готовкой и найдите музыкантов.",
        Type = QuestType.Seasonal,
        Kind = QuestKind.Seasonal,
        Difficulty = 20,
        Repeat = QuestRepeatMode.Seasonal,
        RepeatCooldownSeconds = 600.0,
        Culture = QuestCulture.Frontier,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "collect-harvest", Kind = QuestObjectiveKind.Collect, Description = "Собрать продукты", TargetId = "harvest-crate", RequiredCount = 3 },
            new QuestObjectiveDefinition { Id = "cook-festival", Kind = QuestObjectiveKind.Cook, Description = "Приготовить блюдо", TargetId = "festival-table", RequiredCount = 1 },
            new QuestObjectiveDefinition { Id = "invite-guest", Kind = QuestObjectiveKind.Talk, Description = "Позвать музыкантов", TargetId = "festival-bard", Optional = true },
        },
        Rewards = new QuestReward
        {
            Credits = 350,
            Items = { new QuestItemStack { ItemId = "harvest-pie", Quantity = 1 } },
            RelationDelta = 12,
            Reputation = { new QuestReputationDelta { Faction = FactionId.FreeTradersGuild, Amount = 5 } },
            AchievementId = "quest-seasonal-harvest",
        },
        Penalty = new QuestPenalty { RelationDelta = -6, Description = "Общий стол прошёл без вашего участия." },
        DeadlineSeconds = 600.0,
        Risk = QuestRiskLevel.None,
        Tags = { "seasonal", "autumn", "cooking" },
    };

    private static QuestDefinition SeasonalStormWatch() => new()
    {
        Id = "seasonal-storm-watch",
        Title = "Штормовое дежурство",
        Summary = "Помочь станции пережить сезонный шторм.",
        Description = "Сезонный шторм накроет орбиту через несколько часов. Нужно укрепить маяки и прикрыть гражданских.",
        Type = QuestType.Seasonal,
        Kind = QuestKind.Seasonal,
        Difficulty = 35,
        Repeat = QuestRepeatMode.Seasonal,
        RepeatCooldownSeconds = 900.0,
        Culture = QuestCulture.Martial,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "repair-beacons", Kind = QuestObjectiveKind.Build, Description = "Укрепить маяки", TargetId = "storm-beacon", RequiredCount = 2 },
            new QuestObjectiveDefinition { Id = "defend-station", Kind = QuestObjectiveKind.Defend, Description = "Прикрыть станцию", TargetId = "storm-station", RequiredCount = 1 },
        },
        Rewards = new QuestReward
        {
            Credits = 520,
            Reputation = { new QuestReputationDelta { Faction = FactionId.EmpireOfDawn, Amount = 6 } },
            Items = { new QuestItemStack { ItemId = "storm-badge", Quantity = 1 } },
        },
        Penalty = new QuestPenalty { Credits = 80, Description = "Шторм повредил маяки." },
        DeadlineSeconds = 540.0,
        Risk = QuestRiskLevel.Medium,
        Tags = { "seasonal", "winter", "defense" },
    };

    private static QuestDefinition SeasonalMeteorShower() => new()
    {
        Id = "seasonal-meteor-shower",
        Title = "Метеорный поток",
        Summary = "Собрать образцы метеоритов во время сезонного потока.",
        Description = "Раз в сезон небо становится щедрым на обломки. Успейте собрать их, пока не остыли.",
        Type = QuestType.Seasonal,
        Kind = QuestKind.Seasonal,
        Difficulty = 15,
        Repeat = QuestRepeatMode.Seasonal,
        RepeatCooldownSeconds = 600.0,
        Culture = QuestCulture.Scientific,
        Objectives =
        {
            new QuestObjectiveDefinition { Id = "collect-meteors", Kind = QuestObjectiveKind.Collect, Description = "Собрать метеориты", TargetId = "meteor-sample", RequiredCount = 3 },
        },
        Rewards = new QuestReward
        {
            Credits = 220,
            Items = { new QuestItemStack { ItemId = "meteorite", Quantity = 2 } },
        },
        Penalty = new QuestPenalty { Credits = 20 },
        DeadlineSeconds = 240.0,
        Risk = QuestRiskLevel.Low,
        Tags = { "seasonal", "summer", "collect" },
    };

    private static QuestDefinition[] Build()
    {
        var defs = new[]
        {
            StoryEchoSignal(),
            StoryPilgrimRoad(),
            StoryDarkRift(),
            StoryBeyondRift(),
            SideLostCargo(),
            SideOldDebt(),
            PersonalMissingApprentice(),
            FactionPatrolLedger(),
            FactionCaravanEscort(),
            FactionRustBounty(),
            ReligionPilgrimageAsh(),
            ReligionVigilAncestors(),
            InvestigationMissingMiner(),
            InvestigationCounterfeitRelic(),
            SurveyRimAnomaly(),
            SurveyPlanetBiome(),
            DeliveryMedicalRun(),
            DeliveryCourierLoop(),
            EscortMiningConvoy(),
            BountyRustPack(),
            BountyGiantFauna(),
            RescueCollapsedShaft(),
            RepairRelayTower(),
            RepairSalvageWreck(),
            DiplomacyTradeTalks(),
            CraftReactorCoil(),
            CookingMarketStew(),
            CookingSpicedBrew(),
            TradeGrainContract(),
            ArchaeologyKeepersVault(),
            ArchaeologyFossilSite(),
            ExplorationPhotoGrove(),
            ExplorationCuriousSpire(),
            ExplorationNomadTrail(),
            ExplorationBloodOath(),
            RaceCanyonCircuit(),
            RaceCourierSprint(),
            SeasonalHarvestFestival(),
            SeasonalStormWatch(),
            SeasonalMeteorShower(),
        };
        foreach (QuestDefinition definition in defs)
        {
            definition.Normalize();
        }

        return defs;
    }
}
