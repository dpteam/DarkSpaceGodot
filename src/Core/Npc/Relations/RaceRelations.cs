using System;
using System.Globalization;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Npc.Relations;

/// <summary>Место расы в матрице отношений: индекс, имя и связанная фракция-законодатель.</summary>
public sealed class RaceSeat
{
    /// <summary>Индекс расы (0…<see cref="RaceRelationRules.MaxRaces"/>−1).</summary>
    public int Index { get; set; }

    /// <summary>Название расы.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Фракция, представляющая интересы расы в законе/торговле (если есть).</summary>
    public FactionId? LawFaction { get; set; }

    /// <summary>Краткий архетип/культура расы (свободный текст).</summary>
    public string Archetype { get; set; } = string.Empty;

    /// <summary>Копия места.</summary>
    public RaceSeat Clone() => new()
    {
        Index = Index,
        Name = Name,
        LawFaction = LawFaction,
        Archetype = Archetype,
    };

    /// <summary>Нормализует поля места.</summary>
    public void Normalize()
    {
        Index = Math.Clamp(Index, 0, RaceRelationRules.MaxRaces - 1);
        string name = (Name ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            name = "Раса " + Index.ToString(CultureInfo.InvariantCulture);
        }

        Name = name.Length <= 48 ? name : name[..48];
        if (LawFaction.HasValue && !Enum.IsDefined(LawFaction.Value))
        {
            LawFaction = null;
        }

        string archetype = (Archetype ?? string.Empty).Trim();
        Archetype = archetype.Length <= 64 ? archetype : archetype[..64];
    }
}

/// <summary>Симметричная запись отношений двух рас: счёт, страх и торговый пакт.</summary>
public sealed class RaceRelationEntry
{
    /// <summary>Первый индекс расы (меньший).</summary>
    public int FirstIndex { get; set; }

    /// <summary>Второй индекс расы (больший).</summary>
    public int SecondIndex { get; set; }

    /// <summary>Счёт отношений −1000…+1000.</summary>
    public int Score { get; set; }

    /// <summary>Уровень страха/опасения 0…1000.</summary>
    public int Fear { get; set; }

    /// <summary>Есть ли торговый пакт.</summary>
    public bool TradePact { get; set; }

    /// <summary>Сводная ступень отношений по счёту.</summary>
    public RaceRelationKind Kind => RaceRelationRules.KindFromScore(Score);

    /// <summary>Копия записи.</summary>
    public RaceRelationEntry Clone() => new()
    {
        FirstIndex = FirstIndex,
        SecondIndex = SecondIndex,
        Score = Score,
        Fear = Fear,
        TradePact = TradePact,
    };

    /// <summary>Нормализует запись: порядок индексов, клампы, согласованность пакта.</summary>
    public void Normalize()
    {
        if (FirstIndex > SecondIndex)
        {
            (FirstIndex, SecondIndex) = (SecondIndex, FirstIndex);
        }

        Score = Math.Clamp(Score, -1000, 1000);
        Fear = Math.Clamp(Fear, 0, 1000);
        if (Score < NpcPoliticsModel.TradeScoreThreshold)
        {
            TradePact = false;
        }
    }
}

/// <summary>Отношение игрока с расой: уважение, авторитет, страх и доверие.</summary>
public sealed class RaceStanding
{
    /// <summary>Индекс расы.</summary>
    public int RaceIndex { get; set; }

    /// <summary>Уважение −1000…+1000 (компетентность, честь, вклад).</summary>
    public int Respect { get; set; }

    /// <summary>Авторитет −1000…+1000 (вес слова, право требовать).</summary>
    public int Authority { get; set; }

    /// <summary>Страх 0…1000 (насколько раса опасается игрока).</summary>
    public int Fear { get; set; }

    /// <summary>Доверие −1000…+1000 (готовность пускать и торговать).</summary>
    public int Trust { get; set; }

    /// <summary>Копия отношения.</summary>
    public RaceStanding Clone() => new()
    {
        RaceIndex = RaceIndex,
        Respect = Respect,
        Authority = Authority,
        Fear = Fear,
        Trust = Trust,
    };

    /// <summary>Нормализует поля отношения.</summary>
    public void Normalize()
    {
        RaceIndex = Math.Clamp(RaceIndex, 0, RaceRelationRules.MaxRaces - 1);
        Respect = Math.Clamp(Respect, -1000, 1000);
        Authority = Math.Clamp(Authority, -1000, 1000);
        Fear = Math.Clamp(Fear, 0, 1000);
        Trust = Math.Clamp(Trust, -1000, 1000);
    }
}

/// <summary>Производные эффекты отношения расы к игроку (данные для цен, миссий, доступа и розыска).</summary>
public sealed class RaceStandingEffects
{
    /// <summary>Индекс расы.</summary>
    public int RaceIndex { get; }

