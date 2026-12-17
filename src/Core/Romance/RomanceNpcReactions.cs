using System;
using System.Collections.Generic;
using DarkSpace.Core.MarkovReasoning;
using DarkSpace.Core.Npc;

namespace DarkSpace.Core.Romance;

/// <summary>Последствия романтического события как данные (без изменения мира).</summary>
/// <remarks>
/// Значения — предложения для будущих систем: торговли, миссий, фракций, веры,
/// розыска, СМИ и дневника. Модуль Phase 0 их не применяет.
/// </remarks>
public sealed class RomanceConsequence
{
    /// <summary>Скидка в торговле 0…500 permille.</summary>
    public int TradeDiscountPermille { get; set; }

    /// <summary>Модификатор награды за миссию 500…1800 permille (1000 — норма).</summary>
    public int MissionRewardPermille { get; set; } = 1000;

    /// <summary>Сдвиг отношения фракции −100…+100.</summary>
    public int FactionStandingDelta { get; set; }

    /// <summary>Сдвиг отношения веры −100…+100.</summary>
    public int FaithStandingDelta { get; set; }

    /// <summary>Сдвиг розыска −6…+6.</summary>
    public int WantedDelta { get; set; }

    /// <summary>Слух расходится по округе.</summary>
    public bool SpreadsRumor { get; set; }

    /// <summary>Скандал попадёт в СМИ.</summary>
    public bool ReachesMedia { get; set; }

    /// <summary>Личный секрет раскрыт.</summary>
    public bool SecretRevealed { get; set; }

    /// <summary>Заметка для дневника.</summary>
    public string DiaryNote { get; set; } = string.Empty;

    /// <summary>Заметка для СМИ.</summary>
    public string MediaNote { get; set; } = string.Empty;

    /// <summary>Есть ли хоть один ненулевой эффект.</summary>
    public bool IsEmpty =>
        TradeDiscountPermille == 0
        && MissionRewardPermille == 1000
        && FactionStandingDelta == 0
        && FaithStandingDelta == 0
        && WantedDelta == 0
        && !SpreadsRumor
        && !ReachesMedia
        && !SecretRevealed
        && DiaryNote.Length == 0
        && MediaNote.Length == 0;

    /// <summary>Копия последствий.</summary>
    public RomanceConsequence Clone() => new()
    {
        TradeDiscountPermille = TradeDiscountPermille,
        MissionRewardPermille = MissionRewardPermille,
        FactionStandingDelta = FactionStandingDelta,
        FaithStandingDelta = FaithStandingDelta,
        WantedDelta = WantedDelta,
        SpreadsRumor = SpreadsRumor,
        ReachesMedia = ReachesMedia,
        SecretRevealed = SecretRevealed,
        DiaryNote = DiaryNote,
        MediaNote = MediaNote,
    };

    /// <summary>Объединяет последствия (скидки/награды — максимум, флаги — ИЛИ).</summary>
    /// <param name="other">Другие последствия.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="other"/> равен <see langword="null"/>.</exception>
    public void Merge(RomanceConsequence other)
    {
        ArgumentNullException.ThrowIfNull(other);
        TradeDiscountPermille = Math.Max(TradeDiscountPermille, other.TradeDiscountPermille);
        MissionRewardPermille = Math.Max(MissionRewardPermille, other.MissionRewardPermille);
        FactionStandingDelta += other.FactionStandingDelta;
        FaithStandingDelta += other.FaithStandingDelta;
        WantedDelta += other.WantedDelta;
        SpreadsRumor |= other.SpreadsRumor;
        ReachesMedia |= other.ReachesMedia;
        SecretRevealed |= other.SecretRevealed;
        if (other.DiaryNote.Length > 0)
        {
            DiaryNote = other.DiaryNote;
        }

        if (other.MediaNote.Length > 0)
        {
            MediaNote = other.MediaNote;
        }

        Normalize();
    }

