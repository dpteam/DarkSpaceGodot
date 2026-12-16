using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Religion;

/// <summary>Профиль веры NPC или жителя поселения.</summary>
/// <remarks>
/// Профиль — данные: вера, набожность, сомнения, тайная ересь, участие в обрядах и десятины.
/// Он не зависит от узлов Godot и воспроизводится генератором по сидам.
/// </remarks>
public sealed class FaithProfile
{
    /// <summary>Детерминированный идентификатор профиля.</summary>
    public ulong ProfileId { get; set; }

    /// <summary>Сид генерации профиля.</summary>
    public ulong Seed { get; set; }

    /// <summary>Идентификатор религии (0 — вне веры).</summary>
    public ulong ReligionId { get; set; }

    /// <summary>Название религии для текста.</summary>
    public string ReligionName { get; set; } = string.Empty;

    /// <summary>Индекс расы (0+).</summary>
    public int RaceIndex { get; set; }

    /// <summary>Набожность 0…1000.</summary>
    public int Devotion { get; set; }

    /// <summary>Сомнения 0…1000.</summary>
    public int Doubt { get; set; }

    /// <summary>Характер ереси.</summary>
    public HeresyKind Heresy { get; set; }

    /// <summary>Тяжесть ереси 0…1000 (для дознания).</summary>
    public int HeresySeverity { get; set; }

    /// <summary>Уплачено десятины в кредитах (суммарно).</summary>
    public int TithePaidCredits { get; set; }

    /// <summary>Посещено обрядов.</summary>
    public int RitualsAttended { get; set; }

    /// <summary>Последний день, когда верующий был на обряде (−1 — не был).</summary>
    public long LastRitualDay { get; set; } = -1L;

    /// <summary>Число завершённых паломничеств.</summary>
    public int Pilgrimages { get; set; }

    /// <summary>Терпимость к другим верам 0…1000.</summary>
    public int Tolerance { get; set; }

    /// <summary>Итоговая набожность с учётом сомнений 0…1000.</summary>
    public int EffectiveDevotion => Math.Clamp(Devotion - (Doubt / 2), 0, 1000);

    /// <summary>Ступень веры по итоговой набожности.</summary>
    public FaithStance Stance
    {
        get
        {
            if (Heresy == HeresyKind.Open || Heresy == HeresyKind.Schismatic)
            {
                return FaithStance.Heretical;
            }

            int value = EffectiveDevotion;
            if (value >= 800)
            {
                return FaithStance.Zealot;
            }

            if (value >= 600)
            {
                return FaithStance.Devout;
            }

            if (value >= 350)
            {
                return FaithStance.Observant;
            }

            return value >= 150 ? FaithStance.Lukewarm : FaithStance.Doubting;
        }
    }

    /// <summary>Признак ереси любого вида.</summary>
    public bool IsHeretic => Heresy != HeresyKind.None;

    /// <summary>Риск доноса: насколько община заинтересована дознанием.</summary>
    public int DenunciationRisk => Heresy switch
    {
        HeresyKind.None => 0,
        HeresyKind.Secret => Math.Clamp(HeresySeverity / 2, 0, 1000),
        HeresyKind.Open => Math.Clamp(300 + (HeresySeverity / 2), 0, 1000),
        HeresyKind.Schismatic => Math.Clamp(500 + (HeresySeverity / 2), 0, 1000),
        _ => 0,
    };

    /// <summary>Копия профиля.</summary>
    public FaithProfile Clone() => new()
    {
        ProfileId = ProfileId,
        Seed = Seed,
        ReligionId = ReligionId,
        ReligionName = ReligionName,
        RaceIndex = RaceIndex,
        Devotion = Devotion,
        Doubt = Doubt,
        Heresy = Heresy,
        HeresySeverity = HeresySeverity,
        TithePaidCredits = TithePaidCredits,
        RitualsAttended = RitualsAttended,
        LastRitualDay = LastRitualDay,
        Pilgrimages = Pilgrimages,
        Tolerance = Tolerance,
    };

    /// <summary>Нормализует профиль: перечисления, строки и клампы.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(Heresy))
        {
            Heresy = HeresyKind.None;
        }