    /// <summary>Титул отношения («Чужак», «Уважаемый», «Легенда» и т.п.).</summary>
    public string Title { get; }

    /// <summary>Множитель цен у расы в permille (1000 — нейтрально, меньше — дешевле).</summary>
    public int PricePermille { get; }

    /// <summary>Множитель наград за миссии расы в permille.</summary>
    public int MissionRewardPermille { get; }

    /// <summary>Доступ к миссиям расы.</summary>
    public bool MissionAccess { get; }

    /// <summary>Разрешена ли стыковка/вход в поселения расы.</summary>
    public bool DockingAccess { get; }

    /// <summary>Разрешена ли открытая торговля.</summary>
    public bool TradeAccess { get; }

    /// <summary>Чувствительность правоохранителей расы к игроку в permille (влияет на розыск).</summary>
    public int WantedSensitivityPermille { get; }

    /// <summary>Тон диалогов расы с игроком.</summary>
    public NpcDialogueTone DialogueTone { get; }

    internal RaceStandingEffects(
        int raceIndex,
        string title,
        int pricePermille,
        int missionRewardPermille,
        bool missionAccess,
        bool dockingAccess,
        bool tradeAccess,
        int wantedSensitivityPermille,
        NpcDialogueTone dialogueTone)
    {
        RaceIndex = raceIndex;
        Title = title;
        PricePermille = pricePermille;
        MissionRewardPermille = missionRewardPermille;
        MissionAccess = missionAccess;
        DockingAccess = dockingAccess;
        TradeAccess = tradeAccess;
        WantedSensitivityPermille = wantedSensitivityPermille;
        DialogueTone = dialogueTone;
    }
}

/// <summary>
/// Пороговые правила отношений рас: ступени, титулы, цены, доступ и чувствительность розыска.
/// </summary>
public static class RaceRelationRules
{
    /// <summary>Максимальное число рас в матрице.</summary>
    public const int MaxRaces = 32;

    /// <summary>Порог союза по счёту.</summary>
    public const int AlliedThreshold = 600;

    /// <summary>Порог торгового партнёрства по счёту.</summary>
    public const int TradeThreshold = 200;

    /// <summary>Порог прохлады (нижняя граница нейтралитета) по счёту.</summary>
    public const int ColdThreshold = -200;

    /// <summary>Порог вражды (нижняя граница прохлады) по счёту.</summary>
    public const int HostileThreshold = -600;

    /// <summary>Переводит счёт отношений в ступень.</summary>
    /// <param name="score">Счёт −1000…+1000.</param>
    public static RaceRelationKind KindFromScore(int score)
    {
        if (score >= AlliedThreshold)
        {
            return RaceRelationKind.Allied;
        }

        if (score >= TradeThreshold)
        {
            return RaceRelationKind.Trade;
        }

        if (score > ColdThreshold)
        {
            return RaceRelationKind.Neutral;
        }

        if (score > HostileThreshold)
        {
            return RaceRelationKind.Cold;
        }

        return RaceRelationKind.Hostile;
    }

    /// <summary>Возвращает типовой счёт для ступени.</summary>
    /// <param name="kind">Ступень отношений.</param>
    public static int ScoreFromKind(RaceRelationKind kind) => kind switch
    {
        RaceRelationKind.Allied => 800,
        RaceRelationKind.Trade => 400,
        RaceRelationKind.Neutral => 0,
        RaceRelationKind.Cold => -400,
        RaceRelationKind.Hostile => -800,
        _ => 0,
    };

    /// <summary>Название ступени для UI.</summary>
    /// <param name="kind">Ступень отношений.</param>
    public static string DescribeKind(RaceRelationKind kind) => kind switch
    {
        RaceRelationKind.Allied => "союз",
        RaceRelationKind.Trade => "торговля",
        RaceRelationKind.Neutral => "нейтралитет",
        RaceRelationKind.Cold => "прохлада",
        RaceRelationKind.Hostile => "вражда",
        _ => "нейтралитет",
    };

    /// <summary>Сводная оценка отношения игрока с расой: respect + trust + authority/2 − fear/2.</summary>
    /// <param name="standing">Отношение.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="standing"/> равен <see langword="null"/>.</exception>
    public static int StandingScore(RaceStanding standing)
    {
        ArgumentNullException.ThrowIfNull(standing);
        return standing.Respect + standing.Trust + (standing.Authority / 2) - (standing.Fear / 2);
    }

