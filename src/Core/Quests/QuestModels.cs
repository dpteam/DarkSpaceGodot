using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;

namespace DarkSpace.Core.Quests;

/// <summary>Лимиты и общие строковые/числовые хелперы модуля заданий.</summary>
public static class QuestLimits
{
    /// <summary>Максимальное число записей журнала (включая завершённые).</summary>
    public const int MaxEntries = 128;

    /// <summary>Максимальное число одновременно активных заданий.</summary>
    public const int MaxActive = 16;

    /// <summary>Максимальное число отслеживаемых заданий.</summary>
    public const int MaxTracked = 3;

    /// <summary>Максимальное число целей в одном определении.</summary>
    public const int MaxObjectives = 12;

    /// <summary>Максимальное число выборов/веток в одном определении.</summary>
    public const int MaxChoices = 8;

    /// <summary>Максимальное число предметов в награде.</summary>
    public const int MaxRewardItems = 8;

    /// <summary>Максимальное число записей репутации в награде/последствии.</summary>
    public const int MaxReputationEntries = 8;

    /// <summary>Максимальное число тегов/флагов.</summary>
    public const int MaxTags = 16;

    /// <summary>Максимальная длина заголовка.</summary>
    public const int MaxTitleLength = 96;

    /// <summary>Максимальная длина описания/реплики.</summary>
    public const int MaxTextLength = 480;

    /// <summary>Максимальная длина короткой строки (id, имя NPC, предмет).</summary>
    public const int MaxShortLength = 64;

    /// <summary>Максимальная длина очереди выборов в состоянии цепочки.</summary>
    public const int MaxChainChoices = 32;

    /// <summary>Максимальное число цепочек в журнале.</summary>
    public const int MaxChains = 32;
}

/// <summary>Универсальные детерминированные хелперы модуля заданий.</summary>
public static class QuestMath
{
    /// <summary>Обрезает строку и ограничивает длину.</summary>
    /// <param name="value">Исходная строка.</param>
    /// <param name="maxLength">Максимальная длина.</param>
    /// <param name="fallback">Значение при пустой строке.</param>
    public static string Text(string? value, int maxLength, string fallback = "")
    {
        string trimmed = (value ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return fallback;
        }

        return maxLength > 0 && trimmed.Length > maxLength ? trimmed[..maxLength] : trimmed;
    }

    /// <summary>Клампит целое значение.</summary>
    public static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;

    /// <summary>Клампит конечное вещественное значение; NaN/∞ заменяются нижней границей.</summary>
    public static double Clamp(double value, double min, double max)
    {
        if (!double.IsFinite(value))
        {
            return min;
        }

        return value < min ? min : value > max ? max : value;
    }

    /// <summary>Округляет к ближайшему целому детерминированно.</summary>
    public static int Round(int value) => value;

    /// <summary>Конечное неотрицательное время или 0.</summary>
    public static double TimeOrZero(double value)
        => double.IsFinite(value) && value > 0.0 ? value : 0.0;
}

/// <summary>Связка «идентификатор предмета — количество» в награде.</summary>
public sealed class QuestItemStack
{
    /// <summary>Строковый id предмета/данных (без привязки к конкретному инвентарю).</summary>
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Количество (1..100000).</summary>
    public int Quantity { get; set; } = 1;

    /// <summary>Копия связки.</summary>
    public QuestItemStack Clone() => new() { ItemId = ItemId, Quantity = Quantity };

    /// <summary>Нормализует поля.</summary>
    public void Normalize()
    {
        ItemId = QuestMath.Text(ItemId, QuestLimits.MaxShortLength);
        Quantity = QuestMath.Clamp(Quantity, 1, 100000);
        if (ItemId.Length == 0)
        {
            ItemId = "unknown-item";
        }
    }
}

/// <summary>Изменение репутации у фракции.</summary>
public sealed class QuestReputationDelta
{
    /// <summary>Фракция.</summary>
    public FactionId Faction { get; set; } = FactionId.FreeTradersGuild;

    /// <summary>Дельта репутации (−1000..+1000).</summary>
    public int Amount { get; set; }

    /// <summary>Копия изменения.</summary>
    public QuestReputationDelta Clone() => new() { Faction = Faction, Amount = Amount };

    /// <summary>Нормализует поля.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(typeof(FactionId), Faction))
        {
            Faction = FactionId.FreeTradersGuild;
        }

        Amount = QuestMath.Clamp(Amount, -1000, 1000);
    }
}

/// <summary>Награда за задание: кредиты, предметы-данные, репутация, отношения, подарок, ачивка, титул, разблокировка.</summary>
public sealed class QuestReward
{
    /// <summary>Кредиты (0..1 000 000 000).</summary>
    public int Credits { get; set; }

    /// <summary>Предметы-данные.</summary>
    public List<QuestItemStack> Items { get; set; } = new();

    /// <summary>Репутация у фракций.</summary>
    public List<QuestReputationDelta> Reputation { get; set; } = new();

    /// <summary>Изменение отношения NPC/жителя (−1000..+1000).</summary>
    public int RelationDelta { get; set; }

    /// <summary>Id подарка (подарок NPC/romance-хук), если есть.</summary>
    public string GiftId { get; set; } = string.Empty;

    /// <summary>Id достижения, если есть.</summary>
    public string AchievementId { get; set; } = string.Empty;

    /// <summary>Титул/звание, если есть.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Id разблокировки/рецепта/метки, если есть.</summary>
    public string UnlockId { get; set; } = string.Empty;

    /// <summary>Пустая ли награда.</summary>
    public bool IsEmpty =>
        Credits == 0
        && (Items is null || Items.Count == 0)
        && (Reputation is null || Reputation.Count == 0)
        && RelationDelta == 0
        && string.IsNullOrEmpty(GiftId)
        && string.IsNullOrEmpty(AchievementId)
        && string.IsNullOrEmpty(Title)
        && string.IsNullOrEmpty(UnlockId);