        RaceIndex = Math.Clamp(RaceIndex, 0, 4096);
        Devotion = Math.Clamp(Devotion, 0, 1000);
        Doubt = Math.Clamp(Doubt, 0, 1000);
        HeresySeverity = Math.Clamp(HeresySeverity, 0, 1000);
        TithePaidCredits = Math.Clamp(TithePaidCredits, 0, 10_000_000);
        RitualsAttended = Math.Clamp(RitualsAttended, 0, 1_000_000);
        Pilgrimages = Math.Clamp(Pilgrimages, 0, 10_000);
        Tolerance = Math.Clamp(Tolerance, 0, 1000);
        ReligionName = ReligionTextRules.Limit(ReligionName, ReligionLimits.MaxNameLength, "без веры");
        if (Heresy == HeresyKind.None)
        {
            HeresySeverity = 0;
        }

        if (ProfileId == 0UL)
        {
            ProfileId = Seed == 0UL ? 1UL : Seed;
        }
    }
}

/// <summary>Запрос на процедурную генерацию профиля веры.</summary>
public sealed class FaithGenerationRequest
{
    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Сид профиля (уникален внутри поселения/станции).</summary>
    public ulong FaithSeed { get; init; }

    /// <summary>Религия верующего; <see langword="null"/> — вне веры.</summary>
    public ReligionDef? Religion { get; init; }

    /// <summary>Индекс расы (0+).</summary>
    public int RaceIndex { get; init; }
}

/// <summary>
/// Детерминированный генератор профилей веры и религиозной картины поселения.
/// </summary>
public static class FaithProfileGenerator
{
    /// <summary>Генерирует профиль веры.</summary>
    /// <param name="request">Запрос генерации; отрицательный индекс расы клампится в 0.</param>
    /// <returns>Новый нормализованный профиль.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    public static FaithProfile Generate(FaithGenerationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ulong root = ReligionSeeds.Root(request.WorldSeed, ReligionSeeds.ContentVersion);
        ulong seed = request.FaithSeed == 0UL ? NonZero(ReligionSeeds.Mix(request.WorldSeed ^ 0xFA17UL)) : request.FaithSeed;
        ReligionDef? religion = request.Religion;
        int raceIndex = Math.Max(0, request.RaceIndex);

        int purity = religion?.Purity ?? 300;
        int missionary = religion?.Missionary ?? 200;
        int devotion = Math.Clamp(
            150 + ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.Devotion, seed, 0L, 0), 0, 650)
                + ((purity - 500) / 5),
            0,
            1000);
        int doubt = Math.Clamp(
            ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.Doubt, seed, 0L, 0), 0, 500)
                + ((600 - missionary) / 5),
            0,
            1000);
        int tolerance = Math.Clamp(
            700 - (purity / 2) + ReligionSeeds.Range(
                ReligionSeeds.For(root, ReligionSeedPurpose.ReactionPick, seed, 0L, 1),
                -100,
                101),
            0,
            1000);

        var profile = new FaithProfile
        {
            ProfileId = NonZero(ReligionSeeds.For(root, ReligionSeedPurpose.FaithId, seed, 0L, 0)),
            Seed = seed,
            ReligionId = religion?.Id ?? 0UL,
            ReligionName = religion?.Name ?? "без веры",
            RaceIndex = raceIndex,
            Devotion = devotion,
            Doubt = doubt,
            Tolerance = tolerance,
        };

        int heresyRoll = ReligionSeeds.Permille(
            ReligionSeeds.For(root, ReligionSeedPurpose.HeresyPick, seed, 0L, 0));
        if (doubt >= 450 && heresyRoll < 380)
        {
            profile.Heresy = heresyRoll switch
            {
                < 180 => HeresyKind.Secret,
                < 300 => HeresyKind.Open,
                _ => HeresyKind.Schismatic,
            };
            profile.HeresySeverity = Math.Clamp(200 + ReligionSeeds.Range(
                ReligionSeeds.For(root, ReligionSeedPurpose.HeresyPick, seed, 0L, 1),
                0,
                700),
                0,
                1000);
        }

        profile.Normalize();
        return profile;
    }

    /// <summary>Генерирует религиозную картину поселения: доли веры и напряжение.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="religion">Доминирующая религия.</param>
    /// <param name="citySeed">Сид города или станции.</param>
    /// <param name="competingReligions">Число конкурирующих вер в поселении (0…12).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="religion"/> равен <see langword="null"/>.</exception>
    public static SettlementFaith GenerateSettlementFaith(
        ulong worldSeed,
        ReligionDef religion,
        ulong citySeed,
        int competingReligions)
    {
        ArgumentNullException.ThrowIfNull(religion);
        ulong root = ReligionSeeds.Root(worldSeed, ReligionSeeds.ContentVersion);
        int competitors = Math.Clamp(competingReligions, 0, 12);
        int dominant = Math.Clamp(
            550 + ReligionSeeds.Range(
                ReligionSeeds.For(root, ReligionSeedPurpose.ReactionPick, citySeed, 0L, 5),
                0,
                400)
                - (competitors * 40),
            200,
            990);
        int minority = competitors == 0 ? 0 : Math.Clamp(1000 - dominant, 0, 800);
        int tension = Math.Clamp(
            (competitors * 90) + (religion.Militancy / 8) - (religion.Mysticism / 6),
            0,
            1000);

        var faith = new SettlementFaith
        {
            CitySeed = citySeed,
            ReligionId = religion.Id,
            ReligionName = religion.Name,
            Followers = Math.Clamp(
                400 + ReligionSeeds.Range(
                    ReligionSeeds.For(root, ReligionSeedPurpose.RaceAttitude, citySeed, 0L, 1),
                    0,
                    9200),
                0,
                100_000),
            DominantSharePermille = dominant,
            MinoritySharePermille = minority,
            Tension = tension,
            AttitudeToPlayer = tension >= 600 ? FaithReactionKind.Wary : FaithReactionKind.Curious,
        };
        faith.Normalize();
        return faith;
    }

    private static ulong NonZero(ulong value) => value == 0UL ? 1UL : value;
}

