using System;
using System.Collections.Generic;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Romance;

/// <summary>Романтический профиль NPC или игрока: характер, вера, культура и предпочтения.</summary>
/// <remarks>
/// Профиль — чистые данные, воспроизводимые по <c>(worldSeed, profileSeed)</c>.
/// Он не зависит от сцен движка и не содержит откровенного контента.
/// </remarks>
public sealed class RomanceProfile
{
    /// <summary>Детерминированный идентификатор профиля.</summary>
    public ulong ProfileId { get; set; }

    /// <summary>Сид генерации профиля.</summary>
    public ulong Seed { get; set; }

    /// <summary>Тип цели (NPC или игрок).</summary>
    public RomanceTargetKind TargetKind { get; set; }

    /// <summary>Имя.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Название расы.</summary>
    public string RaceName { get; set; } = string.Empty;

    /// <summary>Индекс расы (0 — люди).</summary>
    public int RaceIndex { get; set; }

    /// <summary>Вера/уклад.</summary>
    public RomanceFaithKind Faith { get; set; }

    /// <summary>Культурный уклад.</summary>
    public RomanceCultureKind Culture { get; set; }

    /// <summary>Профессия.</summary>
    public RomanceProfessionKind Profession { get; set; }

    /// <summary>Архетип NPC (для совместимости и подарков).</summary>
    public NpcArchetype Archetype { get; set; }

    /// <summary>Фракция.</summary>
    public FactionId Faction { get; set; }

    /// <summary>Черты характера (10 шкал 0…100).</summary>
    public NpcTraits Traits { get; set; } = new();

    /// <summary>Репутация −1000…+1000.</summary>
    public int Reputation { get; set; }

    /// <summary>Сдержанность 0…100: неловкость от публичных проявлений.</summary>
    public int Reservedness { get; set; }

    /// <summary>Склонность к ревности 0…100.</summary>
    public int JealousyTendency { get; set; }

    /// <summary>Темп отношений 0…100: 0 — медленный, 100 — стремительный.</summary>
    public int RomanticPace { get; set; }

    /// <summary>Любимая категория подарка.</summary>
    public RomanceGiftKind PreferredGift { get; set; }

    /// <summary>Любимое место свидания.</summary>
    public RomanceVenueKind PreferredVenue { get; set; }

    /// <summary>Любимое занятие на свидании.</summary>
    public RomanceActivityKind PreferredActivity { get; set; }

    /// <summary>Склонность к исключительным отношениям.</summary>
    public bool PrefersExclusive { get; set; } = true;

    /// <summary>Короткая фраза о романтических предпочтениях для дневника.</summary>
    public string Tagline { get; set; } = string.Empty;

    /// <summary>Возвращает глубокую копию профиля.</summary>
    public RomanceProfile Clone() => new()
    {
        ProfileId = ProfileId,
        Seed = Seed,
        TargetKind = TargetKind,
        Name = Name,
        RaceName = RaceName,
        RaceIndex = RaceIndex,
        Faith = Faith,
        Culture = Culture,
        Profession = Profession,
        Archetype = Archetype,
        Faction = Faction,
        Traits = Traits.Clone(),
        Reputation = Reputation,
        Reservedness = Reservedness,
        JealousyTendency = JealousyTendency,
        RomanticPace = RomanticPace,
        PreferredGift = PreferredGift,
        PreferredVenue = PreferredVenue,
        PreferredActivity = PreferredActivity,
        PrefersExclusive = PrefersExclusive,
        Tagline = Tagline,
    };