    /// <summary>Глубокая копия награды.</summary>
    public QuestReward Clone()
    {
        var copy = new QuestReward
        {
            Credits = Credits,
            RelationDelta = RelationDelta,
            GiftId = GiftId,
            AchievementId = AchievementId,
            Title = Title,
            UnlockId = UnlockId,
        };
        if (Items is not null)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i] is not null)
                {
                    copy.Items.Add(Items[i].Clone());
                }
            }
        }

        if (Reputation is not null)
        {
            for (int i = 0; i < Reputation.Count; i++)
            {
                if (Reputation[i] is not null)
                {
                    copy.Reputation.Add(Reputation[i].Clone());
                }
            }
        }

        return copy;
    }

    /// <summary>Нормализует награду: лимиты, клампы, удаление пустых записей.</summary>
    public void Normalize()
    {
        Credits = QuestMath.Clamp(Credits, 0, 1_000_000_000);
        RelationDelta = QuestMath.Clamp(RelationDelta, -1000, 1000);
        GiftId = QuestMath.Text(GiftId, QuestLimits.MaxShortLength);
        AchievementId = QuestMath.Text(AchievementId, QuestLimits.MaxShortLength);
        Title = QuestMath.Text(Title, QuestLimits.MaxTitleLength);
        UnlockId = QuestMath.Text(UnlockId, QuestLimits.MaxShortLength);

        var items = new List<QuestItemStack>();
        if (Items is not null)
        {
            for (int i = 0; i < Items.Count && items.Count < QuestLimits.MaxRewardItems; i++)
            {
                QuestItemStack? item = Items[i];
                if (item is null)
                {
                    continue;
                }

                item.Normalize();
                items.Add(item);
            }
        }

        Items = items;

        var reputation = new List<QuestReputationDelta>();
        if (Reputation is not null)
        {
            for (int i = 0; i < Reputation.Count && reputation.Count < QuestLimits.MaxReputationEntries; i++)
            {
                QuestReputationDelta? entry = Reputation[i];
                if (entry is null)
                {
                    continue;
                }

                entry.Normalize();
                if (entry.Amount != 0)
                {
                    reputation.Add(entry);
                }
            }
        }

        Reputation = reputation;
    }

    /// <summary>Короткое описание награды для карточки журнала.</summary>
    public string Describe()
    {
        var parts = new List<string>();
        if (Credits > 0)
        {
            parts.Add(Credits.ToString(CultureInfo.InvariantCulture) + " кр");
        }

        if (RelationDelta != 0)
        {
            parts.Add("отношение " + (RelationDelta > 0 ? "+" : string.Empty)
                + RelationDelta.ToString(CultureInfo.InvariantCulture));
        }

        if (Reputation is not null)
        {
            for (int i = 0; i < Reputation.Count; i++)
            {
                QuestReputationDelta? rep = Reputation[i];
                if (rep is not null && rep.Amount != 0)
                {
                    parts.Add("реп. " + NpcText.FactionName(rep.Faction) + " "
                        + (rep.Amount > 0 ? "+" : string.Empty)
                        + rep.Amount.ToString(CultureInfo.InvariantCulture));
                }
            }
        }

        if (Items is not null)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                QuestItemStack? item = Items[i];
                if (item is not null)
                {
                    parts.Add(item.ItemId + " ×" + item.Quantity.ToString(CultureInfo.InvariantCulture));
                }
            }
        }

        if (!string.IsNullOrEmpty(GiftId))
        {
            parts.Add("подарок: " + GiftId);
        }

        if (!string.IsNullOrEmpty(AchievementId))
        {
            parts.Add("ачивка: " + AchievementId);
        }

        if (!string.IsNullOrEmpty(Title))
        {
            parts.Add("титул: " + Title);
        }

        if (!string.IsNullOrEmpty(UnlockId))
        {
            parts.Add("разблокировка: " + UnlockId);
        }

        return parts.Count == 0 ? "нет награды" : string.Join(" · ", parts);
    }
}

/// <summary>Штраф за провал/просрочку/оставление задания.</summary>
public sealed class QuestPenalty
{
    /// <summary>Штраф в кредитах (списывается/учитывается как данные).</summary>
    public int Credits { get; set; }

    /// <summary>Репутация у фракций (отрицательные дельты).</summary>
    public List<QuestReputationDelta> Reputation { get; set; } = new();

    /// <summary>Изменение отношения NPC.</summary>
    public int RelationDelta { get; set; }

    /// <summary>Прибавка к розыску (−6..+6).</summary>
    public int WantedDelta { get; set; }

    /// <summary>Текстовое описание риска/штрафа.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Пустой ли штраф.</summary>
    public bool IsEmpty =>
        Credits == 0
        && (Reputation is null || Reputation.Count == 0)
        && RelationDelta == 0
        && WantedDelta == 0
        && string.IsNullOrEmpty(Description);

    /// <summary>Глубокая копия штрафа.</summary>
    public QuestPenalty Clone()
    {
        var copy = new QuestPenalty
        {
            Credits = Credits,
            RelationDelta = RelationDelta,
            WantedDelta = WantedDelta,
            Description = Description,
        };
        if (Reputation is not null)
        {
            for (int i = 0; i < Reputation.Count; i++)
            {
                if (Reputation[i] is not null)
                {
                    copy.Reputation.Add(Reputation[i].Clone());
                }
            }
        }

        return copy;
    }

    /// <summary>Нормализует штраф.</summary>
    public void Normalize()
    {
        Credits = QuestMath.Clamp(Credits, 0, 1_000_000_000);
        RelationDelta = QuestMath.Clamp(RelationDelta, -1000, 1000);
        WantedDelta = QuestMath.Clamp(WantedDelta, -6, 6);
        Description = QuestMath.Text(Description, QuestLimits.MaxTextLength);
        var reputation = new List<QuestReputationDelta>();
        if (Reputation is not null)
        {
            for (int i = 0; i < Reputation.Count && reputation.Count < QuestLimits.MaxReputationEntries; i++)
            {
                QuestReputationDelta? entry = Reputation[i];
                if (entry is null)
                {
                    continue;
                }

                entry.Normalize();
                if (entry.Amount != 0)
                {
                    reputation.Add(entry);
                }
            }
        }

        Reputation = reputation;
    }

    /// <summary>Короткое описание риска/штрафа.</summary>
    public string Describe()
    {
        if (!string.IsNullOrEmpty(Description))
        {
            return Description;
        }

        var parts = new List<string>();
        if (Credits > 0)
        {
            parts.Add("−" + Credits.ToString(CultureInfo.InvariantCulture) + " кр");
        }

        if (RelationDelta != 0)
        {
            parts.Add("отношение " + RelationDelta.ToString(CultureInfo.InvariantCulture));
        }

        if (Reputation is not null)
        {
            for (int i = 0; i < Reputation.Count; i++)
            {
                QuestReputationDelta? rep = Reputation[i];
                if (rep is not null && rep.Amount != 0)
                {
                    parts.Add("реп. " + NpcText.FactionName(rep.Faction) + " "
                        + rep.Amount.ToString(CultureInfo.InvariantCulture));
                }
            }
        }

        if (WantedDelta > 0)
        {
            parts.Add("розыск +" + WantedDelta.ToString(CultureInfo.InvariantCulture));
        }

        return parts.Count == 0 ? "без штрафа" : string.Join(" · ", parts);
    }
}

/// <summary>Последствие выбора/ветки: данные для репутации, СМИ, дневника, флагов и следующей главы.</summary>
public sealed class QuestConsequence
{
    /// <summary>Дельта кредитов.</summary>
    public int CreditsDelta { get; set; }

    /// <summary>Дельта репутации у фракций.</summary>
    public List<QuestReputationDelta> Reputation { get; set; } = new();

    /// <summary>Дельта отношения NPC.</summary>
    public int RelationDelta { get; set; }

    /// <summary>Дельта религиозной/культурной репутации (−1000..+1000).</summary>
    public int ReligionDelta { get; set; }

    /// <summary>Заголовок для СМИ/Галнета (данные).</summary>
    public string MediaHeadline { get; set; } = string.Empty;

    /// <summary>Запись в дневник (данные).</summary>
    public string DiaryEntry { get; set; } = string.Empty;

    /// <summary>Флаг мира/игрока, который выставляется выбором.</summary>
    public string Flag { get; set; } = string.Empty;

    /// <summary>Id разблокировки.</summary>
    public string UnlockId { get; set; } = string.Empty;

    /// <summary>Id достижения.</summary>
    public string AchievementId { get; set; } = string.Empty;

    /// <summary>Титул.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Id следующего задания/главы, если выбор ведёт дальше.</summary>
    public string NextQuestId { get; set; } = string.Empty;

    /// <summary>Короткое описание последствия.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>Глубокая копия последствия.</summary>
    public QuestConsequence Clone()
    {
        var copy = new QuestConsequence
        {
            CreditsDelta = CreditsDelta,
            RelationDelta = RelationDelta,
            ReligionDelta = ReligionDelta,
            MediaHeadline = MediaHeadline,
            DiaryEntry = DiaryEntry,
            Flag = Flag,
            UnlockId = UnlockId,
            AchievementId = AchievementId,
            Title = Title,
            NextQuestId = NextQuestId,
            Summary = Summary,
        };
        if (Reputation is not null)
        {
            for (int i = 0; i < Reputation.Count; i++)
            {
                if (Reputation[i] is not null)
                {
                    copy.Reputation.Add(Reputation[i].Clone());
                }
            }
        }

        return copy;
    }