    /// <summary>Клампит числовые поля и обрезает заметки.</summary>
    public void Normalize()
    {
        TradeDiscountPermille = RomanceJson.Clamp(TradeDiscountPermille, 0, 500);
        MissionRewardPermille = RomanceJson.Clamp(MissionRewardPermille, 500, 1800);
        FactionStandingDelta = RomanceJson.Clamp(FactionStandingDelta, -100, 100);
        FaithStandingDelta = RomanceJson.Clamp(FaithStandingDelta, -100, 100);
        WantedDelta = RomanceJson.Clamp(WantedDelta, -6, 6);
        DiaryNote = RomanceJson.NormalizeText(DiaryNote, RomanceJson.MaxLineLength);
        MediaNote = RomanceJson.NormalizeText(MediaNote, RomanceJson.MaxLineLength);
    }
}

/// <summary>Контекст романтической реакции NPC.</summary>
public sealed class RomanceNpcContext
{
    /// <summary>Профиль NPC.</summary>
    public RomanceProfile Profile { get; set; } = new();

    /// <summary>Тип поселения.</summary>
    public SettlementKind Settlement { get; set; } = SettlementKind.OrbitalStation;

    /// <summary>Настроение.</summary>
    public NpcMood Mood { get; set; } = NpcMood.Calm;

    /// <summary>Интенсивность настроения 0…100.</summary>
    public int MoodIntensity { get; set; } = 50;

    /// <summary>Отношение NPC к игроку −1000…+1000.</summary>
    public int RelationToListener { get; set; }

    /// <summary>Репутация игрока −1000…+1000.</summary>
    public int PlayerReputation { get; set; }

    /// <summary>Уровень розыска 0…6.</summary>
    public int WantedLevel { get; set; }

    /// <summary>Отношение расы игрока и NPC −1000…+1000.</summary>
    public int RaceRelation { get; set; }

    /// <summary>Общая вера/уклад.</summary>
    public bool SharedFaith { get; set; }

    /// <summary>Действие происходит в храме.</summary>
    public bool IsTemple { get; set; }

    /// <summary>Действие происходит на похоронах.</summary>
    public bool IsFuneral { get; set; }

    /// <summary>Число свидетелей.</summary>
    public int Witnesses { get; set; }

    /// <summary>Размер толпы.</summary>
    public int CrowdSize { get; set; }

    /// <summary>Есть камера/запись.</summary>
    public bool HasCamera { get; set; }

    /// <summary>Последняя мысль NPC (MarkovReasoning).</summary>
    public MarkovThoughtKind? LastThought { get; set; }

    /// <summary>Тон последней мысли.</summary>
    public MarkovTone? LastTone { get; set; }

    /// <summary>У NPC есть личный секрет, связанный с отношениями.</summary>
    public bool HasSecret { get; set; }

    /// <summary>Секрет уже известен игроку.</summary>
    public bool SecretKnown { get; set; }

    /// <summary>Имя игрока для текста.</summary>
    public string PlayerName { get; set; } = "пилот";

    /// <summary>Копия контекста.</summary>
    public RomanceNpcContext Clone() => new()
    {
        Profile = Profile.Clone(),
        Settlement = Settlement,
        Mood = Mood,
        MoodIntensity = MoodIntensity,
        RelationToListener = RelationToListener,
        PlayerReputation = PlayerReputation,
        WantedLevel = WantedLevel,
        RaceRelation = RaceRelation,
        SharedFaith = SharedFaith,
        IsTemple = IsTemple,
        IsFuneral = IsFuneral,
        Witnesses = Witnesses,
        CrowdSize = CrowdSize,
        HasCamera = HasCamera,
        LastThought = LastThought,
        LastTone = LastTone,
        HasSecret = HasSecret,
        SecretKnown = SecretKnown,
        PlayerName = PlayerName,
    };

    /// <summary>Нормализует контекст.</summary>
    public void Normalize()
    {
        Profile ??= new RomanceProfile();
        Profile.Normalize();
        if (!RomanceJson.IsDefined(Settlement))
        {
            Settlement = SettlementKind.OrbitalStation;
        }

        if (!RomanceJson.IsDefined(Mood))
        {
            Mood = NpcMood.Calm;
        }

        if (LastThought.HasValue && !RomanceJson.IsDefined(LastThought.Value))
        {
            LastThought = null;
        }

        if (LastTone.HasValue && !RomanceJson.IsDefined(LastTone.Value))
        {
            LastTone = null;
        }

        MoodIntensity = RomanceJson.Clamp(MoodIntensity, 0, 100);
        RelationToListener = RomanceJson.Clamp(RelationToListener, -1000, 1000);
        PlayerReputation = RomanceJson.Clamp(PlayerReputation, -1000, 1000);
        WantedLevel = RomanceJson.Clamp(WantedLevel, 0, 6);
        RaceRelation = RomanceJson.Clamp(RaceRelation, -1000, 1000);
        Witnesses = RomanceJson.Clamp(Witnesses, 0, 512);
        CrowdSize = RomanceJson.Clamp(CrowdSize, 0, 4096);
        PlayerName = RomanceJson.NormalizeText(PlayerName, 32);
        if (PlayerName.Length == 0)
        {
            PlayerName = "пилот";
        }
    }
}

