using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Romance;

/// <summary>Правила перехода между стадиями отношений.</summary>
/// <remarks>
/// Явные флаги (брак, вдовство, разрыв) важнее шкал: свадьбу нельзя «перерасти»
/// обратно во флирт, а вдовство не сбрасывается течением времени.
/// </remarks>
public static class RomanceStageRules
{
    /// <summary>Порог симпатии для знакомства.</summary>
    public const int AcquaintanceAffection = 60;

    /// <summary>Порог симпатии для флирта.</summary>
    public const int FlirtingAffection = 220;

    /// <summary>Порог влечения для флирта.</summary>
    public const int FlirtingAttraction = 180;

    /// <summary>Порог симпатии для свиданий.</summary>
    public const int DatingAffection = 420;

    /// <summary>Порог влечения для свиданий.</summary>
    public const int DatingAttraction = 350;

    /// <summary>Порог симпатии для пары.</summary>
    public const int CoupleAffection = 650;

    /// <summary>Порог доверия для пары.</summary>
    public const int CoupleTrust = 500;

    /// <summary>Порог привязанности для пары.</summary>
    public const int CoupleAttachment = 400;

    /// <summary>Минимум свиданий для пары.</summary>
    public const int CoupleDates = 3;

    /// <summary>Порог обиды, при котором отношения считаются разорванными.</summary>
    public const int EstrangedGrievance = 700;

    /// <summary>Вычисляет стадию по шкалам и флагам.</summary>
    /// <param name="stats">Шкалы отношений.</param>
    /// <param name="isMarried">Зарегистрирован ли брак.</param>
    /// <param name="isBetrothed">Есть ли помолвка.</param>
    /// <param name="isWidowed">Овдовел ли участник.</param>
    /// <param name="isBrokenUp">Был ли разрыв.</param>
    /// <param name="dateCount">Число свиданий.</param>
    /// <param name="interactionCount">Число действий.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="stats"/> равен <see langword="null"/>.</exception>
    public static RomanceStage Resolve(
        RomanceStats stats,
        bool isMarried,
        bool isBetrothed,
        bool isWidowed,
        bool isBrokenUp,
        int dateCount,
        int interactionCount)
    {
        ArgumentNullException.ThrowIfNull(stats);
        if (isWidowed)
        {
            return RomanceStage.Widowed;
        }

        if (isBrokenUp || stats.Grievance >= EstrangedGrievance)
        {
            return RomanceStage.Estranged;
        }

        if (isMarried)
        {
            return RomanceStage.Married;
        }

        if (isBetrothed)
        {
            return RomanceStage.Betrothed;
        }

        if (stats.Affection >= CoupleAffection
            && stats.Trust >= CoupleTrust
            && stats.Attachment >= CoupleAttachment
            && dateCount >= CoupleDates)
        {
            return RomanceStage.Couple;
        }

        if (stats.Affection >= DatingAffection
            && stats.Attraction >= DatingAttraction
            && stats.Trust >= 260
            && dateCount >= 1)
        {
            return RomanceStage.Dating;
        }

        if (stats.Affection >= FlirtingAffection
            && stats.Attraction >= FlirtingAttraction
            && stats.Trust >= 120)
        {
            return RomanceStage.Flirting;
        }

        if (stats.Affection >= AcquaintanceAffection || stats.Trust >= 80 || interactionCount > 0)
        {
            return RomanceStage.Acquaintance;
        }

        return RomanceStage.Stranger;
    }

    /// <summary>Возвращает русское название стадии.</summary>
    /// <param name="stage">Стадия.</param>
    public static string Name(RomanceStage stage) => stage switch
    {
        RomanceStage.Stranger => "незнакомцы",
        RomanceStage.Acquaintance => "знакомство",
        RomanceStage.Flirting => "флирт",
        RomanceStage.Dating => "свидания",
        RomanceStage.Couple => "пара",
        RomanceStage.Betrothed => "помолвка",
        RomanceStage.Married => "брак",
        RomanceStage.Estranged => "разрыв",
        RomanceStage.Widowed => "вдовство",
        _ => "неизвестно",
    };

    /// <summary>Проверяет, достигнута ли минимальная стадия.</summary>
    /// <param name="actual">Текущая стадия.</param>
    /// <param name="minimum">Требуемая стадия.</param>
    public static bool AtLeast(RomanceStage actual, RomanceStage minimum)
    {
        if (actual is RomanceStage.Estranged or RomanceStage.Widowed)
        {
            return false;
        }

        return StageOrder(actual) >= StageOrder(minimum);
    }