    /// <summary>Титул отношения по сводной оценке.</summary>
    /// <param name="standing">Отношение.</param>
    public static string TitleFor(RaceStanding standing)
    {
        int score = StandingScore(standing);
        if (score >= 1400)
        {
            return "Легенда";
        }

        if (score >= 800)
        {
            return "Авторитет";
        }

        if (score >= 300)
        {
            return "Уважаемый";
        }

        if (score >= 0)
        {
            return "Знакомый";
        }

        if (score >= -500)
        {
            return "Чужак";
        }

        return "Изгой";
    }

    /// <summary>Множитель цен: 1150 − respect/4 − trust/8, кламп 700…1600.</summary>
    /// <param name="standing">Отношение.</param>
    public static int PricePermille(RaceStanding standing) => Math.Clamp(
        1150 - (standing.Respect / 4) - (standing.Trust / 8),
        700,
        1600);

    /// <summary>Множитель наград за миссии: 900 + respect/5 + authority/10 − fear/10, кламп 500…1800.</summary>
    /// <param name="standing">Отношение.</param>
    public static int MissionRewardPermille(RaceStanding standing) => Math.Clamp(
        900 + (standing.Respect / 5) + (standing.Authority / 10) - (standing.Fear / 10),
        500,
        1800);

    /// <summary>Доступ к миссиям: respect ≥ 200 и trust ≥ 100.</summary>
    /// <param name="standing">Отношение.</param>
    public static bool MissionAccess(RaceStanding standing) => standing.Respect >= 200 && standing.Trust >= 100;

    /// <summary>Доступ к стыковке/поселениям: respect ≥ −600 и trust ≥ −400.</summary>
    /// <param name="standing">Отношение.</param>
    public static bool DockingAccess(RaceStanding standing) => standing.Respect >= -600 && standing.Trust >= -400;

    /// <summary>Доступ к торговле: trust ≥ −700.</summary>
    /// <param name="standing">Отношение.</param>
    public static bool TradeAccess(RaceStanding standing) => standing.Trust >= -700;

    /// <summary>Чувствительность розыска: 1000 + fear/5 − respect/5, кламп 400…1600.</summary>
    /// <param name="standing">Отношение.</param>
    public static int WantedSensitivityPermille(RaceStanding standing) => Math.Clamp(
        1000 + (standing.Fear / 5) - (standing.Respect / 5),
        400,
        1600);

    /// <summary>Тон диалога расы с игроком.</summary>
    /// <param name="standing">Отношение.</param>
    public static NpcDialogueTone DialogueTone(RaceStanding standing)
    {
        if (standing.Fear >= 600)
        {
            return NpcDialogueTone.Fearful;
        }

        if (standing.Respect >= 400 && standing.Trust >= 200)
        {
            return NpcDialogueTone.Warm;
        }

        if (standing.Trust <= -300 || standing.Respect <= -500)
        {
            return NpcDialogueTone.Aggressive;
        }

        if (standing.Trust >= 100)
        {
            return NpcDialogueTone.Neutral;
        }

        return NpcDialogueTone.Dry;
    }

    /// <summary>Строит производные эффекты отношения.</summary>
    /// <param name="standing">Отношение.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="standing"/> равен <see langword="null"/>.</exception>
    public static RaceStandingEffects BuildEffects(RaceStanding standing)
    {
        ArgumentNullException.ThrowIfNull(standing);
        return new RaceStandingEffects(
            standing.RaceIndex,
            TitleFor(standing),
            PricePermille(standing),
            MissionRewardPermille(standing),
            MissionAccess(standing),
            DockingAccess(standing),
            TradeAccess(standing),
            WantedSensitivityPermille(standing),
            DialogueTone(standing));
    }
}

/// <summary>Независимый снимок матрицы отношений рас и отношений игрока для будущего UI.</summary>
public sealed class RaceRelationsSnapshot
{
    private readonly RaceSeat[] _races;
    private readonly RaceRelationEntry[] _relations;
    private readonly RaceStanding[] _standings;
    private readonly RaceStandingEffects[] _effects;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Расы (копии).</summary>
    public System.Collections.Generic.IReadOnlyList<RaceSeat> Races => _races;

    /// <summary>Симметричные отношения (копии).</summary>
    public System.Collections.Generic.IReadOnlyList<RaceRelationEntry> Relations => _relations;

    /// <summary>Отношения игрока с расами (копии).</summary>
    public System.Collections.Generic.IReadOnlyList<RaceStanding> Standings => _standings;

    /// <summary>Производные эффекты отношений.</summary>
    public System.Collections.Generic.IReadOnlyList<RaceStandingEffects> Effects => _effects;

    internal RaceRelationsSnapshot(
        ulong worldSeed,
        RaceSeat[] races,
        RaceRelationEntry[] relations,
        RaceStanding[] standings,
        RaceStandingEffects[] effects)
    {
        WorldSeed = worldSeed;
        _races = races;
        _relations = relations;
        _standings = standings;
        _effects = effects;
    }
}