/// <summary>Религиозная картина поселения: доли веры, напряжение и отношение к игроку.</summary>
public sealed class SettlementFaith
{
    /// <summary>Сид города или станции.</summary>
    public ulong CitySeed { get; set; }

    /// <summary>Идентификатор доминирующей религии.</summary>
    public ulong ReligionId { get; set; }

    /// <summary>Название доминирующей религии.</summary>
    public string ReligionName { get; set; } = string.Empty;

    /// <summary>Число верующих в поселении.</summary>
    public int Followers { get; set; }

    /// <summary>Доля доминирующей веры в permille.</summary>
    public int DominantSharePermille { get; set; }

    /// <summary>Доля иных вер в permille.</summary>
    public int MinoritySharePermille { get; set; }

    /// <summary>Религиозное напряжение 0…1000.</summary>
    public int Tension { get; set; }

    /// <summary>Отношение местных к игроку по вере.</summary>
    public FaithReactionKind AttitudeToPlayer { get; set; }

    /// <summary>Копия картины поселения.</summary>
    public SettlementFaith Clone() => new()
    {
        CitySeed = CitySeed,
        ReligionId = ReligionId,
        ReligionName = ReligionName,
        Followers = Followers,
        DominantSharePermille = DominantSharePermille,
        MinoritySharePermille = MinoritySharePermille,
        Tension = Tension,
        AttitudeToPlayer = AttitudeToPlayer,
    };

    /// <summary>Нормализует картину поселения: доли, клампы и строки.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(AttitudeToPlayer))
        {
            AttitudeToPlayer = FaithReactionKind.Neutral;
        }

        Followers = Math.Clamp(Followers, 0, 10_000_000);
        DominantSharePermille = Math.Clamp(DominantSharePermille, 0, 1000);
        MinoritySharePermille = Math.Clamp(MinoritySharePermille, 0, 1000);
        Tension = Math.Clamp(Tension, 0, 1000);
        ReligionName = ReligionTextRules.Limit(ReligionName, ReligionLimits.MaxNameLength, "без веры");
    }
}

/// <summary>Реакция верующего на игрока: вид, тон, сдвиги репутации и реплика.</summary>
public sealed class FaithReaction
{
    /// <summary>Вид реакции.</summary>
    public FaithReactionKind Kind { get; set; }

    /// <summary>Тон реплики.</summary>
    public FaithTone Tone { get; set; }

    /// <summary>Сдвиг репутации у верующего −1000…+1000.</summary>
    public int ReputationDelta { get; set; }

    /// <summary>Сдвиг набожности верующего −1000…+1000.</summary>
    public int PietyDelta { get; set; }

    /// <summary>Сдвиг подозрения/дознания 0…1000.</summary>
    public int SuspicionDelta { get; set; }