    /// <summary>Нормализует последствие.</summary>
    public void Normalize()
    {
        CreditsDelta = QuestMath.Clamp(CreditsDelta, -1_000_000_000, 1_000_000_000);
        RelationDelta = QuestMath.Clamp(RelationDelta, -1000, 1000);
        ReligionDelta = QuestMath.Clamp(ReligionDelta, -1000, 1000);
        MediaHeadline = QuestMath.Text(MediaHeadline, QuestLimits.MaxTitleLength);
        DiaryEntry = QuestMath.Text(DiaryEntry, QuestLimits.MaxTextLength);
        Flag = QuestMath.Text(Flag, QuestLimits.MaxShortLength);
        UnlockId = QuestMath.Text(UnlockId, QuestLimits.MaxShortLength);
        AchievementId = QuestMath.Text(AchievementId, QuestLimits.MaxShortLength);
        Title = QuestMath.Text(Title, QuestLimits.MaxTitleLength);
        NextQuestId = QuestMath.Text(NextQuestId, QuestLimits.MaxShortLength);
        Summary = QuestMath.Text(Summary, QuestLimits.MaxTextLength);
        var reputation = new List<QuestReputationDelta>();
        if (Reputation is not null)
        {
            for (int i = 0; i < Reputation.Count && reputation.Count < QuestLimits.MaxReputationEntries; i++)
            {
                QuestReputationDelta? entry = Reputation[i];
                if (entry is null)
                {
                    continue;
                }

                entry.Normalize();
                if (entry.Amount != 0)
                {
                    reputation.Add(entry);
                }
            }
        }

        Reputation = reputation;
    }
}

/// <summary>Выбор при сдаче/ветвлении задания.</summary>
public sealed class QuestChoiceDefinition
{
    /// <summary>Стабильный id выбора (например, «help»/«keep»).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Короткая подпись кнопки/пункта.</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>Пояснение последствий.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Требуемый флаг для доступности выбора (пусто — всегда доступен).</summary>
    public string RequiredFlag { get; set; } = string.Empty;

    /// <summary>Id ветки (для сюжетных глав).</summary>
    public string BranchId { get; set; } = string.Empty;

    /// <summary>Последствие выбора (данные).</summary>
    public QuestConsequence Consequence { get; set; } = new();

    /// <summary>Глубокая копия выбора.</summary>
    public QuestChoiceDefinition Clone() => new()
    {
        Id = Id,
        Label = Label,
        Description = Description,
        RequiredFlag = RequiredFlag,
        BranchId = BranchId,
        Consequence = Consequence?.Clone() ?? new QuestConsequence(),
    };

    /// <summary>Нормализует выбор.</summary>
    public void Normalize()
    {
        Id = QuestMath.Text(Id, QuestLimits.MaxShortLength, "choice");
        Label = QuestMath.Text(Label, QuestLimits.MaxTitleLength, Id);
        Description = QuestMath.Text(Description, QuestLimits.MaxTextLength);
        RequiredFlag = QuestMath.Text(RequiredFlag, QuestLimits.MaxShortLength);
        BranchId = QuestMath.Text(BranchId, QuestLimits.MaxShortLength);
        Consequence ??= new QuestConsequence();
        Consequence.Normalize();
    }
}

/// <summary>Цель (объектив) задания в определении.</summary>
public sealed class QuestObjectiveDefinition
{
    /// <summary>Стабильный id цели внутри задания.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Тип цели.</summary>
    public QuestObjectiveKind Kind { get; set; }

    /// <summary>Текст цели для журнала.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Id цели/места/предмета для сопоставления с событиями мира.</summary>
    public string TargetId { get; set; } = string.Empty;

    /// <summary>Отображаемое имя цели/места.</summary>
    public string TargetName { get; set; } = string.Empty;

    /// <summary>Требуемое количество (1..9999).</summary>
    public int RequiredCount { get; set; } = 1;

    /// <summary>Опциональная цель (не блокирует сдачу).</summary>
    public bool Optional { get; set; }

    /// <summary>Подсказка по локации (текст).</summary>
    public string LocationHint { get; set; } = string.Empty;

    /// <summary>Лимит времени на цель, с (0 — без лимита).</summary>
    public double TimeLimitSeconds { get; set; }

    /// <summary>Глубокая копия цели.</summary>
    public QuestObjectiveDefinition Clone() => new()
    {
        Id = Id,
        Kind = Kind,
        Description = Description,
        TargetId = TargetId,
        TargetName = TargetName,
        RequiredCount = RequiredCount,
        Optional = Optional,
        LocationHint = LocationHint,
        TimeLimitSeconds = TimeLimitSeconds,
    };

    /// <summary>Нормализует цель.</summary>
    public void Normalize()
    {
        Id = QuestMath.Text(Id, QuestLimits.MaxShortLength, "objective");
        if (!Enum.IsDefined(typeof(QuestObjectiveKind), Kind))
        {
            Kind = QuestObjectiveKind.Visit;
        }

        Description = QuestMath.Text(Description, QuestLimits.MaxTextLength, QuestEnumText.ObjectiveTitle(Kind));
        TargetId = QuestMath.Text(TargetId, QuestLimits.MaxShortLength);
        TargetName = QuestMath.Text(TargetName, QuestLimits.MaxTitleLength);
        RequiredCount = QuestMath.Clamp(RequiredCount, 1, 9999);
        LocationHint = QuestMath.Text(LocationHint, QuestLimits.MaxTitleLength);
        TimeLimitSeconds = QuestMath.TimeOrZero(TimeLimitSeconds);
    }
}

/// <summary>Требования к игроку и миру для выдачи/принятия задания.</summary>
public sealed class QuestRequirement
{
    /// <summary>Минимальный уровень/ранг пилота (0 — любой).</summary>
    public int MinLevel { get; set; }

    /// <summary>Минимальная репутация у фракции-заказчика/указанной фракции (−1000..1000).</summary>
    public int MinReputation { get; set; }

    /// <summary>Требуемая фракция (null — любая).</summary>
    public FactionId? Faction { get; set; }

    /// <summary>Требуемая культура.</summary>
    public QuestCulture Culture { get; set; }

    /// <summary>Требуемая вера.</summary>
    public QuestFaith Faith { get; set; }

    /// <summary>Требуемый индекс расы (−1 — любая).</summary>
    public int RaceIndex { get; set; } = -1;

    /// <summary>Требуемый архетип NPC/жителя (null — любой).</summary>
    public NpcArchetype? Archetype { get; set; }

    /// <summary>Требуемая черта характера NPC (null — любая).</summary>
    public NpcTrait? Trait { get; set; }

    /// <summary>Минимальное значение черты (0..100).</summary>
    public int MinTraitValue { get; set; }

    /// <summary>Максимальное значение черты (0..100; 0 — без верхней границы).</summary>
    public int MaxTraitValue { get; set; }

    /// <summary>Минимальное отношение NPC (0..1000).</summary>
    public int MinRelationship { get; set; }

    /// <summary>Требуемый флаг мира/игрока (пусто — нет).</summary>
    public string RequiredFlag { get; set; } = string.Empty;

    /// <summary>Запрещённый флаг (пусто — нет).</summary>
    public string ForbiddenFlag { get; set; } = string.Empty;

    /// <summary>Требуемый тип места (Any — любое).</summary>
    public QuestLocationKind LocationKind { get; set; }