    /// <summary>Нормализует профиль: перечисления, строки, диапазоны, черты.</summary>
    public void Normalize()
    {
        if (!RomanceJson.IsDefined(TargetKind))
        {
            TargetKind = RomanceTargetKind.Npc;
        }

        if (!RomanceJson.IsDefined(Faith))
        {
            Faith = RomanceFaithKind.Secular;
        }

        if (!RomanceJson.IsDefined(Culture))
        {
            Culture = RomanceCultureKind.Station;
        }

        if (!RomanceJson.IsDefined(Profession))
        {
            Profession = RomanceProfessionKind.Pilot;
        }

        if (!RomanceJson.IsDefined(Archetype))
        {
            Archetype = NpcArchetype.Dockworker;
        }

        if (!RomanceJson.IsDefined(Faction))
        {
            Faction = FactionId.FreeTradersGuild;
        }

        if (!RomanceJson.IsDefined(PreferredGift))
        {
            PreferredGift = RomanceGiftKind.Flowers;
        }

        if (!RomanceJson.IsDefined(PreferredVenue))
        {
            PreferredVenue = RomanceVenueKind.Bar;
        }

        if (!RomanceJson.IsDefined(PreferredActivity))
        {
            PreferredActivity = RomanceActivityKind.Conversation;
        }

        RaceIndex = RomanceJson.Clamp(RaceIndex, 0, 4096);
        Reputation = RomanceJson.Clamp(Reputation, -1000, 1000);
        Reservedness = RomanceJson.Clamp(Reservedness, 0, 100);
        JealousyTendency = RomanceJson.Clamp(JealousyTendency, 0, 100);
        RomanticPace = RomanceJson.Clamp(RomanticPace, 0, 100);
        Name = RomanceJson.NormalizeText(Name, 48);
        if (Name.Length == 0)
        {
            Name = "Незнакомец";
        }

        RaceName = RomanceJson.NormalizeText(RaceName, 48);
        if (RaceName.Length == 0)
        {
            RaceName = RaceIndex == 0 ? "Люди" : "Неизвестная раса";
        }

        Tagline = RomanceJson.NormalizeText(Tagline, 96);
        Traits ??= new NpcTraits();
        Traits.Normalize();
        if (ProfileId == 0UL)
        {
            ProfileId = Seed == 0UL ? 1UL : Seed;
        }
    }
}

/// <summary>Запрос на процедурную генерацию романтического профиля.</summary>
public sealed class RomanceGenerationRequest
{
    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Сид профиля (уникален внутри станции/поселения/экипажа).</summary>
    public ulong ProfileSeed { get; init; }

    /// <summary>Тип цели.</summary>
    public RomanceTargetKind TargetKind { get; init; }

    /// <summary>Имя; пусто — процедурное.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Индекс расы.</summary>
    public int RaceIndex { get; init; }

    /// <summary>Название расы; пусто — по индексу.</summary>
    public string RaceName { get; init; } = string.Empty;

    /// <summary>Желаемая вера; <see langword="null"/> — процедурная.</summary>
    public RomanceFaithKind? Faith { get; init; }

    /// <summary>Желаемая культура; <see langword="null"/> — процедурная.</summary>
    public RomanceCultureKind? Culture { get; init; }

    /// <summary>Желаемая профессия; <see langword="null"/> — процедурная.</summary>
    public RomanceProfessionKind? Profession { get; init; }

    /// <summary>Желаемый архетип; <see langword="null"/> — вывести из профессии.</summary>
    public NpcArchetype? Archetype { get; init; }

    /// <summary>Желаемая фракция; <see langword="null"/> — процедурная.</summary>
    public FactionId? Faction { get; init; }

    /// <summary>Готовые черты; <see langword="null"/> — процедурные.</summary>
    public NpcTraits? Traits { get; init; }
}

/// <summary>Детерминированный генератор романтических профилей.</summary>
/// <remarks>
/// Результат зависит только от <c>(worldSeed, profileSeed, targetKind)</c> и явных
/// переопределений запроса. Одинаковый запрос всегда даёт одинаковый профиль.
/// </remarks>
public static class RomanceProfileGenerator
{
    private static readonly string[] NpcNames =
    {
        "Лира", "Тейн", "Ора", "Кас", "Мира", "Дорн", "Сэй", "Ив", "Рок", "Ним",
        "Вэл", "Аста", "Крид", "Нора", "Зен", "Пиа", "Тар", "Юна", "Бран", "Эла",
    };