/// <summary>Реакция NPC на романтическое действие.</summary>
public sealed class RomanceNpcReaction
{
    /// <summary>Вид реакции.</summary>
    public RomanceReactionKind Kind { get; set; }

    /// <summary>Поправка к шансу успеха −500…+500.</summary>
    public int AcceptanceBonus { get; set; }

    /// <summary>Дополнительные дельты сверх действия.</summary>
    public RomanceStatDelta ExtraDeltas { get; set; } = new();

    /// <summary>Жёсткий отказ независимо от броска.</summary>
    public bool RefuseHard { get; set; }

    /// <summary>Последствия для мира (данные).</summary>
    public RomanceConsequence Consequence { get; set; } = new();

    /// <summary>Риски.</summary>
    public List<RomanceRiskKind> Risks { get; set; } = new();

    /// <summary>Реплики NPC.</summary>
    public List<string> Lines { get; set; } = new();

    /// <summary>Короткая сводка.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>Секрет раскрыт.</summary>
    public bool SecretRevealed { get; set; }

    /// <summary>Копия реакции.</summary>
    public RomanceNpcReaction Clone()
    {
        var copy = new RomanceNpcReaction
        {
            Kind = Kind,
            AcceptanceBonus = AcceptanceBonus,
            ExtraDeltas = ExtraDeltas.Clone(),
            RefuseHard = RefuseHard,
            Consequence = Consequence.Clone(),
            Summary = Summary,
            SecretRevealed = SecretRevealed,
        };
        copy.Risks.AddRange(Risks);
        copy.Lines.AddRange(Lines);
        return copy;
    }
}