    /// <summary>Порядковый номер романтической стадии (без разрыва и вдовства).</summary>
    /// <param name="stage">Стадия.</param>
    public static int StageOrder(RomanceStage stage) => stage switch
    {
        RomanceStage.Stranger => 0,
        RomanceStage.Acquaintance => 1,
        RomanceStage.Flirting => 2,
        RomanceStage.Dating => 3,
        RomanceStage.Couple => 4,
        RomanceStage.Betrothed => 5,
        RomanceStage.Married => 6,
        _ => -1,
    };
}

/// <summary>Запись кулдауна действия.</summary>
public sealed class RomanceCooldownEntry
{
    /// <summary>Действие.</summary>
    public RomanceActionKind Action { get; set; }

    /// <summary>Игровая секунда последнего применения.</summary>
    public long LastSecond { get; set; }

    /// <summary>Сколько раз действие применялось.</summary>
    public int Count { get; set; }

    /// <summary>Копия записи.</summary>
    public RomanceCooldownEntry Clone() => new()
    {
        Action = Action,
        LastSecond = LastSecond,
        Count = Count,
    };

    /// <summary>Нормализует запись.</summary>
    public void Normalize()
    {
        if (!RomanceJson.IsDefined(Action))
        {
            Action = RomanceActionKind.Compliment;
        }

        LastSecond = Math.Max(0L, LastSecond);
        Count = RomanceJson.Clamp(Count, 0, 1000000);
    }
}

/// <summary>Романтические отношения между владельцем состояния и целью.</summary>
/// <remarks>
/// Класс — данные: он не меняет мир и не вызывает UI. Все переходы выполняются
/// явными методами и <see cref="Normalize"/>, поэтому JSON-загрузка не может
/// оставить несогласованные флаги.
/// </remarks>
public sealed class RomanceRelationship
{
    /// <summary>Максимум записей истории.</summary>
    public const int MaxHistory = 32;

    /// <summary>Максимум записей подарков.</summary>
    public const int MaxGifts = 16;

    /// <summary>Максимум записей свиданий.</summary>
    public const int MaxDates = 16;

    /// <summary>Максимум кулдаунов.</summary>
    public const int MaxCooldowns = 12;

    /// <summary>Владелец отношений (игрок).</summary>
    public ulong OwnerId { get; set; }

    /// <summary>Цель отношений (NPC или игрок).</summary>
    public ulong TargetId { get; set; }

    /// <summary>Тип цели.</summary>
    public RomanceTargetKind TargetKind { get; set; }

    /// <summary>Имя цели.</summary>
    public string TargetName { get; set; } = string.Empty;

    /// <summary>Сид отношений.</summary>
    public ulong Seed { get; set; }

    /// <summary>Текущая стадия.</summary>
    public RomanceStage Stage { get; set; }

    /// <summary>Помолвка состоялась.</summary>
    public bool IsBetrothed { get; set; }

    /// <summary>Брак зарегистрирован.</summary>
    public bool IsMarried { get; set; }

    /// <summary>Участник овдовел.</summary>
    public bool IsWidowed { get; set; }

    /// <summary>Был разрыв.</summary>
    public bool IsBrokenUp { get; set; }

    /// <summary>Пара живёт вместе.</summary>
    public bool IsCohabiting { get; set; }

    /// <summary>Отношения исключительные.</summary>
    public bool IsExclusive { get; set; } = true;

    /// <summary>Шкалы отношений.</summary>
    public RomanceStats Stats { get; set; } = new();

    /// <summary>Оценка совместимости 0…1000.</summary>
    public int CompatibilityScore { get; set; }

    /// <summary>Сводка совместимости.</summary>
    public string CompatibilitySummary { get; set; } = string.Empty;

    /// <summary>Секунда создания отношений.</summary>
    public long CreatedSecond { get; set; }

    /// <summary>Секунда последнего действия.</summary>
    public long LastActionSecond { get; set; }

    /// <summary>Секунда последнего тика динамики.</summary>
    public long LastTickSecond { get; set; }

    /// <summary>Секунда последнего подарка.</summary>
    public long LastGiftSecond { get; set; }

    /// <summary>Секунда последнего свидания.</summary>
    public long LastDateSecond { get; set; }