    /// <summary>Создаёт и нормализует профиль по запросу.</summary>
    /// <param name="request">Запрос генерации.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    public static RomanceProfile Create(RomanceGenerationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ulong root = RomanceSeeds.Root(request.WorldSeed);
        ulong seed = SeedHelper.Combine(
            root,
            request.ProfileSeed,
            (ulong)(uint)Math.Clamp((int)request.TargetKind, 0, 1));
        var rng = new DeterministicRandom(seed);

        var profile = new RomanceProfile
        {
            Seed = seed,
            TargetKind = request.TargetKind,
            RaceIndex = Math.Max(0, request.RaceIndex),
            Faith = request.Faith ?? (RomanceFaithKind)rng.NextInt(0, 7),
            Culture = request.Culture ?? (RomanceCultureKind)rng.NextInt(0, 6),
            Profession = request.Profession ?? (RomanceProfessionKind)rng.NextInt(0, 12),
            Archetype = request.Archetype ?? NpcArchetype.Dockworker,
            Faction = request.Faction ?? (FactionId)rng.NextInt(0, 6),
            Traits = request.Traits?.Clone() ?? new NpcTraits(new[]
            {
                rng.NextInt(25, 86), rng.NextInt(25, 86), rng.NextInt(25, 86),
                rng.NextInt(25, 86), rng.NextInt(25, 86), rng.NextInt(25, 86),
                rng.NextInt(25, 86), rng.NextInt(25, 86), rng.NextInt(25, 86),
                rng.NextInt(25, 86),
            }),
        };

        if (request.Archetype is null)
        {
            profile.Archetype = ArchetypeFor(profile.Profession);
        }