    /// <summary>Проверяет, что профиль/контекст удовлетворяет требованиям.</summary>
    /// <param name="context">Контекст игрока/мира.</param>
    public bool IsSatisfiedBy(QuestContext? context)
    {
        if (context is null)
        {
            return MinLevel <= 0 && MinReputation <= 0 && Faction is null && Culture == QuestCulture.Any
                && Faith == QuestFaith.Any && RaceIndex < 0 && Archetype is null && Trait is null
                && MinRelationship <= 0 && string.IsNullOrEmpty(RequiredFlag) && string.IsNullOrEmpty(ForbiddenFlag)
                && LocationKind == QuestLocationKind.Any;
        }

        if (MinLevel > 0 && context.Level < MinLevel)
        {
            return false;
        }

        if (MinReputation != 0 && context.Reputation < MinReputation)
        {
            return false;
        }

        if (Faction is { } faction && context.Faction is { } ctxFaction && faction != ctxFaction)
        {
            return false;
        }

        if (Faction is not null && context.Faction is null)
        {
            return false;
        }

        if (Culture != QuestCulture.Any && context.Culture != Culture)
        {
            return false;
        }

        if (Faith != QuestFaith.Any && context.Faith != Faith)
        {
            return false;
        }

        if (RaceIndex >= 0 && context.RaceIndex != RaceIndex)
        {
            return false;
        }

        if (Archetype is { } archetype && context.Archetype is { } ctxArchetype && archetype != ctxArchetype)
        {
            return false;
        }

        if (Archetype is not null && context.Archetype is null)
        {
            return false;
        }

        if (Trait is { } trait)
        {
            if (context.Traits is null)
            {
                return false;
            }

            int value = context.Traits.Get(trait);
            if (value < MinTraitValue)
            {
                return false;
            }

            if (MaxTraitValue > 0 && value > MaxTraitValue)
            {
                return false;
            }
        }

        if (MinRelationship > 0 && context.Relationship < MinRelationship)
        {
            return false;
        }

        if (!string.IsNullOrEmpty(RequiredFlag) && !context.HasFlag(RequiredFlag))
        {
            return false;
        }

        if (!string.IsNullOrEmpty(ForbiddenFlag) && context.HasFlag(ForbiddenFlag))
        {
            return false;
        }

        if (LocationKind != QuestLocationKind.Any && context.SiteKind != LocationKind)
        {
            return false;
        }

        return true;
    }

    /// <summary>Глубокая копия требований.</summary>
    public QuestRequirement Clone() => new()
    {
        MinLevel = MinLevel,
        MinReputation = MinReputation,
        Faction = Faction,
        Culture = Culture,
        Faith = Faith,
        RaceIndex = RaceIndex,
        Archetype = Archetype,
        Trait = Trait,
        MinTraitValue = MinTraitValue,
        MaxTraitValue = MaxTraitValue,
        MinRelationship = MinRelationship,
        RequiredFlag = RequiredFlag,
        ForbiddenFlag = ForbiddenFlag,
        LocationKind = LocationKind,
    };

    /// <summary>Нормализует требования.</summary>
    public void Normalize()
    {
        MinLevel = QuestMath.Clamp(MinLevel, 0, 1000);
        MinReputation = QuestMath.Clamp(MinReputation, -1000, 1000);
        if (Faction is { } faction && !Enum.IsDefined(typeof(FactionId), faction))
        {
            Faction = null;
        }

        if (!Enum.IsDefined(typeof(QuestCulture), Culture))
        {
            Culture = QuestCulture.Any;
        }

        if (!Enum.IsDefined(typeof(QuestFaith), Faith))
        {
            Faith = QuestFaith.Any;
        }

        RaceIndex = RaceIndex < 0 ? -1 : Math.Min(RaceIndex, 4096);
        if (Archetype is { } archetype && !Enum.IsDefined(typeof(NpcArchetype), archetype))
        {
            Archetype = null;
        }

        if (Trait is { } trait && !Enum.IsDefined(typeof(NpcTrait), trait))
        {
            Trait = null;
        }

        MinTraitValue = QuestMath.Clamp(MinTraitValue, 0, 100);
        MaxTraitValue = QuestMath.Clamp(MaxTraitValue, 0, 100);
        if (MaxTraitValue > 0 && MaxTraitValue < MinTraitValue)
        {
            MaxTraitValue = MinTraitValue;
        }

        MinRelationship = QuestMath.Clamp(MinRelationship, 0, 1000);
        RequiredFlag = QuestMath.Text(RequiredFlag, QuestLimits.MaxShortLength);
        ForbiddenFlag = QuestMath.Text(ForbiddenFlag, QuestLimits.MaxShortLength);
        if (!Enum.IsDefined(typeof(QuestLocationKind), LocationKind))
        {
            LocationKind = QuestLocationKind.Any;
        }
    }
}

/// <summary>Контекст генерации/проверки задания: сид сайта/NPC, раса, фракция, культура, вера, уровень и репутация.</summary>
public sealed class QuestContext
{
    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Сид сайта/локации.</summary>
    public ulong SiteSeed { get; set; }

    /// <summary>Сид NPC-заказчика.</summary>
    public ulong NpcSeed { get; set; }

    /// <summary>Id локации/якоря.</summary>
    public string LocationId { get; set; } = string.Empty;

    /// <summary>Имя локации/поселения/станции.</summary>
    public string LocationName { get; set; } = string.Empty;

    /// <summary>Тип локации.</summary>
    public QuestLocationKind SiteKind { get; set; }

    /// <summary>Имя NPC-заказчика.</summary>
    public string NpcName { get; set; } = string.Empty;

    /// <summary>Архетип NPC-заказчика.</summary>
    public NpcArchetype? Archetype { get; set; }

    /// <summary>Фракция заказчика/локации.</summary>
    public FactionId? Faction { get; set; }

    /// <summary>Культура.</summary>
    public QuestCulture Culture { get; set; }

    /// <summary>Вера.</summary>
    public QuestFaith Faith { get; set; }

    /// <summary>Индекс расы (0+).</summary>
    public int RaceIndex { get; set; }

    /// <summary>Название расы.</summary>
    public string RaceName { get; set; } = string.Empty;

    /// <summary>Уровень/ранг игрока.</summary>
    public int Level { get; set; }

    /// <summary>Репутация у фракции (или общая).</summary>
    public int Reputation { get; set; }

    /// <summary>Отношение NPC к игроку 0..1000.</summary>
    public int Relationship { get; set; }

    /// <summary>Настроение NPC.</summary>
    public NpcMood Mood { get; set; }

    /// <summary>Черты NPC.</summary>
    public NpcTraits? Traits { get; set; }

    /// <summary>Игровое время, с.</summary>
    public double SimTime { get; set; }

    /// <summary>Сезон/фаза года.</summary>
    public QuestSeason Season { get; set; }

    /// <summary>Слот предложения (для изоляции сидов).</summary>
    public int QuestSlot { get; set; }

    /// <summary>Уже выполненные/недоступные id определений (для исключения повторов).</summary>
    public List<string> CompletedIds { get; set; } = new();

    /// <summary>Флаги мира/игрока.</summary>
    public List<string> Flags { get; set; } = new();