    /// <summary>Секунда последнего конфликта.</summary>
    public long LastConflictSecond { get; set; }

    /// <summary>Секунда последнего извинения.</summary>
    public long LastApologySecond { get; set; }

    /// <summary>Секунда последнего предложения.</summary>
    public long LastProposalSecond { get; set; }

    /// <summary>Секунда брака.</summary>
    public long MarriedSecond { get; set; }

    /// <summary>Секунда вдовства.</summary>
    public long WidowedSecond { get; set; }

    /// <summary>Секунда разрыва.</summary>
    public long BrokenUpSecond { get; set; }

    /// <summary>Число действий.</summary>
    public int InteractionCount { get; set; }

    /// <summary>Число подарков.</summary>
    public int GiftCount { get; set; }

    /// <summary>Число свиданий.</summary>
    public int DateCount { get; set; }

    /// <summary>Число поцелуев.</summary>
    public int KissCount { get; set; }

    /// <summary>Число конфликтов.</summary>
    public int ConflictCount { get; set; }

    /// <summary>Число извинений.</summary>
    public int ApologyCount { get; set; }

    /// <summary>Число предложений.</summary>
    public int ProposalCount { get; set; }

    /// <summary>Кулдауны действий.</summary>
    public List<RomanceCooldownEntry> Cooldowns { get; set; } = new();

    /// <summary>История событий.</summary>
    public List<RomanceHistoryEntry> History { get; set; } = new();

    /// <summary>История подарков.</summary>
    public List<RomanceGiftRecord> Gifts { get; set; } = new();

    /// <summary>История свиданий.</summary>
    public List<RomanceDateRecord> Dates { get; set; } = new();

    /// <summary>Создаёт пустые отношения.</summary>
    public RomanceRelationship()
    {
    }

    /// <summary>Создаёт отношения с явными участниками.</summary>
    /// <param name="ownerId">Владелец.</param>
    /// <param name="targetId">Цель.</param>
    /// <param name="targetKind">Тип цели.</param>
    /// <param name="targetName">Имя цели.</param>
    /// <param name="seed">Сид отношений.</param>
    public RomanceRelationship(
        ulong ownerId,
        ulong targetId,
        RomanceTargetKind targetKind,
        string targetName,
        ulong seed)
    {
        OwnerId = ownerId;
        TargetId = targetId;
        TargetKind = targetKind;
        TargetName = targetName;
        Seed = seed;
    }

    /// <summary>Возвращает копию отношений.</summary>
    public RomanceRelationship Clone()
    {
        var copy = new RomanceRelationship
        {
            OwnerId = OwnerId,
            TargetId = TargetId,
            TargetKind = TargetKind,
            TargetName = TargetName,
            Seed = Seed,
            Stage = Stage,
            IsBetrothed = IsBetrothed,
            IsMarried = IsMarried,
            IsWidowed = IsWidowed,
            IsBrokenUp = IsBrokenUp,
            IsCohabiting = IsCohabiting,
            IsExclusive = IsExclusive,
            Stats = Stats.Clone(),
            CompatibilityScore = CompatibilityScore,
            CompatibilitySummary = CompatibilitySummary,
            CreatedSecond = CreatedSecond,
            LastActionSecond = LastActionSecond,
            LastTickSecond = LastTickSecond,
            LastGiftSecond = LastGiftSecond,
            LastDateSecond = LastDateSecond,
            LastConflictSecond = LastConflictSecond,
            LastApologySecond = LastApologySecond,
            LastProposalSecond = LastProposalSecond,
            MarriedSecond = MarriedSecond,
            WidowedSecond = WidowedSecond,
            BrokenUpSecond = BrokenUpSecond,
            InteractionCount = InteractionCount,
            GiftCount = GiftCount,
            DateCount = DateCount,
            KissCount = KissCount,
            ConflictCount = ConflictCount,
            ApologyCount = ApologyCount,
            ProposalCount = ProposalCount,
        };
        for (int i = 0; i < Cooldowns.Count; i++)
        {
            copy.Cooldowns.Add(Cooldowns[i].Clone());
        }

        for (int i = 0; i < History.Count; i++)
        {
            copy.History.Add(History[i].Clone());
        }

        for (int i = 0; i < Gifts.Count; i++)
        {
            copy.Gifts.Add(Gifts[i].Clone());
        }

        for (int i = 0; i < Dates.Count; i++)
        {
            copy.Dates.Add(Dates[i].Clone());
        }

        return copy;
    }

