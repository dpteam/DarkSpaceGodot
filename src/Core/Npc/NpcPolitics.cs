using System;
using System.Collections.Generic;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Npc;

/// <summary>
/// Модель политических взглядов NPC: компас, отношение к фракциям и перевод счёта в стойку.
/// </summary>
/// <remarks>
/// Все расчёты — детерминированная арифметика над чертами, идеологией и stateless-сидами
/// <see cref="NpcSeeds"/>; порядок обхода фракций фиксирован перечислением <see cref="FactionId"/>.
/// </remarks>
public static class NpcPoliticsModel
{
    /// <summary>Порог союза по счёту отношения.</summary>
    public const int AlliedScoreThreshold = 600;

    /// <summary>Порог торгового партнёрства по счёту отношения.</summary>
    public const int TradeScoreThreshold = 200;

    /// <summary>Порог прохлады по счёту отношения.</summary>
    public const int ColdScoreThreshold = -200;

    /// <summary>Порог вражды по счёту отношения.</summary>
    public const int HostileScoreThreshold = -600;

    /// <summary>Порог страха, перебивающего нейтралитет и прохладу.</summary>
    public const int FearThreshold = 600;

    /// <summary>Строит политический компас по чертам характера и идеологии.</summary>
    /// <param name="traits">Черты характера.</param>
    /// <param name="ideology">Идеология.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="traits"/> равен <see langword="null"/>.</exception>
    public static NpcPoliticalCompass BuildCompass(NpcTraits traits, NpcIdeology ideology)
    {
        ArgumentNullException.ThrowIfNull(traits);
        NpcIdeologyDefinition def = NpcCatalog.GetIdeology(ideology);
        int authority = (traits.Get(NpcTrait.Discipline) - 50) + ((traits.Get(NpcTrait.Ambition) - 50) / 2) + def.AuthorityBias;
        int tradition = (50 - traits.Get(NpcTrait.Curiosity)) + ((traits.Get(NpcTrait.Loyalty) - 50) / 2) + def.TraditionBias;
        int piety = (traits.Get(NpcTrait.Piety) - 50) + def.PietyBias;
        int expansion = (traits.Get(NpcTrait.Ambition) - 50) + ((traits.Get(NpcTrait.Aggression) - 50) / 2) + def.ExpansionBias;
        return new NpcPoliticalCompass(authority, tradition, piety, expansion);
    }

    /// <summary>Строит политические взгляды NPC на все 6 фракций.</summary>
    /// <param name="ideology">Идеология NPC.</param>
    /// <param name="speakerFaction">Фракция самого NPC.</param>
    /// <param name="traits">Черты характера.</param>
    /// <param name="root">Корневой сид <see cref="NpcSeeds.Root(ulong)"/>.</param>
    /// <param name="npcSeed">Сид NPC.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="traits"/> равен <see langword="null"/>.</exception>
    public static List<NpcPoliticalView> BuildOpinions(
        NpcIdeology ideology,
        FactionId speakerFaction,
        NpcTraits traits,
        ulong root,
        ulong npcSeed)
    {
        ArgumentNullException.ThrowIfNull(traits);
        NpcIdeologyDefinition def = NpcCatalog.GetIdeology(ideology);
        int factionCount = 6;
        var result = new List<NpcPoliticalView>(factionCount);
        for (int i = 0; i < factionCount; i++)
        {
            var target = (FactionId)i;
            ulong hash = NpcSeeds.For(root, NpcSeedPurpose.OpinionPick, npcSeed, (long)speakerFaction, i);
            int wobble = NpcSeeds.Range(hash, -60, 61);
            int score = def.GetFactionStance(target) + wobble;
            int fear = 0;
            if (target != speakerFaction)
            {
                score -= (traits.Get(NpcTrait.Xenophobia) - NpcTraits.NeutralValue) * 3;
                fear = Math.Clamp(
                    ((traits.Get(NpcTrait.Caution) - 20) * 8) - (score / 6),
                    0,
                    1000);
            }
            else
            {
                score += 200;
            }

            score = Math.Clamp(score, -1000, 1000);
            PoliticalStanceKind stance = StanceFromScore(score, fear);
            int intensity = stance == PoliticalStanceKind.Fear
                ? Math.Clamp(fear, 50, 1000)
                : Math.Clamp(Math.Abs(score), 50, 1000);
            result.Add(new NpcPoliticalView
            {
                Faction = target,
                Stance = stance,
                Intensity = intensity,
                Reason = DescribeReason(stance, target),
            });
        }

        return result;
    }