        profile.Name = string.IsNullOrWhiteSpace(request.Name)
            ? NpcNames[rng.NextInt(0, NpcNames.Length)]
            : request.Name.Trim();
        profile.RaceName = string.IsNullOrWhiteSpace(request.RaceName)
            ? profile.RaceIndex == 0 ? "Люди" : "Рождённые в пустоте"
            : request.RaceName.Trim();
        profile.Reputation = rng.NextInt(-200, 601);
        profile.Reservedness = RomanceJson.Clamp(
            (profile.Traits.Get(NpcTrait.Caution) + profile.Traits.Get(NpcTrait.Discipline)) / 2
            + FaithReserve(profile.Faith),
            0,
            100);
        profile.JealousyTendency = RomanceJson.Clamp(
            (profile.Traits.Get(NpcTrait.Aggression) + profile.Traits.Get(NpcTrait.Loyalty)) / 3
            + FaithJealousy(profile.Faith),
            0,
            100);
        profile.RomanticPace = RomanceJson.Clamp(
            (profile.Traits.Get(NpcTrait.Curiosity) + profile.Traits.Get(NpcTrait.Ambition)
             + (100 - profile.Traits.Get(NpcTrait.Caution))) / 3,
            0,
            100);
        profile.PreferredGift = PreferredGiftFor(profile);
        profile.PreferredVenue = PreferredVenueFor(profile);
        profile.PreferredActivity = PreferredActivityFor(profile);
        profile.PrefersExclusive = profile.Faith != RomanceFaithKind.Raider || rng.NextInt(0, 100) < 72;
        profile.Tagline = TaglineFor(profile);
        profile.Normalize();
        profile.ProfileId = SeedHelper.Combine(
            seed,
            SeedHelper.FromString("romance-profile"),
            (ulong)(uint)profile.Traits.Sociability,
            (ulong)(uint)profile.Faith);
        return profile;
    }

    /// <summary>Сопоставляет профессию ближайшему архетипу NPC.</summary>
    /// <param name="profession">Профессия.</param>
    public static NpcArchetype ArchetypeFor(RomanceProfessionKind profession) => profession switch
    {
        RomanceProfessionKind.Pilot => NpcArchetype.Courier,
        RomanceProfessionKind.Cook => NpcArchetype.Barkeep,
        RomanceProfessionKind.Mechanic => NpcArchetype.Engineer,
        RomanceProfessionKind.Scientist => NpcArchetype.Scientist,
        RomanceProfessionKind.Medic => NpcArchetype.Medic,
        RomanceProfessionKind.Soldier => NpcArchetype.Guard,
        RomanceProfessionKind.Trader => NpcArchetype.Trader,
        RomanceProfessionKind.Engineer => NpcArchetype.Engineer,
        RomanceProfessionKind.Xenobiologist => NpcArchetype.Scientist,
        RomanceProfessionKind.Priest => NpcArchetype.Priest,
        RomanceProfessionKind.Smuggler => NpcArchetype.Smuggler,
        RomanceProfessionKind.Miner => NpcArchetype.Dockworker,
        _ => NpcArchetype.Dockworker,
    };

    /// <summary>Выбирает любимую категорию подарка по характеру и вере.</summary>
    /// <param name="profile">Профиль.</param>
    public static RomanceGiftKind PreferredGiftFor(RomanceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.Faith is RomanceFaithKind.ArchitectOrthodox or RomanceFaithKind.Keeper)
        {
            return RomanceGiftKind.Book;
        }

        if (profile.Faith == RomanceFaithKind.Tribal)
        {
            return RomanceGiftKind.Craft;
        }

        if (profile.Traits.Get(NpcTrait.Greed) >= 65)
        {
            return RomanceGiftKind.Jewelry;
        }

        if (profile.Traits.Get(NpcTrait.Curiosity) >= 65)
        {
            return RomanceGiftKind.Artifact;
        }

        if (profile.Traits.Get(NpcTrait.Humor) >= 65)
        {
            return RomanceGiftKind.Music;
        }

        if (profile.Profession is RomanceProfessionKind.Cook or RomanceProfessionKind.Miner)
        {
            return RomanceGiftKind.Sweets;
        }

        return RomanceGiftKind.Flowers;
    }

    /// <summary>Выбирает любимое место свидания.</summary>
    /// <param name="profile">Профиль.</param>
    public static RomanceVenueKind PreferredVenueFor(RomanceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return profile.Faith switch
        {
            RomanceFaithKind.ArchitectOrthodox or RomanceFaithKind.Keeper => RomanceVenueKind.Temple,
            RomanceFaithKind.Tribal => RomanceVenueKind.Planet,
            RomanceFaithKind.Raider => RomanceVenueKind.Bar,
            _ => profile.Culture switch
            {
                RomanceCultureKind.Station => RomanceVenueKind.ObservationDeck,
                RomanceCultureKind.Metropolitan => RomanceVenueKind.Market,
                RomanceCultureKind.Frontier or RomanceCultureKind.Nomad => RomanceVenueKind.Planet,
                _ => RomanceVenueKind.Park,
            },
        };
    }

    /// <summary>Выбирает любимое занятие на свидании.</summary>
    /// <param name="profile">Профиль.</param>
    public static RomanceActivityKind PreferredActivityFor(RomanceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.Faith is RomanceFaithKind.ArchitectOrthodox or RomanceFaithKind.Keeper)
        {
            return RomanceActivityKind.Conversation;
        }

        if (profile.Faith == RomanceFaithKind.Tribal)
        {
            return RomanceActivityKind.Dance;
        }

        if (profile.Profession == RomanceProfessionKind.Cook)
        {
            return RomanceActivityKind.Meal;
        }

        if (profile.Traits.Get(NpcTrait.Curiosity) >= 65)
        {
            return RomanceActivityKind.Stargazing;
        }

        return profile.Traits.Get(NpcTrait.Humor) >= 65 ? RomanceActivityKind.Game : RomanceActivityKind.Walk;
    }

    private static string TaglineFor(RomanceProfile profile)
    {
        if (profile.Faith == RomanceFaithKind.Sectant)
        {
            return "доверяет только своим и не любит лишних глаз";
        }

        if (profile.Faith == RomanceFaithKind.Tribal)
        {
            return "ценит танец, дар и слово старших";
        }

        if (profile.Reservedness >= 70)
        {
            return "не спешит и не любит публичных сцен";
        }

        if (profile.RomanticPace >= 70)
        {
            return "действует быстро, пока звёзды не остыли";
        }

        return "верит в тихие разговоры и честные поступки";
    }

    private static int FaithReserve(RomanceFaithKind faith) => faith switch
    {
        RomanceFaithKind.ArchitectOrthodox => 18,
        RomanceFaithKind.Keeper => 14,
        RomanceFaithKind.Sectant => 22,
        RomanceFaithKind.Tribal => -8,
        RomanceFaithKind.Raider => -16,
        _ => 0,
    };

    private static int FaithJealousy(RomanceFaithKind faith) => faith switch
    {
        RomanceFaithKind.Raider => 16,
        RomanceFaithKind.Sectant => 12,
        RomanceFaithKind.Tribal => 6,
        RomanceFaithKind.Secular => -8,
        _ => 0,
    };
}