    /// <summary>Нормализует отношения: флаги, перечисления, шкалы, коллекции.</summary>
    public void Normalize()
    {
        if (!RomanceJson.IsDefined(TargetKind))
        {
            TargetKind = RomanceTargetKind.Npc;
        }

        if (!RomanceJson.IsDefined(Stage))
        {
            Stage = RomanceStage.Stranger;
        }

        TargetName = RomanceJson.NormalizeText(TargetName, 48);
        if (TargetName.Length == 0)
        {
            TargetName = TargetKind == RomanceTargetKind.Player ? "Игрок" : "Незнакомец";
        }

        Stats ??= new RomanceStats();
        Stats.Normalize();
        CompatibilityScore = RomanceJson.Clamp(CompatibilityScore, 0, 1000);
        CompatibilitySummary = RomanceJson.NormalizeText(CompatibilitySummary, RomanceJson.MaxLineLength);
        CreatedSecond = Math.Max(0L, CreatedSecond);
        LastActionSecond = Math.Max(0L, LastActionSecond);
        LastTickSecond = Math.Max(LastTickSecond, 0L);
        LastGiftSecond = Math.Max(0L, LastGiftSecond);
        LastDateSecond = Math.Max(0L, LastDateSecond);
        LastConflictSecond = Math.Max(0L, LastConflictSecond);
        LastApologySecond = Math.Max(0L, LastApologySecond);
        LastProposalSecond = Math.Max(0L, LastProposalSecond);
        MarriedSecond = Math.Max(0L, MarriedSecond);
        WidowedSecond = Math.Max(0L, WidowedSecond);
        BrokenUpSecond = Math.Max(0L, BrokenUpSecond);
        InteractionCount = RomanceJson.Clamp(InteractionCount, 0, 1000000);
        GiftCount = RomanceJson.Clamp(GiftCount, 0, 1000000);
        DateCount = RomanceJson.Clamp(DateCount, 0, 1000000);
        KissCount = RomanceJson.Clamp(KissCount, 0, 1000000);
        ConflictCount = RomanceJson.Clamp(ConflictCount, 0, 1000000);
        ApologyCount = RomanceJson.Clamp(ApologyCount, 0, 1000000);
        ProposalCount = RomanceJson.Clamp(ProposalCount, 0, 1000000);

        // Вдовство важнее разрыва: память о погибшем партнёре не отменяется ссорой.
        if (IsWidowed)
        {
            IsBrokenUp = false;
            IsMarried = false;
            IsBetrothed = false;
        }

        if (IsBrokenUp)
        {
            IsMarried = false;
            IsBetrothed = false;
            IsCohabiting = false;
        }

        if (IsMarried)
        {
            IsBetrothed = false;
        }

        Cooldowns = NormalizeCooldowns(Cooldowns);
        History = NormalizeHistory(History);
        Gifts = NormalizeGifts(Gifts);
        Dates = NormalizeDates(Dates);
        Stage = RomanceStageRules.Resolve(
            Stats,
            IsMarried,
            IsBetrothed,
            IsWidowed,
            IsBrokenUp,
            DateCount,
            InteractionCount);
    }

    /// <summary>Пересчитывает стадию по текущим шкалам и флагам.</summary>
    public void RefreshStage()
    {
        Stage = RomanceStageRules.Resolve(
            Stats,
            IsMarried,
            IsBetrothed,
            IsWidowed,
            IsBrokenUp,
            DateCount,
            InteractionCount);
    }

    /// <summary>Добавляет запись истории, сохраняя лимит.</summary>
    /// <param name="source">Источник.</param>
    /// <param name="action">Действие или <see langword="null"/>.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <param name="note">Короткая заметка.</param>
    public void AddHistory(RomanceSource source, RomanceActionKind? action, long second, string note)
    {
        if (History.Count >= MaxHistory)
        {
            History.RemoveAt(0);
        }

        History.Add(new RomanceHistoryEntry
        {
            Source = source,
            Action = action,
            Second = Math.Max(0L, second),
            Stage = Stage,
            Note = RomanceJson.NormalizeText(note, RomanceJson.MaxLineLength),
        });
    }

    /// <summary>Добавляет запись о подарке, сохраняя лимит.</summary>
    /// <param name="record">Запись.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="record"/> равен <see langword="null"/>.</exception>
    public void AddGift(RomanceGiftRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (Gifts.Count >= MaxGifts)
        {
            Gifts.RemoveAt(0);
        }

        Gifts.Add(record);
    }

