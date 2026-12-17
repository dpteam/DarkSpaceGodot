using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Quests;

/// <summary>Ветка сюжетной главы: подпись выбора и переход к следующей главе/последствию.</summary>
public sealed class QuestChapterBranch
{
    /// <summary>Стабильный id ветки/выбора.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Подпись выбора.</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>Пояснение последствий.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Id следующей главы/задания (пусто — финал).</summary>
    public string NextChapterId { get; set; } = string.Empty;

    /// <summary>Последствие ветки (данные).</summary>
    public QuestConsequence Consequence { get; set; } = new();

    /// <summary>Глубокая копия ветки.</summary>
    public QuestChapterBranch Clone() => new()
    {
        Id = Id,
        Label = Label,
        Description = Description,
        NextChapterId = NextChapterId,
        Consequence = Consequence?.Clone() ?? new QuestConsequence(),
    };

    /// <summary>Нормализует ветку.</summary>
    public void Normalize()
    {
        Id = QuestMath.Text(Id, QuestLimits.MaxShortLength, "branch");
        Label = QuestMath.Text(Label, QuestLimits.MaxTitleLength, Id);
        Description = QuestMath.Text(Description, QuestLimits.MaxTextLength);
        NextChapterId = QuestMath.Text(NextChapterId, QuestLimits.MaxShortLength);
        Consequence ??= new QuestConsequence();
        Consequence.Normalize();
    }
}

/// <summary>Глава сюжетной кампании: индекс, задания, лор-крючок, переходы и ветки.</summary>
public sealed class QuestChapterDefinition
{
    /// <summary>Порядковый номер главы (0+).</summary>
    public int Index { get; set; }

    /// <summary>Стабильный id главы.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Заголовок главы.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Краткое описание.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>Лор-крючок без спойлеров и брендов.</summary>
    public string LoreHook { get; set; } = string.Empty;

    /// <summary>Id заданий, из которых состоит глава.</summary>
    public List<string> QuestIds { get; set; } = new();

    /// <summary>Id следующих глав (линейный переход, если нет выбора ветки).</summary>
    public List<string> NextChapterIds { get; set; } = new();

    /// <summary>Ветки выбора при завершении главы.</summary>
    public List<QuestChapterBranch> Branches { get; set; } = new();

    /// <summary>Глубокая копия главы.</summary>
    public QuestChapterDefinition Clone()
    {
        var copy = new QuestChapterDefinition
        {
            Index = Index,
            Id = Id,
            Title = Title,
            Summary = Summary,
            LoreHook = LoreHook,
        };
        if (QuestIds is not null)
        {
            copy.QuestIds.AddRange(QuestIds);
        }

        if (NextChapterIds is not null)
        {
            copy.NextChapterIds.AddRange(NextChapterIds);
        }

        if (Branches is not null)
        {
            for (int i = 0; i < Branches.Count; i++)
            {
                if (Branches[i] is not null)
                {
                    copy.Branches.Add(Branches[i].Clone());
                }
            }
        }

        return copy;
    }

    /// <summary>Нормализует главу.</summary>
    public void Normalize()
    {
        Index = Math.Max(0, Index);
        Id = QuestMath.Text(Id, QuestLimits.MaxShortLength, "chapter");
        Title = QuestMath.Text(Title, QuestLimits.MaxTitleLength, Id);
        Summary = QuestMath.Text(Summary, QuestLimits.MaxTextLength);
        LoreHook = QuestMath.Text(LoreHook, QuestLimits.MaxTextLength);
        QuestIds = CleanList(QuestIds, QuestLimits.MaxChoices);
        NextChapterIds = CleanList(NextChapterIds, QuestLimits.MaxChoices);
        var branches = new List<QuestChapterBranch>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (Branches is not null)
        {
            for (int i = 0; i < Branches.Count && branches.Count < QuestLimits.MaxChoices; i++)
            {
                QuestChapterBranch? branch = Branches[i];
                if (branch is null)
                {
                    continue;
                }

                branch.Normalize();
                if (seen.Add(branch.Id))
                {
                    branches.Add(branch);
                }
            }
        }

        Branches = branches;
    }