/// <summary>Фактор совместимости.</summary>
public enum RomanceCompatibilityKind
{
    /// <summary>Сходство характеров.</summary>
    Traits = 0,

    /// <summary>Совместимость архетипов.</summary>
    Archetype = 1,

    /// <summary>Культурная близость.</summary>
    Culture = 2,

    /// <summary>Вера и обряды.</summary>
    Faith = 3,

    /// <summary>Раса и ксенофобия.</summary>
    Race = 4,

    /// <summary>Профессии.</summary>
    Profession = 5,

    /// <summary>Репутация.</summary>
    Reputation = 6,

    /// <summary>Темп отношений.</summary>
    Pace = 7,
}

/// <summary>Вклад одного фактора в совместимость.</summary>
public sealed class RomanceCompatibilityFactor
{
    /// <summary>Вид фактора.</summary>
    public RomanceCompatibilityKind Kind { get; set; }

    /// <summary>Оценка фактора −1000…+1000.</summary>
    public int Score { get; set; }

    /// <summary>Вес фактора в процентах.</summary>
    public int Weight { get; set; }

    /// <summary>Короткое пояснение.</summary>
    public string Note { get; set; } = string.Empty;

    /// <summary>Вклад в итог (score × weight / 100).</summary>
    public int Contribution => Score * Weight / 100;

    /// <summary>Копия фактора.</summary>
    public RomanceCompatibilityFactor Clone() => new()
    {
        Kind = Kind,
        Score = Score,
        Weight = Weight,
        Note = Note,
    };

    /// <summary>Нормализует фактор.</summary>
    public void Normalize()
    {
        if (!RomanceJson.IsDefined(Kind))
        {
            Kind = RomanceCompatibilityKind.Traits;
        }

        Score = RomanceJson.Clamp(Score, -1000, 1000);
        Weight = RomanceJson.Clamp(Weight, 0, 100);
        Note = RomanceJson.NormalizeText(Note, 96);
    }
}

/// <summary>Результат оценки совместимости двух профилей.</summary>
public sealed class RomanceCompatibilityResult
{
    /// <summary>Итоговая совместимость 0…1000.</summary>
    public int Score { get; set; }

    /// <summary>Факторы совместимости (в стабильном порядке).</summary>
    public List<RomanceCompatibilityFactor> Factors { get; set; } = new();

    /// <summary>Текстовая сводка для диалога/дневника.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>Истина, если союз в принципе возможен.</summary>
    public bool IsViable => Score >= 250;

    /// <summary>Копия результата.</summary>
    public RomanceCompatibilityResult Clone()
    {
        var copy = new RomanceCompatibilityResult
        {
            Score = Score,
            Summary = Summary,
        };
        for (int i = 0; i < Factors.Count; i++)
        {
            copy.Factors.Add(Factors[i].Clone());
        }

        return copy;
    }