    /// <summary>Реплика верующего с подставленными плейсхолдерами.</summary>
    public string Line { get; set; } = string.Empty;

    /// <summary>Нормализует реакцию: перечисления, клампы и строку.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(Kind))
        {
            Kind = FaithReactionKind.Neutral;
        }

        if (!Enum.IsDefined(Tone))
        {
            Tone = FaithTone.Neutral;
        }

        ReputationDelta = Math.Clamp(ReputationDelta, -1000, 1000);
        PietyDelta = Math.Clamp(PietyDelta, -1000, 1000);
        SuspicionDelta = Math.Clamp(SuspicionDelta, 0, 1000);
        Line = ReligionTextRules.Limit(Line, 240, string.Empty);
    }
}

/// <summary>Контекст реакции верующего на игрока.</summary>
public sealed class FaithReactionContext
{
    /// <summary>Событие, на которое реагируют.</summary>
    public FaithEventKind Event { get; init; }

    /// <summary>Уровень розыска игрока (0…6).</summary>
    public int PlayerWantedLevel { get; init; }

    /// <summary>Сумма десятины, уплаченной игроком, в кредитах.</summary>
    public int PlayerTitheCredits { get; init; }

    /// <summary>Игрок той же веры.</summary>
    public bool PlayerSharesFaith { get; init; }

    /// <summary>Праздничный день у веры.</summary>
    public bool IsFestivalDay { get; init; }

    /// <summary>Имя игрока для реплики.</summary>
    public string PlayerName { get; init; } = string.Empty;
}

/// <summary>Правила реакции верующих на игрока по вере.</summary>
public static class FaithReactionRules
{
    /// <summary>Оценивает реакцию верующего на событие.</summary>
    /// <param name="religion">Религия верующего (может быть <see langword="null"/> — вне веры).</param>
    /// <param name="believer">Профиль веры верующего.</param>
    /// <param name="context">Контекст события.</param>
    /// <returns>Нормализованная реакция.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="believer"/> или <paramref name="context"/> равны <see langword="null"/>.</exception>
    public static FaithReaction Evaluate(
        ReligionDef? religion,
        FaithProfile believer,
        FaithReactionContext context)
    {
        ArgumentNullException.ThrowIfNull(believer);
        ArgumentNullException.ThrowIfNull(context);

        int score = BaseScore(context);
        int militancy = religion?.Militancy ?? 300;
        int mysticism = religion?.Mysticism ?? 300;
        bool atheist = religion?.Archetype == ReligionArchetype.ScientificAtheism;

        if (context.Event == FaithEventKind.PlayerWanted)
        {
            score -= militancy / 4;
            score += (1000 - mysticism) / 10;
        }

        if (context.Event == FaithEventKind.PlayerDesecrated && mysticism >= 600)
        {
            score -= 100;
        }

        if (context.Event == FaithEventKind.PlayerPilgrim && atheist)
        {
            score = Math.Min(score, -50);
        }

        score = score * StanceFactor(believer.Stance) / 100;
        if (score < 0)
        {
            score -= (500 - believer.Tolerance) / 2;
        }
        else
        {
            score += (believer.Tolerance - 500) / 4;
        }

        score = Math.Clamp(score, -1000, 1000);
        FaithReactionKind kind = KindFromScore(score, believer, militancy);
        if (atheist && context.Event is FaithEventKind.SharedFaith or FaithEventKind.PlayerPilgrim)
        {
            kind = FaithReactionKind.Mocking;
        }

        var reaction = new FaithReaction
        {
            Kind = kind,
            Tone = ToneFor(kind),
            ReputationDelta = score,
            PietyDelta = context.Event switch
            {
                FaithEventKind.SharedFaith => 20,
                FaithEventKind.PlayerHelpedClergy => 15,
                FaithEventKind.PlayerDesecrated => -40,
                _ => 0,
            },
            SuspicionDelta = context.Event switch
            {
                FaithEventKind.PlayerDesecrated => 250,
                FaithEventKind.PlayerWanted => Math.Clamp(context.PlayerWantedLevel * 120, 0, 600),
                FaithEventKind.PlayerHeretic => 200,
                _ => 0,
            },
        };
        reaction.Line = LineFor(kind, context.Event, religion, context.PlayerName);
        reaction.Normalize();
        return reaction;
    }