    private static List<string> CleanList(List<string>? source, int maxCount)
    {
        var list = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (source is null)
        {
            return list;
        }

        for (int i = 0; i < source.Count && list.Count < maxCount; i++)
        {
            string value = QuestMath.Text(source[i], QuestLimits.MaxShortLength);
            if (value.Length > 0 && seen.Add(value))
            {
                list.Add(value);
            }
        }

        return list;
    }
}

/// <summary>Сюжетная/побочная цепочка: набор глав, ветвлений и условий входа.</summary>
public sealed class QuestChainDefinition
{
    /// <summary>Стабильный id цепочки.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Заголовок цепочки.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Описание цепочки.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>Тип заданий цепочки (Story/Side/...).</summary>
    public QuestKind Kind { get; set; }

    /// <summary>Главы в порядке следования.</summary>
    public List<QuestChapterDefinition> Chapters { get; set; } = new();

    /// <summary>Требуемый уровень для старта.</summary>
    public int MinLevel { get; set; }

    /// <summary>Требуемая репутация для старта.</summary>
    public int MinReputation { get; set; }

    /// <summary>Награда за завершение всей цепочки.</summary>
    public QuestReward CompletionReward { get; set; } = new();

    /// <summary>Находит главу по id.</summary>
    /// <param name="chapterId">Id главы.</param>
    public QuestChapterDefinition? FindChapter(string? chapterId)
    {
        if (Chapters is null || string.IsNullOrEmpty(chapterId))
        {
            return null;
        }

        for (int i = 0; i < Chapters.Count; i++)
        {
            if (Chapters[i] is not null && string.Equals(Chapters[i].Id, chapterId, StringComparison.Ordinal))
            {
                return Chapters[i];
            }
        }

        return null;
    }

    /// <summary>Глубокая копия цепочки.</summary>
    public QuestChainDefinition Clone()
    {
        var copy = new QuestChainDefinition
        {
            Id = Id,
            Title = Title,
            Summary = Summary,
            Kind = Kind,
            MinLevel = MinLevel,
            MinReputation = MinReputation,
            CompletionReward = CompletionReward?.Clone() ?? new QuestReward(),
        };
        if (Chapters is not null)
        {
            for (int i = 0; i < Chapters.Count; i++)
            {
                if (Chapters[i] is not null)
                {
                    copy.Chapters.Add(Chapters[i].Clone());
                }
            }
        }

        return copy;
    }

    /// <summary>Нормализует цепочку.</summary>
    public void Normalize()
    {
        Id = QuestMath.Text(Id, QuestLimits.MaxShortLength, "chain");
        Title = QuestMath.Text(Title, QuestLimits.MaxTitleLength, Id);
        Summary = QuestMath.Text(Summary, QuestLimits.MaxTextLength);
        if (!Enum.IsDefined(typeof(QuestKind), Kind))
        {
            Kind = QuestKind.Story;
        }

        MinLevel = QuestMath.Clamp(MinLevel, 0, 1000);
        MinReputation = QuestMath.Clamp(MinReputation, -1000, 1000);
        CompletionReward ??= new QuestReward();
        CompletionReward.Normalize();
        var chapters = new List<QuestChapterDefinition>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (Chapters is not null)
        {
            for (int i = 0; i < Chapters.Count; i++)
            {
                QuestChapterDefinition? chapter = Chapters[i];
                if (chapter is null)
                {
                    continue;
                }

                chapter.Normalize();
                if (seen.Add(chapter.Id))
                {
                    chapters.Add(chapter);
                }
            }
        }

        Chapters = chapters;
    }
}

/// <summary>Запись о сделанном выборе в цепочке.</summary>
public sealed class QuestChoiceRecord
{
    /// <summary>Id главы/задания.</summary>
    public string ChapterId { get; set; } = string.Empty;

    /// <summary>Id выбора/ветки.</summary>
    public string ChoiceId { get; set; } = string.Empty;

    /// <summary>Игровое время выбора, с.</summary>
    public double SimTime { get; set; }

    /// <summary>Копия записи.</summary>
    public QuestChoiceRecord Clone() => new() { ChapterId = ChapterId, ChoiceId = ChoiceId, SimTime = SimTime };

    /// <summary>Нормализует запись.</summary>
    public void Normalize()
    {
        ChapterId = QuestMath.Text(ChapterId, QuestLimits.MaxShortLength);
        ChoiceId = QuestMath.Text(ChoiceId, QuestLimits.MaxShortLength);
        SimTime = QuestMath.TimeOrZero(SimTime);
    }
}