    /// <summary>Нормализует результат.</summary>
    public void Normalize()
    {
        Score = RomanceJson.Clamp(Score, 0, 1000);
        Summary = RomanceJson.NormalizeText(Summary, RomanceJson.MaxLineLength);
        Factors ??= new List<RomanceCompatibilityFactor>();
        var accepted = new List<RomanceCompatibilityFactor>(Factors.Count);
        for (int i = 0; i < Factors.Count && accepted.Count < 8; i++)
        {
            RomanceCompatibilityFactor? factor = Factors[i];
            if (factor is null)
            {
                continue;
            }

            factor.Normalize();
            accepted.Add(factor);
        }

        Factors = accepted;
    }
}

/// <summary>Оценка совместимости по чертам, архетипу, культуре, вере, расе, профессии и репутации.</summary>
/// <remarks>
/// Оценка — детерминированная арифметика над профилями, без ГПСЧ. Итог:
/// <c>clamp(500 + Σ(score × weight / 100) / 2, 0, 1000)</c>.
/// </remarks>
public static class RomanceCompatibility
{
    /// <summary>Оценивает совместимость двух профилей.</summary>
    /// <param name="first">Первый профиль.</param>
    /// <param name="second">Второй профиль.</param>
    /// <exception cref="ArgumentNullException">Если профиль равен <see langword="null"/>.</exception>
    public static RomanceCompatibilityResult Evaluate(RomanceProfile first, RomanceProfile second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        var result = new RomanceCompatibilityResult();
        Add(result, RomanceCompatibilityKind.Traits, TraitScore(first, second), 28, "характеры");
        Add(result, RomanceCompatibilityKind.Faith, FaithScore(first.Faith, second.Faith), 18, "вера");
        Add(result, RomanceCompatibilityKind.Culture, CultureScore(first.Culture, second.Culture), 10, "культура");
        Add(result, RomanceCompatibilityKind.Race, RaceScore(first, second), 10, "раса");
        Add(result, RomanceCompatibilityKind.Profession, ProfessionScore(first.Profession, second.Profession), 10, "профессии");
        Add(result, RomanceCompatibilityKind.Archetype, ArchetypeScore(first.Archetype, second.Archetype), 10, "роли");
        Add(result, RomanceCompatibilityKind.Pace, PaceScore(first.RomanticPace, second.RomanticPace), 8, "темп");
        Add(result, RomanceCompatibilityKind.Reputation, ReputationScore(first.Reputation, second.Reputation), 6, "репутация");
        result.Score = RomanceJson.Clamp(500 + Weighted(result.Factors) / 2, 0, 1000);
        result.Summary = BuildSummary(result);
        return result;
    }

    private static void Add(
        RomanceCompatibilityResult result,
        RomanceCompatibilityKind kind,
        int score,
        int weight,
        string note)
    {
        result.Factors.Add(new RomanceCompatibilityFactor
        {
            Kind = kind,
            Score = RomanceJson.Clamp(score, -1000, 1000),
            Weight = weight,
            Note = note,
        });
    }

    private static int Weighted(List<RomanceCompatibilityFactor> factors)
    {
        int total = 0;
        for (int i = 0; i < factors.Count; i++)
        {
            total += factors[i].Contribution;
        }

        return total;
    }

    private static int TraitScore(RomanceProfile first, RomanceProfile second)
    {
        NpcTrait[] keys =
        {
            NpcTrait.Humor, NpcTrait.Loyalty, NpcTrait.Caution, NpcTrait.Curiosity,
            NpcTrait.Piety, NpcTrait.Discipline, NpcTrait.Aggression, NpcTrait.Xenophobia,
        };
        int similarity = 0;
        for (int i = 0; i < keys.Length; i++)
        {
            similarity += 100 - Math.Abs(first.Traits.Get(keys[i]) - second.Traits.Get(keys[i]));
        }

        similarity /= keys.Length;
        int loyalty = (first.Traits.Get(NpcTrait.Loyalty) + second.Traits.Get(NpcTrait.Loyalty)) / 2;
        return RomanceJson.Clamp((similarity - 50) * 8 + (loyalty - 50) * 2, -1000, 1000);
    }