    private static int BaseScore(FaithReactionContext context)
    {
        return context.Event switch
        {
            FaithEventKind.FirstContact => 30,
            FaithEventKind.SharedFaith => context.PlayerSharesFaith ? 320 : -80,
            FaithEventKind.PlayerTithed => 120 + Math.Clamp(context.PlayerTitheCredits / 10, 0, 300),
            FaithEventKind.PlayerDesecrated => -650,
            FaithEventKind.PlayerWanted => -140 * Math.Clamp(context.PlayerWantedLevel, 0, 6),
            FaithEventKind.PlayerHeretic => -380,
            FaithEventKind.PlayerPilgrim => 220,
            FaithEventKind.PlayerHelpedClergy => 280,
            FaithEventKind.FestivalDay => context.IsFestivalDay ? 80 : 20,
            _ => 0,
        };
    }

    private static int StanceFactor(FaithStance stance) => stance switch
    {
        FaithStance.Zealot => 150,
        FaithStance.Devout => 125,
        FaithStance.Observant => 100,
        FaithStance.Lukewarm => 70,
        FaithStance.Doubting => 50,
        _ => 60,
    };

    private static FaithReactionKind KindFromScore(int score, FaithProfile believer, int militancy)
    {
        if (score >= 500)
        {
            return FaithReactionKind.Reverent;
        }

        if (score >= 250)
        {
            return FaithReactionKind.Welcome;
        }

        if (score >= 80)
        {
            return FaithReactionKind.Curious;
        }

        if (score >= -80)
        {
            return FaithReactionKind.Neutral;
        }

        if (score >= -250)
        {
            return FaithReactionKind.Wary;
        }

        if (score >= -450)
        {
            return FaithReactionKind.Suspicious;
        }

        if (believer.EffectiveDevotion < 300 && militancy >= 600)
        {
            return FaithReactionKind.Fearful;
        }

        return FaithReactionKind.Hostile;
    }

    private static FaithTone ToneFor(FaithReactionKind kind) => kind switch
    {
        FaithReactionKind.Reverent => FaithTone.Reverent,
        FaithReactionKind.Welcome => FaithTone.Warm,
        FaithReactionKind.Curious => FaithTone.Neutral,
        FaithReactionKind.Neutral => FaithTone.Neutral,
        FaithReactionKind.Wary => FaithTone.Dry,
        FaithReactionKind.Suspicious => FaithTone.Dry,
        FaithReactionKind.Hostile => FaithTone.Aggressive,
        FaithReactionKind.Fearful => FaithTone.Fearful,
        FaithReactionKind.Mocking => FaithTone.Wry,
        _ => FaithTone.Neutral,
    };

    private static string LineFor(
        FaithReactionKind kind,
        FaithEventKind faithEvent,
        ReligionDef? religion,
        string? playerName)
    {
        string player = string.IsNullOrWhiteSpace(playerName) ? "пилот" : playerName.Trim();
        string religionName = religion?.Name ?? "вера";
        string template = (faithEvent, kind) switch
        {
            (FaithEventKind.SharedFaith, FaithReactionKind.Reverent) => "«{player}, ты свой: свеча уже горит за тебя».",
            (FaithEventKind.SharedFaith, FaithReactionKind.Welcome) => "«Мир твоему экипажу, {player}. Вера помнит своих».",
            (FaithEventKind.SharedFaith, _) => "«{religion} знает тебя, {player}, но не доверяет».",
            (FaithEventKind.PlayerTithed, FaithReactionKind.Reverent) => "«Щедрость твоя записана, {player}, и казна помнит».",
            (FaithEventKind.PlayerTithed, _) => "«Десятина принята, {player}. Приходи на обряд».",
            (FaithEventKind.PlayerDesecrated, _) => "«{player}, ты осквернил {religion}. Уходи и не возвращайся».",
            (FaithEventKind.PlayerWanted, FaithReactionKind.Hostile) => "«Розыск виден на корпусе, {player}. Стража уже идёт».",
            (FaithEventKind.PlayerWanted, FaithReactionKind.Fearful) => "«Не здесь, {player}. Не в этом доке».",
            (FaithEventKind.PlayerWanted, _) => "«Слышал про твой розыск, {player}. Держи дистанцию».",
            (FaithEventKind.PlayerHeretic, _) => "«Ересь слышна в твоих словах, {player}. {religion} не молчит».",
            (FaithEventKind.PlayerPilgrim, _) => "«Ты вернулся с дороги, {player}. Расскажи, что видел».",
            (FaithEventKind.PlayerHelpedClergy, _) => "«{religion} не забудет помощи, {player}».",
            (FaithEventKind.FestivalDay, _) => "«Сегодня праздник, {player}. Даже чужим наливают».",
            (FaithEventKind.FirstContact, FaithReactionKind.Mocking) => "«Атеист? Тогда молись вакууму, {player}».",
            _ => "«{player}, в этом доке веру помнят».",
        };

        return ReligionText.Format(template, religion, religion?.Name, religionName, player);
    }
}