    /// <summary>Добавляет запись о свидании, сохраняя лимит.</summary>
    /// <param name="record">Запись.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="record"/> равен <see langword="null"/>.</exception>
    public void AddDate(RomanceDateRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (Dates.Count >= MaxDates)
        {
            Dates.RemoveAt(0);
        }

        Dates.Add(record);
    }

    /// <summary>Возвращает запись кулдауна действия или <see langword="null"/>.</summary>
    /// <param name="action">Действие.</param>
    public RomanceCooldownEntry? FindCooldown(RomanceActionKind action)
    {
        for (int i = 0; i < Cooldowns.Count; i++)
        {
            if (Cooldowns[i].Action == action)
            {
                return Cooldowns[i];
            }
        }

        return null;
    }

    /// <summary>Проверяет, действует ли кулдаун действия.</summary>
    /// <param name="action">Действие.</param>
    /// <param name="second">Текущая игровая секунда.</param>
    /// <param name="cooldownSeconds">Длительность кулдауна.</param>
    public bool IsOnCooldown(RomanceActionKind action, long second, int cooldownSeconds)
    {
        if (cooldownSeconds <= 0)
        {
            return false;
        }

        RomanceCooldownEntry? entry = FindCooldown(action);
        if (entry is null)
        {
            return false;
        }

        long elapsed = Math.Max(0L, second) - entry.LastSecond;
        return elapsed >= 0L && elapsed < cooldownSeconds;
    }

    /// <summary>Отмечает применение действия и обновляет кулдаун.</summary>
    /// <param name="action">Действие.</param>
    /// <param name="second">Игровая секунда.</param>
    public void MarkAction(RomanceActionKind action, long second)
    {
        long safeSecond = Math.Max(0L, second);
        LastActionSecond = safeSecond;
        InteractionCount = Math.Min(1000000, InteractionCount + 1);
        RomanceCooldownEntry? entry = FindCooldown(action);
        if (entry is null)
        {
            if (Cooldowns.Count >= MaxCooldowns)
            {
                Cooldowns.RemoveAt(0);
            }

            Cooldowns.Add(new RomanceCooldownEntry
            {
                Action = action,
                LastSecond = safeSecond,
                Count = 1,
            });
            return;
        }

        entry.LastSecond = safeSecond;
        entry.Count = Math.Min(1000000, entry.Count + 1);
    }

    private static List<RomanceCooldownEntry> NormalizeCooldowns(List<RomanceCooldownEntry>? source)
    {
        var result = new List<RomanceCooldownEntry>();
        if (source is null)
        {
            return result;
        }

        var seen = new HashSet<RomanceActionKind>();
        for (int i = 0; i < source.Count && result.Count < MaxCooldowns; i++)
        {
            RomanceCooldownEntry? entry = source[i];
            if (entry is null)
            {
                continue;
            }

            entry.Normalize();
            if (seen.Add(entry.Action))
            {
                result.Add(entry);
            }
        }

        return result;
    }

    private static List<RomanceHistoryEntry> NormalizeHistory(List<RomanceHistoryEntry>? source)
    {
        var result = new List<RomanceHistoryEntry>();
        if (source is null)
        {
            return result;
        }

        int start = Math.Max(0, source.Count - MaxHistory);
        for (int i = start; i < source.Count; i++)
        {
            RomanceHistoryEntry? entry = source[i];
            if (entry is null)
            {
                continue;
            }

            entry.Normalize();
            result.Add(entry);
        }

        return result;
    }

    private static List<RomanceGiftRecord> NormalizeGifts(List<RomanceGiftRecord>? source)
    {
        var result = new List<RomanceGiftRecord>();
        if (source is null)
        {
            return result;
        }

        int start = Math.Max(0, source.Count - MaxGifts);
        for (int i = start; i < source.Count; i++)
        {
            RomanceGiftRecord? record = source[i];
            if (record is null)
            {
                continue;
            }

            record.Normalize();
            result.Add(record);
        }

        return result;
    }

    private static List<RomanceDateRecord> NormalizeDates(List<RomanceDateRecord>? source)
    {
        var result = new List<RomanceDateRecord>();
        if (source is null)
        {
            return result;
        }

        int start = Math.Max(0, source.Count - MaxDates);
        for (int i = start; i < source.Count; i++)
        {
            RomanceDateRecord? record = source[i];
            if (record is null)
            {
                continue;
            }

            record.Normalize();
            result.Add(record);
        }

        return result;
    }
}