/// <summary>Реакции NPC по вере, культуре, характеру и марковским репликам.</summary>
/// <remarks>
/// Реакция — только данные: поправка к броску, дельты, риски и последствия.
/// Никакого откровенного контента и принуждения: жёсткий отказ всегда уважается.
/// </remarks>
public static class RomanceNpcReactions
{
    /// <summary>Оценивает реакцию NPC на действие.</summary>
    /// <param name="context">Контекст NPC.</param>
    /// <param name="action">Действие.</param>
    /// <param name="relationship">Текущие отношения.</param>
    /// <returns>Реакция и последствия.</returns>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public static RomanceNpcReaction Evaluate(
        RomanceNpcContext context,
        RomanceActionKind action,
        RomanceRelationship relationship)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(relationship);
        context.Normalize();
        relationship.Normalize();
        RomanceProfile profile = context.Profile;
        var reaction = new RomanceNpcReaction();
        int bonus = 0;
        bool publicAction = action is RomanceActionKind.Flirt or RomanceActionKind.Dance
            or RomanceActionKind.Kiss or RomanceActionKind.Propose;
        bool intimate = action is RomanceActionKind.Kiss or RomanceActionKind.Propose or RomanceActionKind.Cohabit;
        bool formal = action is RomanceActionKind.Letter or RomanceActionKind.Propose;

        bonus += FaithBonus(context, profile, relationship, action, publicAction, intimate, formal, reaction);
        bonus += ThoughtBonus(context, action, reaction);
        bonus += MoodBonus(context, profile, action);
        bonus += SocialBonus(context, profile, publicAction, intimate, reaction);

        if (context.IsFuneral && publicAction)
        {
            bonus -= 300;
            reaction.RefuseHard = true;
            reaction.Risks.Add(RomanceRiskKind.ReligiousOffense);
        }

        if (context.WantedLevel >= 5 && intimate)
        {
            bonus -= 220;
            reaction.RefuseHard = true;
        }

        if (context.HasSecret && context.SecretKnown && context.Witnesses > 0)
        {
            reaction.SecretRevealed = true;
            reaction.Risks.Add(RomanceRiskKind.SecretExposure);
            reaction.Consequence.SecretRevealed = true;
        }

        reaction.AcceptanceBonus = RomanceJson.Clamp(bonus, -500, 500);
        reaction.Kind = reaction.RefuseHard
            ? RomanceReactionKind.Refused
            : reaction.AcceptanceBonus >= 180 ? RomanceReactionKind.Delighted
            : reaction.AcceptanceBonus >= 80 ? RomanceReactionKind.Pleased
            : reaction.AcceptanceBonus >= 20 ? RomanceReactionKind.Flustered
            : reaction.AcceptanceBonus >= -90 ? RomanceReactionKind.Cautious
            : reaction.AcceptanceBonus >= -250 ? RomanceReactionKind.Offended
            : RomanceReactionKind.Refused;

        BuildConsequence(context, relationship, action, reaction);
        BuildLines(context, relationship, action, reaction);
        reaction.Summary = $"{profile.Name}: {ReactionName(reaction.Kind)}, поправка {reaction.AcceptanceBonus}";
        return reaction;
    }

    /// <summary>Возвращает русское название реакции.</summary>
    /// <param name="kind">Реакция.</param>
    public static string ReactionName(RomanceReactionKind kind) => kind switch
    {
        RomanceReactionKind.Delighted => "в восторге",
        RomanceReactionKind.Pleased => "рад(а)",
        RomanceReactionKind.Flustered => "смущён(а)",
        RomanceReactionKind.Cautious => "осторожен(на)",
        RomanceReactionKind.Offended => "задет(а)",
        RomanceReactionKind.Refused => "отказывает",
        _ => "неизвестно",
    };

    private static int FaithBonus(
        RomanceNpcContext context,
        RomanceProfile profile,
        RomanceRelationship relationship,
        RomanceActionKind action,
        bool publicAction,
        bool intimate,
        bool formal,
        RomanceNpcReaction reaction)
    {
        bool publicAffection = action is RomanceActionKind.Flirt or RomanceActionKind.Dance or RomanceActionKind.Kiss;
        int bonus = 0;
        switch (profile.Faith)
        {
            case RomanceFaithKind.ArchitectOrthodox:
                if (context.IsTemple && formal)
                {
                    bonus += 160;
                }

                if (publicAffection && (context.IsTemple || context.Witnesses > 0))
                {
                    bonus -= 220;
                    reaction.Risks.Add(RomanceRiskKind.ReligiousOffense);
                }

                if (action == RomanceActionKind.Cohabit && relationship.Stage < RomanceStage.Betrothed)
                {
                    bonus -= 200;
                }

                break;
            case RomanceFaithKind.ArchitectReformist:
                bonus += action == RomanceActionKind.Help ? 60 : 0;
                bonus += action == RomanceActionKind.Dance ? 20 : 0;
                if (publicAction && context.Witnesses > 2)
                {
                    bonus -= 40;
                }

                break;
            case RomanceFaithKind.Sectant:
                bonus += context.SharedFaith ? 60 : -300;
                bonus += context.PlayerReputation >= 600 ? 150 : 0;
                if (context.Witnesses > 0 && publicAction)
                {
                    bonus -= 180;
                    reaction.Risks.Add(RomanceRiskKind.SecretExposure);
                }

                if (action == RomanceActionKind.Kiss && relationship.Stage < RomanceStage.Dating)
                {
                    bonus -= 200;
                }

                break;
            case RomanceFaithKind.Tribal:
                bonus += action switch
                {
                    RomanceActionKind.Dance => 180,
                    RomanceActionKind.Gift => 120,
                    RomanceActionKind.Help => 100,
                    RomanceActionKind.Letter => -80,
                    _ => 0,
                };
                if (publicAction && context.CrowdSize > 0)
                {
                    bonus += 40;
                }

                break;
            case RomanceFaithKind.Keeper:
                bonus += action switch
                {
                    RomanceActionKind.Letter => 160,
                    RomanceActionKind.Help => 50,
                    RomanceActionKind.Dance => -120,
                    _ => 0,
                };
                if (context.IsTemple && formal)
                {
                    bonus += 120;
                }

                if (publicAction && context.Witnesses > 0)
                {
                    bonus -= 120;
                }

                break;
            case RomanceFaithKind.Secular:
                if (context.IsTemple && intimate)
                {
                    bonus -= 120;
                    reaction.Risks.Add(RomanceRiskKind.ReligiousOffense);
                }

                bonus += action == RomanceActionKind.Date ? 60 : 0;
                break;
            case RomanceFaithKind.Raider:
                bonus += action switch
                {
                    RomanceActionKind.Flirt => 120,
                    RomanceActionKind.Dance => 100,
                    RomanceActionKind.Letter => -100,
                    _ => 0,
                };
                if (context.IsTemple && formal)
                {
                    bonus -= 150;
                }

                break;
        }

        if (context.IsTemple && action is RomanceActionKind.Flirt or RomanceActionKind.Kiss)
        {
            bonus -= 200;
            reaction.Risks.Add(RomanceRiskKind.ReligiousOffense);
        }

        return bonus;
    }

    private static int ThoughtBonus(RomanceNpcContext context, RomanceActionKind action, RomanceNpcReaction reaction)
    {
        int bonus = 0;
        if (context.LastThought.HasValue)
        {
            bonus += context.LastThought.Value switch
            {
                MarkovThoughtKind.Love => 80,
                MarkovThoughtKind.Joy => 45,
                MarkovThoughtKind.Faith => context.IsTemple ? 60 : -40,
                MarkovThoughtKind.Grief => -150,
                MarkovThoughtKind.Drunk => -100,
                MarkovThoughtKind.Aggression => -80,
                MarkovThoughtKind.Fear => -70,
                _ => 0,
            };
        }

        if (context.LastTone.HasValue)
        {
            bonus += context.LastTone.Value switch
            {
                MarkovTone.Tender => 60,
                MarkovTone.Warm => 40,
                MarkovTone.Wry => 20,
                MarkovTone.Reverent => 30,
                MarkovTone.Aggressive => -120,
                MarkovTone.Fearful => -80,
                MarkovTone.Drunk => -60,
                MarkovTone.Dry => -20,
                _ => 0,
            };
        }

        if (context.LastThought == MarkovThoughtKind.Love && action == RomanceActionKind.Letter)
        {
            reaction.Risks.Add(RomanceRiskKind.SecretExposure);
        }

        return bonus;
    }

    private static int MoodBonus(RomanceNpcContext context, RomanceProfile profile, RomanceActionKind action)
    {
        int mood = context.Mood switch
        {
            NpcMood.Cheerful => 50,
            NpcMood.Hopeful => 40,
            NpcMood.Awed => 30,
            NpcMood.Angry => -120,
            NpcMood.Grieving => -160,
            NpcMood.Afraid => -70,
            NpcMood.Wary => -50,
            NpcMood.Suspicious => -80,
            NpcMood.Tired => -40,
            _ => 0,
        };
        mood = mood * Math.Max(25, context.MoodIntensity) / 100;
        if (mood < 0 && profile.Traits.Get(NpcTrait.Humor) >= 65 && action == RomanceActionKind.Compliment)
        {
            mood /= 2;
        }

        return mood;
    }

    private static int SocialBonus(
        RomanceNpcContext context,
        RomanceProfile profile,
        bool publicAction,
        bool intimate,
        RomanceNpcReaction reaction)
    {
        int bonus = 0;
        if (publicAction)
        {
            bonus -= profile.Reservedness / 3;
            bonus -= Math.Min(100, context.Witnesses * 3);
            if (context.HasCamera)
            {
                bonus -= 60;
                reaction.Risks.Add(RomanceRiskKind.Scandal);
            }

            if (profile.Reservedness >= 60 && context.Witnesses >= 3)
            {
                reaction.Risks.Add(RomanceRiskKind.Scandal);
            }
        }

        if (context.WantedLevel >= 3)
        {
            bonus -= 120;
        }

        bonus += RomanceJson.Clamp(context.PlayerReputation / 10, -100, 100);
        bonus += RomanceJson.Clamp(context.RaceRelation / 8, -100, 60);
        bonus += RomanceJson.Clamp(context.RelationToListener / 10, -100, 100);
        if (context.SharedFaith)
        {
            bonus += 60;
        }

        if (intimate && profile.JealousyTendency >= 70 && context.Witnesses > 0)
        {
            bonus -= 50;
            reaction.Risks.Add(RomanceRiskKind.Jealousy);
        }

        return bonus;
    }

    private static void BuildConsequence(
        RomanceNpcContext context,
        RomanceRelationship relationship,
        RomanceActionKind action,
        RomanceNpcReaction reaction)
    {
        RomanceConsequence consequence = reaction.Consequence;
        if (reaction.Kind is RomanceReactionKind.Delighted or RomanceReactionKind.Pleased)
        {
            consequence.TradeDiscountPermille = reaction.Kind == RomanceReactionKind.Delighted ? 150 : 90;
            consequence.MissionRewardPermille = reaction.Kind == RomanceReactionKind.Delighted ? 1150 : 1080;
            consequence.FactionStandingDelta = 4;
            consequence.FaithStandingDelta = context.SharedFaith ? 3 : 1;
            consequence.DiaryNote = action switch
            {
                RomanceActionKind.Propose => "помолвка: важный день",
                RomanceActionKind.Date => "свидание, о котором хочется помнить",
                RomanceActionKind.Gift => "подарок принят с теплом",
                _ => "тёплая встреча",
            };
        }

        if (reaction.Kind is RomanceReactionKind.Offended or RomanceReactionKind.Refused)
        {
            consequence.FactionStandingDelta = -4;
            consequence.FaithStandingDelta = reaction.Risks.Contains(RomanceRiskKind.ReligiousOffense) ? -15 : -2;
            consequence.SpreadsRumor = true;
            consequence.DiaryNote = "неловкая сцена";
        }

        if (reaction.Risks.Contains(RomanceRiskKind.Scandal))
        {
            consequence.SpreadsRumor = true;
            consequence.ReachesMedia = true;
            consequence.MediaNote = "слух о сцене в общественном месте";
            consequence.WantedDelta += 1;
        }

        if (reaction.Risks.Contains(RomanceRiskKind.ReligiousOffense))
        {
            consequence.FaithStandingDelta -= 10;
            consequence.MediaNote = "община обсуждает неподобающее поведение";
        }

        if (reaction.SecretRevealed)
        {
            consequence.SecretRevealed = true;
            consequence.SpreadsRumor = true;
            consequence.DiaryNote = "секрет перестал быть секретом";
        }

        if (action == RomanceActionKind.Breakup)
        {
            consequence.FactionStandingDelta = -3;
            consequence.SpreadsRumor = true;
            consequence.DiaryNote = "разрыв: след в памяти";
        }

        if (relationship.IsMarried && action == RomanceActionKind.Propose)
        {
            consequence.DiaryNote = "супруги вспоминают, с чего всё началось";
        }

        consequence.Normalize();
    }

    private static void BuildLines(
        RomanceNpcContext context,
        RomanceRelationship relationship,
        RomanceActionKind action,
        RomanceNpcReaction reaction)
    {
        string name = context.Profile.Name;
        string player = context.PlayerName;
        reaction.Lines.Add(reaction.Kind switch
        {
            RomanceReactionKind.Delighted => $"{name} не скрывает улыбки: «{player}, ты меня балуешь».",
            RomanceReactionKind.Pleased => $"{name} кивает: «Хорошо. Правда хорошо».",
            RomanceReactionKind.Flustered => $"{name} отводит взгляд: «Ты смущаешь меня, {player}».",
            RomanceReactionKind.Cautious => $"{name} держит дистанцию: «Давай не спешить».",
            RomanceReactionKind.Offended => $"{name} хмурится: «Это было неуместно».",
            _ => $"{name} качает головой: «Нет. Не так и не сейчас».",
        });

        if (reaction.Risks.Contains(RomanceRiskKind.ReligiousOffense))
        {
            reaction.Lines.Add("Кто-то рядом делает знак Архитектора и осуждающе отводит взгляд.");
        }
        else if (reaction.Risks.Contains(RomanceRiskKind.Scandal))
        {
            reaction.Lines.Add("Шёпот за спиной: кажется, эту сцену уже обсуждают.");
        }
        else if (reaction.Consequence.TradeDiscountPermille > 0)
        {
            reaction.Lines.Add($"{name} добавляет: «Считай, что у тебя есть небольшая скидка».");
        }
        else if (relationship.Stage >= RomanceStage.Couple && action == RomanceActionKind.Letter)
        {
            reaction.Lines.Add("Письмо аккуратно складывают и убирают в нагрудный карман.");
        }
    }
}