/// <summary>Прогресс цепочки в журнале: начата, текущие/завершённые главы, выборы и флаги.</summary>
public sealed class QuestChainState
{
    /// <summary>Id цепочки.</summary>
    public string ChainId { get; set; } = string.Empty;

    /// <summary>Цепочка начата.</summary>
    public bool Started { get; set; }

    /// <summary>Цепочка завершена.</summary>
    public bool Completed { get; set; }

    /// <summary>Текущие доступные главы.</summary>
    public List<string> CurrentChapterIds { get; set; } = new();

    /// <summary>Завершённые главы.</summary>
    public List<string> CompletedChapterIds { get; set; } = new();

    /// <summary>История выборов.</summary>
    public List<QuestChoiceRecord> Choices { get; set; } = new();

    /// <summary>Флаги, выставленные цепочкой.</summary>
    public List<string> Flags { get; set; } = new();

    /// <summary>Глубокая копия состояния цепочки.</summary>
    public QuestChainState Clone()
    {
        var copy = new QuestChainState
        {
            ChainId = ChainId,
            Started = Started,
            Completed = Completed,
        };
        if (CurrentChapterIds is not null)
        {
            copy.CurrentChapterIds.AddRange(CurrentChapterIds);
        }

        if (CompletedChapterIds is not null)
        {
            copy.CompletedChapterIds.AddRange(CompletedChapterIds);
        }

        if (Flags is not null)
        {
            copy.Flags.AddRange(Flags);
        }

        if (Choices is not null)
        {
            for (int i = 0; i < Choices.Count; i++)
            {
                if (Choices[i] is not null)
                {
                    copy.Choices.Add(Choices[i].Clone());
                }
            }
        }

        return copy;
    }

    /// <summary>Нормализует состояние цепочки.</summary>
    public void Normalize()
    {
        ChainId = QuestMath.Text(ChainId, QuestLimits.MaxShortLength);
        CurrentChapterIds = Clean(CurrentChapterIds, QuestLimits.MaxChoices);
        CompletedChapterIds = Clean(CompletedChapterIds, QuestLimits.MaxChoices * 2);
        Flags = Clean(Flags, QuestLimits.MaxTags * 2);
        var choices = new List<QuestChoiceRecord>();
        if (Choices is not null)
        {
            for (int i = 0; i < Choices.Count && choices.Count < QuestLimits.MaxChainChoices; i++)
            {
                QuestChoiceRecord? record = Choices[i];
                if (record is null)
                {
                    continue;
                }

                record.Normalize();
                if (record.ChapterId.Length > 0 && record.ChoiceId.Length > 0)
                {
                    choices.Add(record);
                }
            }
        }

        Choices = choices;
    }

    private static List<string> Clean(List<string>? source, int maxCount)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (source is null)
        {
            return result;
        }

        for (int i = 0; i < source.Count && result.Count < maxCount; i++)
        {
            string value = QuestMath.Text(source[i], QuestLimits.MaxShortLength);
            if (value.Length > 0 && seen.Add(value))
            {
                result.Add(value);
            }
        }

        return result;
    }
}

/// <summary>Каталог сюжетных и побочных цепочек (главы, ветки, лор-крючки).</summary>
public static class QuestChainCatalog
{
    private static readonly QuestChainDefinition[] Chains = BuildChains();

    /// <summary>Все цепочки.</summary>
    public static IReadOnlyList<QuestChainDefinition> All => Chains;

    /// <summary>Находит цепочку по id.</summary>
    /// <param name="chainId">Id цепочки.</param>
    public static QuestChainDefinition? Get(string? chainId)
    {
        if (string.IsNullOrEmpty(chainId))
        {
            return null;
        }

        for (int i = 0; i < Chains.Length; i++)
        {
            if (string.Equals(Chains[i].Id, chainId, StringComparison.Ordinal))
            {
                return Chains[i];
            }
        }

        return null;
    }

    /// <summary>Основная стартовая сюжетная кампания «Эхо Архитектора».</summary>
    public static QuestChainDefinition StoryCampaign => Chains[0];

    /// <summary>Побочная цепочка станции «Долги станции».</summary>
    public static QuestChainDefinition SideChain => Chains[1];