/// <summary>Течение времени, конфликты, брак и вдовство как данные.</summary>
/// <remarks>Все методы детерминированы и опираются только на явные секунды и профиль.</remarks>
public static class RomanceDynamics
{
    /// <summary>Сколько часов моделируются за один тик (защита от гигантских скачков).</summary>
    public const int MaxTickHours = 720;

    /// <summary>Применяет дрейф отношений за прошедшее время.</summary>
    /// <param name="relationship">Отношения.</param>
    /// <param name="profile">Профиль цели (для ревности).</param>
    /// <param name="currentSecond">Текущая игровая секунда.</param>
    /// <returns>Фактически применённые дельты.</returns>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public static RomanceStatDelta Tick(
        RomanceRelationship relationship,
        RomanceProfile profile,
        long currentSecond)
    {
        ArgumentNullException.ThrowIfNull(relationship);
        ArgumentNullException.ThrowIfNull(profile);
        long now = Math.Max(0L, currentSecond);
        if (relationship.LastTickSecond <= 0L)
        {
            relationship.LastTickSecond = now;
            return new RomanceStatDelta();
        }

        long elapsed = now - relationship.LastTickSecond;
        if (elapsed <= 0L)
        {
            return new RomanceStatDelta();
        }

        int hours = (int)Math.Min(MaxTickHours, elapsed / 3600L);
        if (hours <= 0)
        {
            relationship.LastTickSecond = now;
            return new RomanceStatDelta();
        }

        var delta = new RomanceStatDelta
        {
            Attachment = Math.Min(60, hours + (relationship.Stats.Trust / 400)),
            Passion = -(hours / 2),
            Grievance = -(hours),
            Affection = relationship.Stage >= RomanceStage.Flirting ? Math.Min(30, hours / 2) : 0,
        };

        long days = elapsed / 86400L;
        if (relationship.Stage >= RomanceStage.Couple && days >= 3)
        {
            delta.Jealousy = Math.Min(180, (int)(hours * (profile.JealousyTendency + 20) / 400));
        }
        else
        {
            delta.Jealousy = -(hours / 4);
        }

        relationship.Stats.Apply(delta);
        relationship.LastTickSecond = now;
        relationship.RefreshStage();
        return delta;
    }

    /// <summary>Применяет конфликт к отношениям.</summary>
    /// <param name="relationship">Отношения.</param>
    /// <param name="kind">Вид конфликта.</param>
    /// <param name="severity">Сила 0…100.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <returns>Применённые дельты.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="relationship"/> равен <see langword="null"/>.</exception>
    public static RomanceStatDelta ApplyConflict(
        RomanceRelationship relationship,
        RomanceConflictKind kind,
        int severity,
        long second)
    {
        ArgumentNullException.ThrowIfNull(relationship);
        int safe = RomanceJson.Clamp(severity, 0, 100);
        var delta = new RomanceStatDelta();
        switch (kind)
        {
            case RomanceConflictKind.Neglect:
                delta.Trust = -(safe * 120 / 100);
                delta.Grievance = safe * 160 / 100;
                delta.Jealousy = safe / 2;
                break;
            case RomanceConflictKind.Jealousy:
                delta.Jealousy = safe * 2;
                delta.Trust = -(safe * 100 / 100);
                delta.Grievance = safe * 80 / 100;
                break;
            case RomanceConflictKind.PublicScene:
                delta.Respect = -(safe * 150 / 100);
                delta.Affection = -(safe * 100 / 100);
                delta.Grievance = safe * 220 / 100;
                delta.Jealousy = safe;
                break;
            case RomanceConflictKind.BrokenPromise:
                delta.Trust = -(safe * 2);
                delta.Respect = -(safe);
                delta.Grievance = safe * 250 / 100;
                break;
            case RomanceConflictKind.Rival:
                delta.Jealousy = safe * 250 / 100;
                delta.Grievance = safe;
                delta.Attachment = -(safe / 2);
                break;
            default:
                delta.Grievance = safe;
                break;
        }

        relationship.Stats.Apply(delta);
        relationship.LastConflictSecond = Math.Max(0L, second);
        relationship.ConflictCount = Math.Min(1000000, relationship.ConflictCount + 1);
        relationship.RefreshStage();
        relationship.AddHistory(RomanceSource.Conflict, null, second, ConflictNote(kind, safe));
        return delta;
    }

    /// <summary>Регистрирует помолвку.</summary>
    /// <param name="relationship">Отношения.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="relationship"/> равен <see langword="null"/>.</exception>
    public static void Betroth(RomanceRelationship relationship, long second)
    {
        ArgumentNullException.ThrowIfNull(relationship);
        relationship.IsBetrothed = true;
        relationship.IsBrokenUp = false;
        relationship.IsWidowed = false;
        relationship.LastProposalSecond = Math.Max(0L, second);
        relationship.RefreshStage();
        relationship.AddHistory(RomanceSource.Marriage, RomanceActionKind.Propose, second, "помолвка принята");
    }

    /// <summary>Регистрирует брак.</summary>
    /// <param name="relationship">Отношения.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="relationship"/> равен <see langword="null"/>.</exception>
    public static void Marry(RomanceRelationship relationship, long second)
    {
        ArgumentNullException.ThrowIfNull(relationship);
        relationship.IsMarried = true;
        relationship.IsBetrothed = false;
        relationship.IsBrokenUp = false;
        relationship.IsWidowed = false;
        relationship.MarriedSecond = Math.Max(0L, second);
        relationship.RefreshStage();
        relationship.AddHistory(RomanceSource.Marriage, null, second, "брак заключён");
    }

    /// <summary>Регистрирует вдовство.</summary>
    /// <param name="relationship">Отношения.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <param name="note">Короткая заметка.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="relationship"/> равен <see langword="null"/>.</exception>
    public static void MarkWidowed(RomanceRelationship relationship, long second, string note)
    {
        ArgumentNullException.ThrowIfNull(relationship);
        relationship.IsWidowed = true;
        relationship.IsMarried = false;
        relationship.IsBetrothed = false;
        relationship.IsBrokenUp = false;
        relationship.WidowedSecond = Math.Max(0L, second);
        relationship.RefreshStage();
        relationship.AddHistory(RomanceSource.Widowhood, null, second, note);
    }

    /// <summary>Разрывает отношения.</summary>
    /// <param name="relationship">Отношения.</param>
    /// <param name="reason">Причина.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <returns>Применённые дельты.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="relationship"/> равен <see langword="null"/>.</exception>
    public static RomanceStatDelta Breakup(
        RomanceRelationship relationship,
        RomanceBreakupReason reason,
        long second)
    {
        ArgumentNullException.ThrowIfNull(relationship);
        var delta = new RomanceStatDelta
        {
            Affection = -400,
            Attraction = -300,
            Trust = -500,
            Respect = -100,
            Passion = -300,
            Attachment = -400,
            Grievance = 400,
            Jealousy = 100,
        };
        relationship.Stats.Apply(delta);
        relationship.IsBrokenUp = true;
        relationship.IsBetrothed = false;
        relationship.IsMarried = false;
        relationship.IsCohabiting = false;
        relationship.BrokenUpSecond = Math.Max(0L, second);
        relationship.RefreshStage();
        relationship.AddHistory(RomanceSource.Conflict, RomanceActionKind.Breakup, second, BreakupNote(reason));
        return delta;
    }

    private static string ConflictNote(RomanceConflictKind kind, int severity) => kind switch
    {
        RomanceConflictKind.Neglect => $"недостаток внимания ({severity})",
        RomanceConflictKind.Jealousy => $"вспышка ревности ({severity})",
        RomanceConflictKind.PublicScene => $"публичная сцена ({severity})",
        RomanceConflictKind.BrokenPromise => $"нарушенное обещание ({severity})",
        RomanceConflictKind.Rival => $"появился соперник ({severity})",
        _ => $"конфликт ({severity})",
    };

    private static string BreakupNote(RomanceBreakupReason reason) => reason switch
    {
        RomanceBreakupReason.DriftedApart => "разрыв: чувства остыли",
        RomanceBreakupReason.Betrayal => "разрыв: доверие разрушено",
        RomanceBreakupReason.Incompatible => "разрыв: не сошлись характерами",
        RomanceBreakupReason.Jealousy => "разрыв: ревность и скандалы",
        RomanceBreakupReason.DifferentPaths => "разрыв: разные дороги",
        RomanceBreakupReason.FaithConflict => "разрыв: вера и обычаи",
        _ => "разрыв",
    };
}