    /// <summary>Проверяет наличие флага.</summary>
    /// <param name="flag">Флаг.</param>
    public bool HasFlag(string flag)
    {
        if (string.IsNullOrEmpty(flag) || Flags is null)
        {
            return false;
        }

        for (int i = 0; i < Flags.Count; i++)
        {
            if (string.Equals(Flags[i], flag, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Проверяет, отмечен ли id как выполненный.</summary>
    /// <param name="definitionId">Id определения.</param>
    public bool IsCompleted(string definitionId)
    {
        if (string.IsNullOrEmpty(definitionId) || CompletedIds is null)
        {
            return false;
        }

        for (int i = 0; i < CompletedIds.Count; i++)
        {
            if (string.Equals(CompletedIds[i], definitionId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Глубокая копия контекста.</summary>
    public QuestContext Clone()
    {
        var copy = new QuestContext
        {
            WorldSeed = WorldSeed,
            SiteSeed = SiteSeed,
            NpcSeed = NpcSeed,
            LocationId = LocationId,
            LocationName = LocationName,
            SiteKind = SiteKind,
            NpcName = NpcName,
            Archetype = Archetype,
            Faction = Faction,
            Culture = Culture,
            Faith = Faith,
            RaceIndex = RaceIndex,
            RaceName = RaceName,
            Level = Level,
            Reputation = Reputation,
            Relationship = Relationship,
            Mood = Mood,
            Traits = Traits?.Clone(),
            SimTime = SimTime,
            Season = Season,
            QuestSlot = QuestSlot,
        };
        if (CompletedIds is not null)
        {
            copy.CompletedIds.AddRange(CompletedIds);
        }

        if (Flags is not null)
        {
            copy.Flags.AddRange(Flags);
        }

        return copy;
    }

    /// <summary>Нормализует контекст.</summary>
    public void Normalize()
    {
        LocationId = QuestMath.Text(LocationId, QuestLimits.MaxShortLength);
        LocationName = QuestMath.Text(LocationName, QuestLimits.MaxTitleLength);
        if (!Enum.IsDefined(typeof(QuestLocationKind), SiteKind))
        {
            SiteKind = QuestLocationKind.Any;
        }

        NpcName = QuestMath.Text(NpcName, QuestLimits.MaxShortLength);
        if (Archetype is { } archetype && !Enum.IsDefined(typeof(NpcArchetype), archetype))
        {
            Archetype = null;
        }

        if (Faction is { } faction && !Enum.IsDefined(typeof(FactionId), faction))
        {
            Faction = null;
        }

        if (!Enum.IsDefined(typeof(QuestCulture), Culture))
        {
            Culture = QuestCulture.Any;
        }

        if (!Enum.IsDefined(typeof(QuestFaith), Faith))
        {
            Faith = QuestFaith.Any;
        }

        RaceIndex = Math.Max(0, RaceIndex);
        RaceName = QuestMath.Text(RaceName, QuestLimits.MaxShortLength);
        Level = QuestMath.Clamp(Level, 0, 1000);
        Reputation = QuestMath.Clamp(Reputation, -1000, 1000);
        Relationship = QuestMath.Clamp(Relationship, 0, 1000);
        if (!Enum.IsDefined(typeof(NpcMood), Mood))
        {
            Mood = NpcMood.Calm;
        }

        SimTime = QuestMath.TimeOrZero(SimTime);
        if (!Enum.IsDefined(typeof(QuestSeason), Season))
        {
            Season = QuestSeason.Spring;
        }

        QuestSlot = Math.Max(0, QuestSlot);
        CompletedIds ??= new List<string>();
        Flags ??= new List<string>();
        CleanStrings(CompletedIds, QuestLimits.MaxTags * 4);
        CleanStrings(Flags, QuestLimits.MaxTags * 2);
    }

    private static void CleanStrings(List<string> list, int maxCount)
    {
        var cleaned = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < list.Count && cleaned.Count < maxCount; i++)
        {
            string value = QuestMath.Text(list[i], QuestLimits.MaxShortLength);
            if (value.Length > 0 && seen.Add(value))
            {
                cleaned.Add(value);
            }
        }

        list.Clear();
        list.AddRange(cleaned);
    }
}

/// <summary>Данные метки/waypoint для бесшовного мира (якорь, LOD/стриминг-подсказка, локальные координаты).</summary>
public sealed class QuestMarker
{
    /// <summary>Id локации/якоря в бесшовном мире.</summary>
    public string LocationId { get; set; } = string.Empty;

    /// <summary>Имя локации для HUD/журнала.</summary>
    public string LocationName { get; set; } = string.Empty;

    /// <summary>Тип локации.</summary>
    public QuestLocationKind LocationKind { get; set; }

    /// <summary>Ключ якоря/иерархии (например, «system:0/body:2/surface»).</summary>
    public string AnchorKey { get; set; } = string.Empty;

    /// <summary>Id цели/объекта внутри локации.</summary>
    public string TargetId { get; set; } = string.Empty;

    /// <summary>Подпись маркера.</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>Есть ли локальные координаты якоря.</summary>
    public bool HasLocalPosition { get; set; }

    /// <summary>Локальная X-координата в якоре, м.</summary>
    public double LocalX { get; set; }

    /// <summary>Локальная Y-координата в якоре, м.</summary>
    public double LocalY { get; set; }

    /// <summary>Локальная Z-координата в якоре, м.</summary>
    public double LocalZ { get; set; }

    /// <summary>Радиус стриминга/видимости маркера, м (0 — без подсказки).</summary>
    public double StreamRadiusMeters { get; set; }

    /// <summary>Копия метки.</summary>
    public QuestMarker Clone() => new()
    {
        LocationId = LocationId,
        LocationName = LocationName,
        LocationKind = LocationKind,
        AnchorKey = AnchorKey,
        TargetId = TargetId,
        Label = Label,
        HasLocalPosition = HasLocalPosition,
        LocalX = LocalX,
        LocalY = LocalY,
        LocalZ = LocalZ,
        StreamRadiusMeters = StreamRadiusMeters,
    };

    /// <summary>Нормализует метку.</summary>
    public void Normalize()
    {
        LocationId = QuestMath.Text(LocationId, QuestLimits.MaxShortLength);
        LocationName = QuestMath.Text(LocationName, QuestLimits.MaxTitleLength);
        if (!Enum.IsDefined(typeof(QuestLocationKind), LocationKind))
        {
            LocationKind = QuestLocationKind.Any;
        }

        AnchorKey = QuestMath.Text(AnchorKey, QuestLimits.MaxShortLength);
        TargetId = QuestMath.Text(TargetId, QuestLimits.MaxShortLength);
        Label = QuestMath.Text(Label, QuestLimits.MaxTitleLength);
        LocalX = QuestMath.Clamp(LocalX, -1_000_000.0, 1_000_000.0);
        LocalY = QuestMath.Clamp(LocalY, -1_000_000.0, 1_000_000.0);
        LocalZ = QuestMath.Clamp(LocalZ, -1_000_000.0, 1_000_000.0);
        StreamRadiusMeters = QuestMath.Clamp(StreamRadiusMeters, 0.0, 10_000_000.0);
    }
}

/// <summary>Хуки задания к MarkovReasoning/TTS/дневнику/СМИ/достижениям как данные.</summary>
public sealed class QuestHooks
{
    /// <summary>Тег/подсказка для Markov-реплик NPC.</summary>
    public string MarkovTag { get; set; } = string.Empty;

    /// <summary>Настроение/эмоция NPC для озвучки.</summary>
    public string MarkovEmotion { get; set; } = string.Empty;

    /// <summary>Текст для TTS (без управления синтезом из ядра).</summary>
    public string TtsText { get; set; } = string.Empty;

    /// <summary>Запись в дневник.</summary>
    public string DiaryEntry { get; set; } = string.Empty;

    /// <summary>Заголовок для СМИ/Галнета.</summary>
    public string MediaHeadline { get; set; } = string.Empty;

    /// <summary>Id достижения, которое засчитывается при завершении.</summary>
    public string AchievementId { get; set; } = string.Empty;

    /// <summary>Копия хуков.</summary>
    public QuestHooks Clone() => new()
    {
        MarkovTag = MarkovTag,
        MarkovEmotion = MarkovEmotion,
        TtsText = TtsText,
        DiaryEntry = DiaryEntry,
        MediaHeadline = MediaHeadline,
        AchievementId = AchievementId,
    };

    /// <summary>Нормализует хуки.</summary>
    public void Normalize()
    {
        MarkovTag = QuestMath.Text(MarkovTag, QuestLimits.MaxShortLength);
        MarkovEmotion = QuestMath.Text(MarkovEmotion, QuestLimits.MaxShortLength);
        TtsText = QuestMath.Text(TtsText, QuestLimits.MaxTextLength);
        DiaryEntry = QuestMath.Text(DiaryEntry, QuestLimits.MaxTextLength);
        MediaHeadline = QuestMath.Text(MediaHeadline, QuestLimits.MaxTitleLength);
        AchievementId = QuestMath.Text(AchievementId, QuestLimits.MaxShortLength);
    }
}

/// <summary>
/// Полное детерминированное определение задания/активности: тип, условия, цели, награды, риски,
/// выборы, повторы, срок, привязка к NPC/локации/культуре/вере и хуки к другим системам.
/// </summary>
public sealed class QuestDefinition
{
    /// <summary>Стабильный id определения (латиница/цифры/дефис).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Заголовок для журнала.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Краткое описание в одну строку.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>Подробное описание/брифинг.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Лор-крючок (без спойлеров и брендов).</summary>
    public string Lore { get; set; } = string.Empty;

    /// <summary>Тип задания.</summary>
    public QuestType Type { get; set; }

    /// <summary>Категория журнала.</summary>
    public QuestKind Kind { get; set; }

    /// <summary>Сложность 0..100.</summary>
    public int Difficulty { get; set; }

    /// <summary>Рекомендуемый уровень.</summary>
    public int RecommendedLevel { get; set; }

    /// <summary>Требования к игроку/миру.</summary>
    public QuestRequirement Requirements { get; set; } = new();

    /// <summary>Цели задания.</summary>
    public List<QuestObjectiveDefinition> Objectives { get; set; } = new();

    /// <summary>Награда.</summary>
    public QuestReward Rewards { get; set; } = new();

    /// <summary>Штраф/риск при провале.</summary>
    public QuestPenalty Penalty { get; set; } = new();

    /// <summary>Выборы при сдаче/ветвлении.</summary>
    public List<QuestChoiceDefinition> Choices { get; set; } = new();

    /// <summary>Повторяемость.</summary>
    public QuestRepeatMode Repeat { get; set; }

    /// <summary>Кулдаун повтора, с (0 — без кулдауна).</summary>
    public double RepeatCooldownSeconds { get; set; }

    /// <summary>Срок выполнения с момента принятия, с (0 — без срока).</summary>
    public double DeadlineSeconds { get; set; }

    /// <summary>Проваливать ли при истечении срока (иначе — просрочка с пометкой Expired).</summary>
    public bool FailOnTimeout { get; set; } = true;

    /// <summary>Уровень риска.</summary>
    public QuestRiskLevel Risk { get; set; }

    /// <summary>Культурная рамка.</summary>
    public QuestCulture Culture { get; set; }

    /// <summary>Религиозная рамка.</summary>
    public QuestFaith Faith { get; set; }

    /// <summary>Индекс расы заказчика/темы (−1 — любая).</summary>
    public int RaceIndex { get; set; } = -1;

    /// <summary>NPC-заказчик (для личных поручений и NPC-заданий).</summary>
    public ulong IssuerNpcId { get; set; }

    /// <summary>Имя NPC-заказчика.</summary>
    public string IssuerNpcName { get; set; } = string.Empty;

    /// <summary>Имя локации/места выдачи.</summary>
    public string IssuerLocation { get; set; } = string.Empty;

    /// <summary>Тема личного поручения (для Personal).</summary>
    public PersonalQuestTheme? Theme { get; set; }

    /// <summary>Редкое/уникальное поручение.</summary>
    public bool IsRare { get; set; }

    /// <summary>Требуется ли вернуться к NPC для отчёта.</summary>
    public bool ReturnToNpc { get; set; }

    /// <summary>Id сюжетной цепочки (если задание — глава).</summary>
    public string ChainId { get; set; } = string.Empty;

    /// <summary>Номер главы в цепочке (0 — не глава).</summary>
    public int ChapterIndex { get; set; }

    /// <summary>Метка/waypoint для бесшовного мира.</summary>
    public QuestMarker Marker { get; set; } = new();

    /// <summary>Хуки к Markov/TTS/дневнику/СМИ/достижениям.</summary>
    public QuestHooks Hooks { get; set; } = new();

    /// <summary>Реплика-просьба NPC (личные поручения).</summary>
    public string IntroLine { get; set; } = string.Empty;

    /// <summary>Реплика при принятии.</summary>
    public string AcceptLine { get; set; } = string.Empty;

    /// <summary>Реплика при отказе.</summary>
    public string DeclineLine { get; set; } = string.Empty;

    /// <summary>Реплика при возврате.</summary>
    public string ReturnLine { get; set; } = string.Empty;

    /// <summary>Реплика благодарности после сдачи.</summary>
    public string ThankLine { get; set; } = string.Empty;

    /// <summary>Теги для фильтров/поиска/сети.</summary>
    public List<string> Tags { get; set; } = new();

    /// <summary>Есть ли выбор при сдаче.</summary>
    public bool HasChoices => Choices is not null && Choices.Count > 0;

    /// <summary>Находит цель по id.</summary>
    /// <param name="objectiveId">Id цели.</param>
    public QuestObjectiveDefinition? FindObjective(string? objectiveId)
    {
        if (Objectives is null || string.IsNullOrEmpty(objectiveId))
        {
            return null;
        }

        for (int i = 0; i < Objectives.Count; i++)
        {
            if (Objectives[i] is not null && string.Equals(Objectives[i].Id, objectiveId, StringComparison.Ordinal))
            {
                return Objectives[i];
            }
        }

        return null;
    }

    /// <summary>Находит выбор по id.</summary>
    /// <param name="choiceId">Id выбора.</param>
    public QuestChoiceDefinition? FindChoice(string? choiceId)
    {
        if (Choices is null || string.IsNullOrEmpty(choiceId))
        {
            return null;
        }

        for (int i = 0; i < Choices.Count; i++)
        {
            if (Choices[i] is not null && string.Equals(Choices[i].Id, choiceId, StringComparison.Ordinal))
            {
                return Choices[i];
            }
        }

        return null;
    }

    /// <summary>Создаёт начальный прогресс по всем целям определения.</summary>
    public List<QuestObjectiveProgress> CreateProgress()
    {
        var list = new List<QuestObjectiveProgress>();
        if (Objectives is null)
        {
            return list;
        }

        for (int i = 0; i < Objectives.Count; i++)
        {
            QuestObjectiveDefinition? objective = Objectives[i];
            if (objective is null)
            {
                continue;
            }

            list.Add(new QuestObjectiveProgress
            {
                ObjectiveId = objective.Id,
                Current = 0,
                Required = objective.RequiredCount,
                Optional = objective.Optional,
                Completed = false,
            });
        }

        return list;
    }

    /// <summary>Глубокая копия определения.</summary>
    public QuestDefinition Clone()
    {
        var copy = new QuestDefinition
        {
            Id = Id,
            Title = Title,
            Summary = Summary,
            Description = Description,
            Lore = Lore,
            Type = Type,
            Kind = Kind,
            Difficulty = Difficulty,
            RecommendedLevel = RecommendedLevel,
            Requirements = Requirements?.Clone() ?? new QuestRequirement(),
            Rewards = Rewards?.Clone() ?? new QuestReward(),
            Penalty = Penalty?.Clone() ?? new QuestPenalty(),
            Repeat = Repeat,
            RepeatCooldownSeconds = RepeatCooldownSeconds,
            DeadlineSeconds = DeadlineSeconds,
            FailOnTimeout = FailOnTimeout,
            Risk = Risk,
            Culture = Culture,
            Faith = Faith,
            RaceIndex = RaceIndex,
            IssuerNpcId = IssuerNpcId,
            IssuerNpcName = IssuerNpcName,
            IssuerLocation = IssuerLocation,
            Theme = Theme,
            IsRare = IsRare,
            ReturnToNpc = ReturnToNpc,
            ChainId = ChainId,
            ChapterIndex = ChapterIndex,
            Marker = Marker?.Clone() ?? new QuestMarker(),
            Hooks = Hooks?.Clone() ?? new QuestHooks(),
            IntroLine = IntroLine,
            AcceptLine = AcceptLine,
            DeclineLine = DeclineLine,
            ReturnLine = ReturnLine,
            ThankLine = ThankLine,
        };
        if (Objectives is not null)
        {
            for (int i = 0; i < Objectives.Count; i++)
            {
                if (Objectives[i] is not null)
                {
                    copy.Objectives.Add(Objectives[i].Clone());
                }
            }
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

        if (Tags is not null)
        {
            copy.Tags.AddRange(Tags);
        }

        return copy;
    }

    /// <summary>Нормализует определение: перечисления, строки, коллекции, лимиты, уникальность id.</summary>
    public void Normalize()
    {
        Id = QuestMath.Text(Id, QuestLimits.MaxShortLength, "quest");
        Title = QuestMath.Text(Title, QuestLimits.MaxTitleLength, Id);
        Summary = QuestMath.Text(Summary, QuestLimits.MaxTextLength);
        Description = QuestMath.Text(Description, QuestLimits.MaxTextLength);
        Lore = QuestMath.Text(Lore, QuestLimits.MaxTextLength);
        if (!Enum.IsDefined(typeof(QuestType), Type))
        {
            Type = QuestType.Side;
        }

        if (!Enum.IsDefined(typeof(QuestKind), Kind))
        {
            Kind = QuestTypes.DefaultKind(Type);
        }

        Difficulty = QuestMath.Clamp(Difficulty, 0, 100);
        RecommendedLevel = QuestMath.Clamp(RecommendedLevel, 0, 1000);
        Requirements ??= new QuestRequirement();
        Requirements.Normalize();
        Rewards ??= new QuestReward();
        Rewards.Normalize();
        Penalty ??= new QuestPenalty();
        Penalty.Normalize();
        if (!Enum.IsDefined(typeof(QuestRepeatMode), Repeat))
        {
            Repeat = QuestRepeatMode.Unique;
        }

        RepeatCooldownSeconds = QuestMath.TimeOrZero(RepeatCooldownSeconds);
        DeadlineSeconds = QuestMath.TimeOrZero(DeadlineSeconds);
        if (!Enum.IsDefined(typeof(QuestRiskLevel), Risk))
        {
            Risk = QuestRiskLevel.Low;
        }

        if (!Enum.IsDefined(typeof(QuestCulture), Culture))
        {
            Culture = QuestCulture.Any;
        }

        if (!Enum.IsDefined(typeof(QuestFaith), Faith))
        {
            Faith = QuestFaith.Any;
        }

        RaceIndex = RaceIndex < 0 ? -1 : Math.Min(RaceIndex, 4096);
        IssuerNpcName = QuestMath.Text(IssuerNpcName, QuestLimits.MaxShortLength);
        IssuerLocation = QuestMath.Text(IssuerLocation, QuestLimits.MaxTitleLength);
        if (Theme is { } theme && !Enum.IsDefined(typeof(PersonalQuestTheme), theme))
        {
            Theme = null;
        }

        ChainId = QuestMath.Text(ChainId, QuestLimits.MaxShortLength);
        ChapterIndex = Math.Max(0, ChapterIndex);
        Marker ??= new QuestMarker();
        Marker.Normalize();
        Hooks ??= new QuestHooks();
        Hooks.Normalize();
        IntroLine = QuestMath.Text(IntroLine, QuestLimits.MaxTextLength);
        AcceptLine = QuestMath.Text(AcceptLine, QuestLimits.MaxTextLength);
        DeclineLine = QuestMath.Text(DeclineLine, QuestLimits.MaxTextLength);
        ReturnLine = QuestMath.Text(ReturnLine, QuestLimits.MaxTextLength);
        ThankLine = QuestMath.Text(ThankLine, QuestLimits.MaxTextLength);

        var objectives = new List<QuestObjectiveDefinition>();
        var seenObjectives = new HashSet<string>(StringComparer.Ordinal);
        if (Objectives is not null)
        {
            for (int i = 0; i < Objectives.Count && objectives.Count < QuestLimits.MaxObjectives; i++)
            {
                QuestObjectiveDefinition? objective = Objectives[i];
                if (objective is null)
                {
                    continue;
                }

                objective.Normalize();
                if (!seenObjectives.Add(objective.Id))
                {
                    objective.Id = QuestMath.Text(objective.Id + "-" + objectives.Count.ToString(CultureInfo.InvariantCulture), QuestLimits.MaxShortLength, "objective-" + objectives.Count.ToString(CultureInfo.InvariantCulture));
                    seenObjectives.Add(objective.Id);
                }

                objectives.Add(objective);
            }
        }

        if (objectives.Count == 0)
        {
            objectives.Add(new QuestObjectiveDefinition
            {
                Id = "complete",
                Kind = QuestObjectiveKind.Visit,
                Description = "Выполнить задание и отчитаться.",
                RequiredCount = 1,
            });
        }

        Objectives = objectives;

        var choices = new List<QuestChoiceDefinition>();
        var seenChoices = new HashSet<string>(StringComparer.Ordinal);
        if (Choices is not null)
        {
            for (int i = 0; i < Choices.Count && choices.Count < QuestLimits.MaxChoices; i++)
            {
                QuestChoiceDefinition? choice = Choices[i];
                if (choice is null)
                {
                    continue;
                }

                choice.Normalize();
                if (!seenChoices.Add(choice.Id))
                {
                    choice.Id = QuestMath.Text(choice.Id + "-" + choices.Count.ToString(CultureInfo.InvariantCulture), QuestLimits.MaxShortLength, "choice-" + choices.Count.ToString(CultureInfo.InvariantCulture));
                    seenChoices.Add(choice.Id);
                }

                choices.Add(choice);
            }
        }

        Choices = choices;

        var tags = new List<string>();
        var seenTags = new HashSet<string>(StringComparer.Ordinal);
        if (Tags is not null)
        {
            for (int i = 0; i < Tags.Count && tags.Count < QuestLimits.MaxTags; i++)
            {
                string tag = QuestMath.Text(Tags[i], QuestLimits.MaxShortLength);
                if (tag.Length > 0 && seenTags.Add(tag))
                {
                    tags.Add(tag);
                }
            }
        }

        Tags = tags;
    }
}

/// <summary>Прогресс одной цели в журнале.</summary>
public sealed class QuestObjectiveProgress
{
    /// <summary>Id цели из определения.</summary>
    public string ObjectiveId { get; set; } = string.Empty;

    /// <summary>Текущий прогресс.</summary>
    public int Current { get; set; }

    /// <summary>Требуемое количество.</summary>
    public int Required { get; set; } = 1;

    /// <summary>Опциональная цель.</summary>
    public bool Optional { get; set; }

    /// <summary>Цель выполнена.</summary>
    public bool Completed { get; set; }

    /// <summary>Оставшееся количество.</summary>
    public int Remaining => Math.Max(0, Required - Current);

    /// <summary>Глубокая копия прогресса.</summary>
    public QuestObjectiveProgress Clone() => new()
    {
        ObjectiveId = ObjectiveId,
        Current = Current,
        Required = Required,
        Optional = Optional,
        Completed = Completed,
    };

    /// <summary>Нормализует прогресс.</summary>
    public void Normalize()
    {
        ObjectiveId = QuestMath.Text(ObjectiveId, QuestLimits.MaxShortLength, "objective");
        Required = QuestMath.Clamp(Required, 1, 9999);
        Current = QuestMath.Clamp(Current, 0, Required);
        if (Current >= Required)
        {
            Completed = true;
        }

        if (Completed)
        {
            Current = Required;
        }
    }

    /// <summary>Добавляет прогресс с клампом; возвращает true, если цель стала выполненной.</summary>
    /// <param name="amount">Сколько добавить (отрицательные игнорируются).</param>
    public bool Advance(int amount)
    {
        if (Completed || amount <= 0)
        {
            return Completed;
        }

        // Считаем остаток, а не сумму: Current + int.MaxValue переполняет int и делает прогресс
        // отрицательным, после чего кламп обнулял бы уже набранные единицы (регресс вместо зачёта).
        int remaining = Required - Current;
        Current = amount >= remaining ? Required : Current + amount;
        if (Current >= Required)
        {
            Completed = true;
        }

        return Completed;
    }
}

/// <summary>Предложение задания, выданное NPC/доской/событием.</summary>
public sealed class QuestOffer
{
    /// <summary>Детерминированный стабильный id предложения/записи.</summary>
    public string OfferId { get; set; } = string.Empty;

    /// <summary>Слот выдачи (для изоляции сидов).</summary>
    public int Slot { get; set; }

    /// <summary>Определение задания (уже с подставленными именами).</summary>
    public QuestDefinition Definition { get; set; } = new();

    /// <summary>NPC-заказчик (0 — нет конкретного NPC).</summary>
    public ulong IssuerNpcId { get; set; }

    /// <summary>Имя NPC-заказчика.</summary>
    public string IssuerNpcName { get; set; } = string.Empty;

    /// <summary>Архетип NPC-заказчика.</summary>
    public NpcArchetype? IssuerArchetype { get; set; }

    /// <summary>Раса NPC-заказчика.</summary>
    public string IssuerRaceName { get; set; } = string.Empty;

    /// <summary>Имя локации/станции/поселения выдачи.</summary>
    public string LocationName { get; set; } = string.Empty;

    /// <summary>Время генерации, с.</summary>
    public double GeneratedAtSimTime { get; set; }

    /// <summary>Тема личного поручения, если применимо.</summary>
    public PersonalQuestTheme? Theme { get; set; }

    /// <summary>Реплика-просьба NPC.</summary>
    public string RequestLine { get; set; } = string.Empty;

    /// <summary>Реплика при принятии.</summary>
    public string AcceptLine { get; set; } = string.Empty;

    /// <summary>Реплика при отказе.</summary>
    public string DeclineLine { get; set; } = string.Empty;

    /// <summary>Реплика при возврате с отчётом.</summary>
    public string ReturnLine { get; set; } = string.Empty;

    /// <summary>Реплика благодарности.</summary>
    public string ThankLine { get; set; } = string.Empty;

    /// <summary>Редкое/уникальное предложение.</summary>
    public bool IsRare { get; set; }

    /// <summary>Хуки к другим системам.</summary>
    public QuestHooks Hooks { get; set; } = new();

    /// <summary>Глубокая копия предложения.</summary>
    public QuestOffer Clone()
    {
        var copy = new QuestOffer
        {
            OfferId = OfferId,
            Slot = Slot,
            Definition = Definition?.Clone() ?? new QuestDefinition(),
            IssuerNpcId = IssuerNpcId,
            IssuerNpcName = IssuerNpcName,
            IssuerArchetype = IssuerArchetype,
            IssuerRaceName = IssuerRaceName,
            LocationName = LocationName,
            GeneratedAtSimTime = GeneratedAtSimTime,
            Theme = Theme,
            RequestLine = RequestLine,
            AcceptLine = AcceptLine,
            DeclineLine = DeclineLine,
            ReturnLine = ReturnLine,
            ThankLine = ThankLine,
            IsRare = IsRare,
            Hooks = Hooks?.Clone() ?? new QuestHooks(),
        };
        return copy;
    }

    /// <summary>Нормализует предложение.</summary>
    public void Normalize()
    {
        OfferId = QuestMath.Text(OfferId, QuestLimits.MaxShortLength, "offer");
        Slot = Math.Max(0, Slot);
        Definition ??= new QuestDefinition();
        Definition.Normalize();
        IssuerNpcName = QuestMath.Text(IssuerNpcName, QuestLimits.MaxShortLength);
        if (IssuerArchetype is { } archetype && !Enum.IsDefined(typeof(NpcArchetype), archetype))
        {
            IssuerArchetype = null;
        }

        IssuerRaceName = QuestMath.Text(IssuerRaceName, QuestLimits.MaxShortLength);
        LocationName = QuestMath.Text(LocationName, QuestLimits.MaxTitleLength);
        GeneratedAtSimTime = QuestMath.TimeOrZero(GeneratedAtSimTime);
        if (Theme is { } theme && !Enum.IsDefined(typeof(PersonalQuestTheme), theme))
        {
            Theme = null;
        }

        RequestLine = QuestMath.Text(RequestLine, QuestLimits.MaxTextLength);
        AcceptLine = QuestMath.Text(AcceptLine, QuestLimits.MaxTextLength);
        DeclineLine = QuestMath.Text(DeclineLine, QuestLimits.MaxTextLength);
        ReturnLine = QuestMath.Text(ReturnLine, QuestLimits.MaxTextLength);
        ThankLine = QuestMath.Text(ThankLine, QuestLimits.MaxTextLength);
        Hooks ??= new QuestHooks();
        Hooks.Normalize();
    }
}

/// <summary>Форматирование определений и предложений по месту/расе/фракции (детерминированно).</summary>
public static class QuestText
{
    /// <summary>Подставляет плейсхолдеры <c>{site}</c>, <c>{npc}</c>, <c>{race}</c>, <c>{faction}</c>, <c>{culture}</c>, <c>{faith}</c>.</summary>
    /// <param name="template">Шаблон.</param>
    /// <param name="context">Контекст (может быть null).</param>
    public static string Format(string? template, QuestContext? context)
    {
        if (string.IsNullOrEmpty(template))
        {
            return string.Empty;
        }

        string site = QuestMath.Text(context?.LocationName, QuestLimits.MaxTitleLength, "станция");
        string npc = QuestMath.Text(context?.NpcName, QuestLimits.MaxShortLength, "житель");
        string race = QuestMath.Text(context?.RaceName, QuestLimits.MaxShortLength, "неизвестная раса");
        string faction = context?.Faction is { } f ? NpcText.FactionName(f) : "вольные пилоты";
        string culture = context is null ? "любая" : QuestEnumText.CultureTitle(context.Culture);
        string faith = context is null ? "любая" : QuestEnumText.FaithTitle(context.Faith);
        var builder = new StringBuilder(template);
        builder.Replace("{player}", "пилот");
        builder.Replace("{site}", site);
        builder.Replace("{npc}", npc);
        builder.Replace("{race}", race);
        builder.Replace("{faction}", faction);
        builder.Replace("{culture}", culture);
        builder.Replace("{faith}", faith);
        return builder.ToString();
    }
}