    private static int FaithScore(RomanceFaithKind first, RomanceFaithKind second)
    {
        if (first == second)
        {
            return first == RomanceFaithKind.Sectant ? 430
                : first == RomanceFaithKind.Tribal ? 340
                : 300;
        }

        if (first == RomanceFaithKind.Sectant || second == RomanceFaithKind.Sectant)
        {
            return -650;
        }

        if (first == RomanceFaithKind.Tribal || second == RomanceFaithKind.Tribal)
        {
            return -90;
        }

        bool orthodoxPair =
            (first == RomanceFaithKind.ArchitectOrthodox && second == RomanceFaithKind.ArchitectReformist)
            || (first == RomanceFaithKind.ArchitectReformist && second == RomanceFaithKind.ArchitectOrthodox);
        if (orthodoxPair)
        {
            return 170;
        }

        bool keeperSecular =
            (first == RomanceFaithKind.Keeper && second == RomanceFaithKind.Secular)
            || (first == RomanceFaithKind.Secular && second == RomanceFaithKind.Keeper);
        if (keeperSecular)
        {
            return 90;
        }

        if (first == RomanceFaithKind.Raider || second == RomanceFaithKind.Raider)
        {
            return -230;
        }

        return -110;
    }

    private static int CultureScore(RomanceCultureKind first, RomanceCultureKind second)
    {
        if (first == second)
        {
            return 270;
        }

        bool urbanPair =
            (first == RomanceCultureKind.Metropolitan && second == RomanceCultureKind.Station)
            || (first == RomanceCultureKind.Station && second == RomanceCultureKind.Metropolitan);
        if (urbanPair)
        {
            return 160;
        }

        bool roadPair =
            (first == RomanceCultureKind.Frontier && second == RomanceCultureKind.Nomad)
            || (first == RomanceCultureKind.Nomad && second == RomanceCultureKind.Frontier);
        if (roadPair)
        {
            return 130;
        }

        if (first == RomanceCultureKind.Tribal || second == RomanceCultureKind.Tribal)
        {
            return -220;
        }

        bool corporateFrontier =
            (first == RomanceCultureKind.Corporate && second == RomanceCultureKind.Frontier)
            || (first == RomanceCultureKind.Frontier && second == RomanceCultureKind.Corporate);
        if (corporateFrontier)
        {
            return -160;
        }

        return 20;
    }

    private static int RaceScore(RomanceProfile first, RomanceProfile second)
    {
        if (first.RaceIndex == second.RaceIndex)
        {
            return 240;
        }

        int xenophobia = (first.Traits.Get(NpcTrait.Xenophobia) + second.Traits.Get(NpcTrait.Xenophobia)) / 2;
        return RomanceJson.Clamp(-140 - (xenophobia * 5), -900, -140);
    }