    private static QuestChainDefinition[] BuildChains()
    {
        var story = new QuestChainDefinition
        {
            Id = "ark-echo",
            Title = "Эхо Архитектора",
            Summary = "Стартовая сюжетная кампания о сигнале из-под руин, паломниках Прихода и Тёмном Разрыве на краю системы.",
            Kind = QuestKind.Story,
            CompletionReward = new QuestReward
            {
                Credits = 1500,
                Reputation = { new QuestReputationDelta { Faction = DarkSpace.Core.Factions.FactionId.GreatArchitectCult, Amount = 20 } },
                RelationDelta = 25,
                Title = "Голос за Разрывом",
                AchievementId = "story-ark-echo",
                UnlockId = "ark-echo-ending",
                Items = { new QuestItemStack { ItemId = "ark-echo-shard", Quantity = 1 } },
            },
        };
        story.Chapters.Add(new QuestChapterDefinition
        {
            Index = 0,
            Id = "ark-echo-1",
            Title = "Эхо Архитектора",
            Summary = "На руинах орбитального маяка проснулся повторяющийся сигнал. Кто-то или что-то зовёт пилотов.",
            LoreHook = "Великий Архитектор не отвечает на молитвы. Но иногда отвечает эхо его чертежей.",
            QuestIds = { "story-echo-signal" },
            NextChapterIds = { "ark-echo-2" },
        });
        story.Chapters.Add(new QuestChapterDefinition
        {
            Index = 1,
            Id = "ark-echo-2",
            Title = "Приход к Разрыву",
            Summary = "Паломники Прихода собираются у храма на орбите: одни просят помочь донести реликвию, другие — оставить её себе.",
            LoreHook = "Приход учит: реликвия — это не вещь, а вопрос, который вещь задаёт.",
            QuestIds = { "story-pilgrim-road" },
            Branches =
            {
                new QuestChapterBranch
                {
                    Id = "help",
                    Label = "Помочь паломникам",
                    Description = "Отнести реликвию в храм и выслушать жрецов. Репутация Прихода растёт.",
                    NextChapterId = "ark-echo-3",
                    Consequence = new QuestConsequence
                    {
                        Reputation = { new QuestReputationDelta { Faction = DarkSpace.Core.Factions.FactionId.GreatArchitectCult, Amount = 10 } },
                        RelationDelta = 15,
                        ReligionDelta = 10,
                        Flag = "ark-helped",
                        MediaHeadline = "Пилигримы благодарят пилота за возвращённую реликвию",
                        DiaryEntry = "Реликвия вернулась в храм. Жрецы смотрят на Разрыв иначе, чем раньше.",
                        Summary = "Реликвия доставлена в храм.",
                    },
                },
                new QuestChapterBranch
                {
                    Id = "keep",
                    Label = "Оставить реликвию себе",
                    Description = "Реликвия стоит денег и, возможно, ответов. Приход этого не забудет.",
                    NextChapterId = "ark-echo-3",
                    Consequence = new QuestConsequence
                    {
                        CreditsDelta = 400,
                        Reputation = { new QuestReputationDelta { Faction = DarkSpace.Core.Factions.FactionId.GreatArchitectCult, Amount = -8 } },
                        RelationDelta = -10,
                        ReligionDelta = -8,
                        Flag = "ark-kept",
                        MediaHeadline = "Реликвия Прихода исчезла по дороге к храму",
                        DiaryEntry = "Реликвия осталась у меня. Жрецы молчат, но смотрят.",
                        Summary = "Реликвия осталась у пилота.",
                    },
                },
            },
        });
        story.Chapters.Add(new QuestChapterDefinition
        {
            Index = 2,
            Id = "ark-echo-3",
            Title = "Тёмный Разрыв",
            Summary = "Сигнал ведёт к разлому, где приборы показывают пустоту с температурой звезды.",
            LoreHook = "Тёмный Разрыв не злится и не милосерден. Он просто открыт.",
            QuestIds = { "story-dark-rift" },
            Branches =
            {
                new QuestChapterBranch
                {
                    Id = "seal",
                    Label = "Запечатать разрыв",
                    Description = "Стабилизировать маяки и закрыть трещину. Безопаснее для системы.",
                    NextChapterId = "ark-echo-4",
                    Consequence = new QuestConsequence
                    {
                        Flag = "ark-sealed",
                        Reputation = { new QuestReputationDelta { Faction = DarkSpace.Core.Factions.FactionId.EmpireOfDawn, Amount = 8 } },
                        MediaHeadline = "Тёмный Разрыв временно стабилен",
                        DiaryEntry = "Разрыв затянулся. На несколько часов это точно.",
                        Summary = "Разрыв запечатан.",
                    },
                },
                new QuestChapterBranch
                {
                    Id = "study",
                    Label = "Изучить разрыв",
                    Description = "Собрать данные ценой риска. Орден Хранителей и учёные оценят.",
                    NextChapterId = "ark-echo-4",
                    Consequence = new QuestConsequence
                    {
                        Flag = "ark-studied",
                        Reputation = { new QuestReputationDelta { Faction = DarkSpace.Core.Factions.FactionId.OrderOfKeepers, Amount = 8 } },
                        MediaHeadline = "Учёные получили данные из Тёмного Разрыва",
                        DiaryEntry = "Приборы записали шёпот Разрыва. Записи пахнут озоном.",
                        Summary = "Разрыв изучен.",
                    },
                },
            },
        });
        story.Chapters.Add(new QuestChapterDefinition
        {
            Index = 3,
            Id = "ark-echo-4",
            Title = "Свет за Разрывом",
            Summary = "По ту сторону разрыва отвечает голос. Это не Архитектор. Но он тоже ждёт решения.",
            LoreHook = "У каждого разрыва есть два берега. Вопрос лишь в том, какой ты выберешь называть своим.",
            QuestIds = { "story-beyond-rift" },
            Branches =
            {
                new QuestChapterBranch
                {
                    Id = "dawn",
                    Label = "Ответить на сигнал",
                    Description = "Открыть канал и оставить Разрыв под присмотром. Мир узнает, что он не один.",
                    Consequence = new QuestConsequence
                    {
                        Flag = "ark-dawn",
                        Reputation = { new QuestReputationDelta { Faction = DarkSpace.Core.Factions.FactionId.EmpireOfDawn, Amount = 12 } },
                        MediaHeadline = "Пилот установил контакт за Тёмным Разрывом",
                        DiaryEntry = "Я ответил. Тишина ответила мне. Кажется, теперь нас двое.",
                        AchievementId = "story-ark-echo-dawn",
                        Summary = "Контакт установлен.",
                    },
                },
                new QuestChapterBranch
                {
                    Id = "silence",
                    Label = "Сохранить молчание",
                    Description = "Закрыть канал и передать координаты только тем, кому доверяешь.",
                    Consequence = new QuestConsequence
                    {
                        Flag = "ark-silence",
                        Reputation = { new QuestReputationDelta { Faction = DarkSpace.Core.Factions.FactionId.OrderOfKeepers, Amount = 12 } },
                        MediaHeadline = "Координаты Тёмного Разрыва не опубликованы",
                        DiaryEntry = "Я промолчал. Иногда молчание — это тоже карта.",
                        AchievementId = "story-ark-echo-silence",
                        Summary = "Молчание сохранено.",
                    },
                },
            },
        });
        var side = new QuestChainDefinition
        {
            Id = "station-debts",
            Title = "Долги станции",
            Summary = "Небольшая побочная цепочка о потерянном грузе и старом долге у доков.",
            Kind = QuestKind.Side,
            CompletionReward = new QuestReward
            {
                Credits = 300,
                RelationDelta = 10,
                Title = "Надёжный контрагент",
            },
        };
        side.Chapters.Add(new QuestChapterDefinition
        {
            Index = 0,
            Id = "debts-1",
            Title = "Пропавший груз",
            Summary = "Контейнер с лекарствами не дошёл до дока.",
            LoreHook = "На станции всё теряется. Кроме долгов.",
            QuestIds = { "side-lost-cargo" },
            NextChapterIds = { "debts-2" },
        });
        side.Chapters.Add(new QuestChapterDefinition
        {
            Index = 1,
            Id = "debts-2",
            Title = "Старый долг",
            Summary = "Нашёлся тот, кто помнит старый долг станции.",
            LoreHook = "Долг — это единственная валюта, которую нельзя подделать.",
            QuestIds = { "side-old-debt" },
        });

        foreach (QuestChainDefinition chain in new[] { story, side })
        {
            chain.Normalize();
        }

        return new[] { story, side };
    }
}