    /// <summary>Переводит счёт отношения и страх в стойку.</summary>
    /// <param name="score">Счёт отношения −1000…+1000.</param>
    /// <param name="fear">Уровень страха 0…1000.</param>
    public static PoliticalStanceKind StanceFromScore(int score, int fear)
    {
        if (fear >= FearThreshold && score < AlliedScoreThreshold)
        {
            return PoliticalStanceKind.Fear;
        }

        if (score >= AlliedScoreThreshold)
        {
            return PoliticalStanceKind.Allied;
        }

        if (score >= TradeScoreThreshold)
        {
            return PoliticalStanceKind.Trade;
        }

        if (score > ColdScoreThreshold)
        {
            return PoliticalStanceKind.Neutral;
        }

        if (score > HostileScoreThreshold)
        {
            return PoliticalStanceKind.Cold;
        }

        return PoliticalStanceKind.Hostile;
    }

    /// <summary>Возвращает типовой счёт для стойки (для базовых матриц и тестов).</summary>
    /// <param name="stance">Стойка.</param>
    public static int ScoreFromStance(PoliticalStanceKind stance) => stance switch
    {
        PoliticalStanceKind.Allied => 800,
        PoliticalStanceKind.Trade => 400,
        PoliticalStanceKind.Neutral => 0,
        PoliticalStanceKind.Cold => -400,
        PoliticalStanceKind.Hostile => -800,
        PoliticalStanceKind.Fear => -300,
        _ => 0,
    };

    /// <summary>Возвращает тон реплики для политической стойки.</summary>
    /// <param name="stance">Стойка или <see langword="null"/>.</param>
    public static NpcDialogueTone StanceTone(PoliticalStanceKind? stance) => stance switch
    {
        PoliticalStanceKind.Allied => NpcDialogueTone.Warm,
        PoliticalStanceKind.Trade => NpcDialogueTone.Neutral,
        PoliticalStanceKind.Neutral => NpcDialogueTone.Neutral,
        PoliticalStanceKind.Cold => NpcDialogueTone.Dry,
        PoliticalStanceKind.Hostile => NpcDialogueTone.Aggressive,
        PoliticalStanceKind.Fear => NpcDialogueTone.Fearful,
        _ => NpcDialogueTone.Neutral,
    };

    /// <summary>Возвращает название стойки для UI/журнала.</summary>
    /// <param name="stance">Стойка.</param>
    public static string DescribeStance(PoliticalStanceKind stance) => stance switch
    {
        PoliticalStanceKind.Allied => "союз",
        PoliticalStanceKind.Trade => "торговля",
        PoliticalStanceKind.Neutral => "нейтралитет",
        PoliticalStanceKind.Cold => "прохлада",
        PoliticalStanceKind.Hostile => "вражда",
        PoliticalStanceKind.Fear => "страх",
        _ => "нейтралитет",
    };

    private static string DescribeReason(PoliticalStanceKind stance, FactionId target)
    {
        string faction = NpcText.FactionName(target);
        return stance switch
        {
            PoliticalStanceKind.Allied => $"Союз: {faction} ближе всех по духу.",
            PoliticalStanceKind.Trade => $"Торговля с {faction} выгоднее вражды.",
            PoliticalStanceKind.Neutral => $"{faction}: чужие, но не мешают.",
            PoliticalStanceKind.Cold => $"{faction}: доверия не заслужили.",
            PoliticalStanceKind.Hostile => $"Вражда: так учит идеология и опыт общения с {faction}.",
            PoliticalStanceKind.Fear => $"Страх перед силой {faction}: лучше не злить.",
            _ => "Нейтралитет.",
        };
    }
}