    private static int ProfessionScore(RomanceProfessionKind first, RomanceProfessionKind second)
    {
        if (first == second)
        {
            return 120;
        }

        bool pair =
            (first == RomanceProfessionKind.Pilot && second == RomanceProfessionKind.Mechanic)
            || (first == RomanceProfessionKind.Mechanic && second == RomanceProfessionKind.Pilot)
            || (first == RomanceProfessionKind.Cook && second == RomanceProfessionKind.Trader)
            || (first == RomanceProfessionKind.Trader && second == RomanceProfessionKind.Cook)
            || (first == RomanceProfessionKind.Cook && second == RomanceProfessionKind.Miner)
            || (first == RomanceProfessionKind.Miner && second == RomanceProfessionKind.Cook)
            || (first == RomanceProfessionKind.Medic && second == RomanceProfessionKind.Soldier)
            || (first == RomanceProfessionKind.Soldier && second == RomanceProfessionKind.Medic)
            || (first == RomanceProfessionKind.Scientist && second == RomanceProfessionKind.Engineer)
            || (first == RomanceProfessionKind.Engineer && second == RomanceProfessionKind.Scientist)
            || (first == RomanceProfessionKind.Priest && second == RomanceProfessionKind.Medic)
            || (first == RomanceProfessionKind.Medic && second == RomanceProfessionKind.Priest);
        if (pair)
        {
            return 280;
        }

        bool friction =
            (first == RomanceProfessionKind.Smuggler && second == RomanceProfessionKind.Trader)
            || (first == RomanceProfessionKind.Trader && second == RomanceProfessionKind.Smuggler);
        return friction ? -180 : 0;
    }

    private static int ArchetypeScore(NpcArchetype first, NpcArchetype second)
    {
        if (first == second)
        {
            return 90;
        }

        bool pair =
            (first == NpcArchetype.Barkeep && second == NpcArchetype.Trader)
            || (first == NpcArchetype.Trader && second == NpcArchetype.Barkeep)
            || (first == NpcArchetype.Priest && second == NpcArchetype.Pilgrim)
            || (first == NpcArchetype.Pilgrim && second == NpcArchetype.Priest)
            || (first == NpcArchetype.Guard && second == NpcArchetype.Medic)
            || (first == NpcArchetype.Medic && second == NpcArchetype.Guard)
            || (first == NpcArchetype.Engineer && second == NpcArchetype.Scientist)
            || (first == NpcArchetype.Scientist && second == NpcArchetype.Engineer)
            || (first == NpcArchetype.Pirate && second == NpcArchetype.Smuggler)
            || (first == NpcArchetype.Smuggler && second == NpcArchetype.Pirate)
            || (first == NpcArchetype.Colonist && second == NpcArchetype.Courier)
            || (first == NpcArchetype.Courier && second == NpcArchetype.Colonist);
        if (pair)
        {
            return 250;
        }

        bool friction =
            (first == NpcArchetype.Guard && second == NpcArchetype.Pirate)
            || (first == NpcArchetype.Pirate && second == NpcArchetype.Guard)
            || (first == NpcArchetype.Priest && second == NpcArchetype.Pirate)
            || (first == NpcArchetype.Pirate && second == NpcArchetype.Priest)
            || (first == NpcArchetype.Trader && second == NpcArchetype.Pirate)
            || (first == NpcArchetype.Pirate && second == NpcArchetype.Trader);
        return friction ? -330 : 0;
    }

    private static int PaceScore(int first, int second)
    {
        int similarity = 100 - Math.Abs(first - second);
        return (similarity - 50) * 8;
    }

    private static int ReputationScore(int first, int second)
    {
        int average = (first + second) / 2;
        int difference = Math.Abs(first - second);
        return RomanceJson.Clamp(average / 4 - difference / 8, -300, 300);
    }

    private static string BuildSummary(RomanceCompatibilityResult result)
    {
        RomanceCompatibilityFactor? best = null;
        RomanceCompatibilityFactor? worst = null;
        for (int i = 0; i < result.Factors.Count; i++)
        {
            RomanceCompatibilityFactor factor = result.Factors[i];
            if (best is null || factor.Score > best.Score)
            {
                best = factor;
            }

            if (worst is null || factor.Score < worst.Score)
            {
                worst = factor;
            }
        }

        if (best is null || worst is null)
        {
            return "совместимость не определена";
        }

        string verdict = result.Score >= 700 ? "сильное притяжение"
            : result.Score >= 500 ? "есть шанс"
            : result.Score >= 300 ? "нужно время"
            : "вряд ли получится";
        return $"{verdict}: сильнее всего — {best.Note}, слабее всего — {worst.Note}";
    }
}