/// <summary>Эффекты веры как данные для диалогов, миссий, торговли и розыска.</summary>
public sealed class FaithEffects
{
    /// <summary>Скидка или наценка на рынке в permille (−300…+300).</summary>
    public int MarketModifierPermille { get; set; }

    /// <summary>Модификатор миссий и наград в permille (−300…+300).</summary>
    public int MissionModifierPermille { get; set; }

    /// <summary>Чувствительность общины к розыску игрока 0…1000.</summary>
    public int WantedSensitivityPermille { get; set; }

    /// <summary>Шанс укрытия разыскиваемого 0…1000.</summary>
    public int ShelterChancePermille { get; set; }

    /// <summary>Ожидаемая десятина с игрока в кредитах 0…1000.</summary>
    public int TitheExpectationCredits { get; set; }

    /// <summary>Тон диалога духовенства.</summary>
    public FaithTone Tone { get; set; }

    /// <summary>Нормализует эффекты: клампы и перечисление.</summary>
    public void Normalize()
    {
        MarketModifierPermille = Math.Clamp(MarketModifierPermille, -300, 300);
        MissionModifierPermille = Math.Clamp(MissionModifierPermille, -300, 300);
        WantedSensitivityPermille = Math.Clamp(WantedSensitivityPermille, 0, 1000);
        ShelterChancePermille = Math.Clamp(ShelterChancePermille, 0, 1000);
        TitheExpectationCredits = Math.Clamp(TitheExpectationCredits, 0, 1000);
        if (!Enum.IsDefined(Tone))
        {
            Tone = FaithTone.Neutral;
        }
    }
}

/// <summary>Правила расчёта эффектов веры для экономики, миссий и розыска.</summary>
public static class FaithRules
{
    /// <summary>Считает эффекты веры по религии, организации и реакции.</summary>
    /// <param name="religion">Религия (может быть <see langword="null"/>).</param>
    /// <param name="organization">Организация веры (может быть <see langword="null"/>).</param>
    /// <param name="believer">Профиль веры.</param>
    /// <param name="reaction">Реакция верующего на игрока.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="believer"/> или <paramref name="reaction"/> равны <see langword="null"/>.</exception>
    public static FaithEffects BuildEffects(
        ReligionDef? religion,
        ReligionOrg? organization,
        FaithProfile believer,
        FaithReaction reaction)
    {
        ArgumentNullException.ThrowIfNull(believer);
        ArgumentNullException.ThrowIfNull(reaction);

        int sympathy = reaction.ReputationDelta;
        int purity = religion?.Purity ?? 300;
        int militancy = religion?.Militancy ?? 300;
        int mysticism = religion?.Mysticism ?? 300;
        int tithePermille = religion?.TithePermille ?? 0;

        var effects = new FaithEffects
        {
            MarketModifierPermille = (sympathy / 10) + ((1000 - purity) / 20),
            MissionModifierPermille = sympathy / 8,
            WantedSensitivityPermille = 200 + (militancy / 2) - ((1000 - mysticism) / 4),
            ShelterChancePermille = sympathy <= 0
                ? 0
                : (sympathy + (1000 - militancy)) / 2,
            TitheExpectationCredits = 10 + (tithePermille / 4) + (believer.EffectiveDevotion / 20),
            Tone = reaction.Tone,
        };

        if (organization is not null)
        {
            effects.ShelterChancePermille += organization.WantedPolicy == WantedFaithPolicy.Shelter ? 150 : 0;
            effects.WantedSensitivityPermille += organization.Politics.Influence / 5;
        }

        effects.Normalize();
        return effects;
    }
}
