using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Religion;

/// <summary>
/// Детерминированный генератор религий по <c>(worldSeed, race, faction, citySeed)</c>.
/// </summary>
/// <remarks>
/// <para>
/// Один и тот же запрос всегда даёт идентичную религию: архетип, имя, эпитет, пантеон с отношениями,
/// догматы, ценности, табу, праздники, обряды и символ. Генератор не использует системные часы,
/// недетерминированный ГПСЧ, глобальные идентификаторы и хеши строк платформы: все решения —
/// stateless-хеши <see cref="ReligionSeeds"/>.
/// </para>
/// <para>
/// Число божеств монотеизма — 1, научного атеизма — 0; явно заданное число клампится в 0…12.
/// </para>
/// </remarks>
public static class ReligionGenerator
{
    private static readonly string[] MythTemplates =
    {
        "Говорят, {deity} спустился в док и починил первый корпус.",
        "Первым храмом {religion} был грузовой отсек, где {deity} оставил чертёж.",
        "В год, когда погасли звёзды, {deity} научил экипаж считать десятину.",
        "Книга {religion} начинается словами: «{deity} не отвечает на шум».",
        "Основатель {religion} выжил в пустоте, потому что слушал {deity}.",
        "Символ {religion} нашли на обшивке корабля, вернувшегося без экипажа.",
    };

    private const int AxisVariance = 60;
    private const int TitheVariance = 20;
    private const int MinRitualCount = 6;
    private const int MaxRitualCount = 9;

    /// <summary>Генерирует религию.</summary>
    /// <param name="request">Запрос генерации; отрицательный индекс расы клампится в 0.</param>
    /// <returns>Новая нормализованная религия.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    public static ReligionDef Generate(ReligionGenerationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ulong root = ReligionSeeds.Root(request.WorldSeed, ReligionSeeds.ContentVersion);
        ulong seed = request.ReligionSeed == 0UL
            ? NonZero(ReligionSeeds.Mix(request.WorldSeed ^ 0xA11CE5EEDUL))
            : request.ReligionSeed;
        int raceIndex = Math.Max(0, request.RaceIndex);
        ulong citySeed = request.CitySeed;

        ReligionArchetype archetype = request.Archetype
            ?? PickArchetype(root, seed, request.Faction, raceIndex, citySeed);
        ReligionArchetypeDefinition definition = ReligionCatalog.GetArchetype(archetype);

        var religion = new ReligionDef
        {
            Id = NonZero(ReligionSeeds.For(root, ReligionSeedPurpose.ReligionId, seed, 0L, 0)),
            Seed = seed,
            Archetype = archetype,
            WorldSeed = request.WorldSeed,
            RaceIndex = raceIndex,
            RaceName = string.IsNullOrWhiteSpace(request.RaceName)
                ? ProceduralRaceName(root, raceIndex)
                : request.RaceName.Trim(),
            Faction = request.Faction,
            CitySeed = citySeed,
            Purity = Axis(root, seed, definition.Purity, 0),
            Militancy = Axis(root, seed, definition.Militancy, 1),
            Mysticism = Axis(root, seed, definition.Mysticism, 2),
            Missionary = Axis(root, seed, definition.Missionary, 3),
            TithePermille = Math.Clamp(
                definition.TithePermille + ReligionSeeds.Range(
                    ReligionSeeds.For(root, ReligionSeedPurpose.AxisPick, seed, 0L, 4),
                    -TitheVariance,
                    TitheVariance + 1),
                0,
                300),
        };

        religion.Name = ReligionNameGenerator.GenerateReligionName(root, seed, definition, raceIndex, citySeed);
        religion.Epithet = ReligionNameGenerator.GenerateEpithet(root, seed, definition);
        religion.Symbol = ReligionNameGenerator.GenerateSymbol(root, seed, definition);
        religion.Deities = BuildDeities(root, seed, definition, request.DeityCount);
        religion.Dogmas = BuildDogmas(root, seed, definition, religion.Purity);
        religion.Values = BuildValues(root, seed);
        religion.Taboos = BuildTaboos(root, seed);
        religion.Holidays = BuildHolidays(root, seed, definition);
        religion.Rituals = BuildRituals(root, seed, definition, religion);
        religion.PreferredOrganizations.AddRange(definition.OrganizationKinds);

        string primaryDeity = religion.Deities.Count > 0 ? religion.Deities[0].Name : religion.Name;
        religion.Description = string.Create(
            CultureInfo.InvariantCulture,
            $"{definition.Title}: {definition.Description} Общины расы «{religion.RaceName}» почитают {primaryDeity}.");
        int mythIndex = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.LorePick, seed, 0L, 0),
            0,
            MythTemplates.Length);
        religion.FoundingMyth = ReligionText.Format(MythTemplates[mythIndex], religion, primaryDeity);
        religion.Normalize();
        return religion;
    }

    /// <summary>
    /// Генерирует пакет из <paramref name="count"/> религий с производными сидами (детерминированно).
    /// </summary>
    /// <param name="request">Базовый запрос (его <see cref="ReligionGenerationRequest.ReligionSeed"/> — корневой для пакета).</param>
    /// <param name="count">Число религий (1…64).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    public static List<ReligionDef> GenerateBatch(ReligionGenerationRequest request, int count)
    {
        ArgumentNullException.ThrowIfNull(request);
        int total = Math.Clamp(count, 1, 64);
        ulong root = ReligionSeeds.Root(request.WorldSeed, ReligionSeeds.ContentVersion);
        var result = new List<ReligionDef>(total);
        for (int i = 0; i < total; i++)
        {
            ulong derived = NonZero(ReligionSeeds.For(
                root,
                ReligionSeedPurpose.ReligionId,
                request.ReligionSeed,
                i,
                1000));
            result.Add(Generate(new ReligionGenerationRequest
            {
                WorldSeed = request.WorldSeed,
                ReligionSeed = derived,
                RaceIndex = request.RaceIndex,
                RaceName = request.RaceName,
                Faction = request.Faction,
                CitySeed = request.CitySeed,
                Archetype = request.Archetype,
                DeityCount = request.DeityCount,
            }));
        }

        return result;
    }

    /// <summary>Детерминированно выбирает архетип религии с учётом фракции, расы и города.</summary>
    /// <param name="root">Корневой сид.</param>
    /// <param name="seed">Сид религии.</param>
    /// <param name="faction">Фракция.</param>
    /// <param name="raceIndex">Индекс расы.</param>
    /// <param name="citySeed">Сид города.</param>
    public static ReligionArchetype PickArchetype(ulong root, ulong seed, FactionId faction, int raceIndex, ulong citySeed)
    {
        IReadOnlyList<ReligionArchetypeDefinition> definitions = ReligionCatalog.ArchetypeDefinitions;
        var weights = new int[definitions.Count];
        int total = 0;
        for (int i = 0; i < definitions.Count; i++)
        {
            ReligionArchetypeDefinition candidate = definitions[i];
            int weight = 100;
            if (candidate.AffinityFactions.Contains(faction))
            {
                weight += 250;
            }

            weight += RaceBonus(raceIndex, candidate.Archetype);
            weight += ReligionSeeds.Range(
                ReligionSeeds.For(root, ReligionSeedPurpose.ArchetypePick, seed, (long)(citySeed % 97UL), i),
                0,
                40);
            weights[i] = weight;
            total += weight;
        }

        int roll = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.ArchetypePick, seed, (long)faction, 100),
            0,
            total);
        for (int i = 0; i < definitions.Count; i++)
        {
            if (roll < weights[i])
            {
                return definitions[i].Archetype;
            }

            roll -= weights[i];
        }

        return ReligionArchetype.Monotheism;
    }

    private static List<DeityDef> BuildDeities(
        ulong root,
        ulong seed,
        ReligionArchetypeDefinition definition,
        int? requestedCount)
    {
        int min = Math.Max(0, definition.DeityMin);
        int max = Math.Max(min, definition.DeityMax);
        int count = requestedCount ?? (min == max
            ? min
            : ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.DeityPick, seed, 0L, 0), min, max + 1));
        count = Math.Clamp(count, 0, ReligionLimits.MaxDeities);

        var deities = new List<DeityDef>(count);
        var usedNames = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < count; i++)
        {
            DeityDomain domain = definition.Domains[ReligionSeeds.Range(
                ReligionSeeds.For(root, ReligionSeedPurpose.DeityPick, seed, i, 0),
                0,
                definition.Domains.Count)];
            DeityKind kind = definition.DeityKinds[ReligionSeeds.Range(
                ReligionSeeds.For(root, ReligionSeedPurpose.DeityPick, seed, i, 1),
                0,
                definition.DeityKinds.Count)];

            string name = ReligionNameGenerator.GenerateDeityName(root, seed, i);
            int attempt = 0;
            while (!usedNames.Add(name) && attempt < 32)
            {
                attempt++;
                name = ReligionNameGenerator.GenerateDeityName(root, seed, i, attempt);
            }

            var deity = new DeityDef
            {
                Id = string.Create(CultureInfo.InvariantCulture, $"deity-{i}"),
                Name = name,
                Epithet = ReligionNameGenerator.GenerateDeityEpithet(root, seed, i, domain),
                Kind = kind,
                Sanctity = 200 + ReligionSeeds.Range(
                    ReligionSeeds.For(root, ReligionSeedPurpose.Sanctity, seed, i, 0),
                    0,
                    700),
            };
            deity.Domains.Add(domain);
            int extra = ReligionSeeds.Range(
                ReligionSeeds.For(root, ReligionSeedPurpose.DeityPick, seed, i, 2),
                0,
                definition.Domains.Count > 1 ? 2 : 1);
            for (int e = 0; e < extra; e++)
            {
                DeityDomain extraDomain = definition.Domains[ReligionSeeds.Range(
                    ReligionSeeds.For(root, ReligionSeedPurpose.DeityPick, seed, i, 10 + e),
                    0,
                    definition.Domains.Count)];
                if (!deity.Domains.Contains(extraDomain))
                {
                    deity.Domains.Add(extraDomain);
                }
            }

            deities.Add(deity);
        }

        for (int i = 0; i < deities.Count; i++)
        {
            for (int j = 0; j < deities.Count; j++)
            {
                if (i == j)
                {
                    continue;
                }

                deities[i].Relations.Add(BuildDeityRelation(root, seed, deities[i], deities[j], i, j));
            }
        }

        return deities;
    }

    private static DeityRelation BuildDeityRelation(
        ulong root,
        ulong seed,
        DeityDef source,
        DeityDef target,
        int sourceIndex,
        int targetIndex)
    {
        int score = 0;
        bool sharesDomain = false;
        for (int i = 0; i < source.Domains.Count; i++)
        {
            for (int j = 0; j < target.Domains.Count; j++)
            {
                if (source.Domains[i] == target.Domains[j])
                {
                    sharesDomain = true;
                    score += 300;
                }
            }
        }

        if (IsOpposed(source.Domains, target.Domains, DeityDomain.Creation, DeityDomain.Void))
        {
            score -= 500;
        }

        if (IsOpposed(source.Domains, target.Domains, DeityDomain.War, DeityDomain.Healing))
        {
            score -= 300;
        }

        if (IsOpposed(source.Domains, target.Domains, DeityDomain.Death, DeityDomain.Healing))
        {
            score -= 200;
        }

        score += ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.DeityRelation, seed, sourceIndex, targetIndex),
            -80,
            81);

        ReligionRelationKind kind = ReligionRelationsRules.KindFromScore(score);
        string reason = sharesDomain
            ? string.Create(CultureInfo.InvariantCulture, $"общая сфера: {source.Domains[0]}")
            : kind switch
            {
                ReligionRelationKind.Allied => "общий замысел",
                ReligionRelationKind.Friendly => "давнее перемирие",
                ReligionRelationKind.Cold => "спор о порядке",
                ReligionRelationKind.Hostile => "противоположные сферы",
                ReligionRelationKind.Anathema => "непримиримая вражда",
                _ => "нейтральное сосуществование",
            };
        return new DeityRelation(targetIndex, kind, reason);
    }

    private static bool IsOpposed(List<DeityDomain> first, List<DeityDomain> second, DeityDomain a, DeityDomain b)
        => (first.Contains(a) && second.Contains(b)) || (first.Contains(b) && second.Contains(a));

    private static List<DogmaDef> BuildDogmas(
        ulong root,
        ulong seed,
        ReligionArchetypeDefinition definition,
        int purity)
    {
        int min = Math.Min(2, definition.Dogmas.Count);
        int max = Math.Min(ReligionLimits.MaxDogmas, definition.Dogmas.Count);
        int count = min == max
            ? min
            : ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.DogmaPick, seed, 0L, 0), min, max + 1);
        int[] texts = ReligionSeeds.Select(root, ReligionSeedPurpose.DogmaPick, seed, definition.Dogmas.Count, count);
        int[] titles = ReligionSeeds.Select(root, ReligionSeedPurpose.DogmaPick, seed ^ 0xD06AUL, ReligionCatalog.DogmaTitles.Count, count);

        var dogmas = new List<DogmaDef>(count);
        for (int i = 0; i < texts.Length; i++)
        {
            dogmas.Add(new DogmaDef
            {
                Id = string.Create(CultureInfo.InvariantCulture, $"dogma-{i}"),
                Title = ReligionCatalog.DogmaTitles[titles[i]],
                Text = definition.Dogmas[texts[i]],
                Severity = Math.Clamp(
                    purity - 200 + ReligionSeeds.Range(
                        ReligionSeeds.For(root, ReligionSeedPurpose.DogmaPick, seed, i, 7),
                        0,
                        400),
                    0,
                    1000),
            });
        }

        return dogmas;
    }

    private static List<string> BuildValues(ulong root, ulong seed)
    {
        int count = ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.ValuePick, seed, 0L, 0), 2, 5);
        int[] picks = ReligionSeeds.Select(root, ReligionSeedPurpose.ValuePick, seed, ReligionCatalog.Values.Count, count);
        var values = new List<string>(picks.Length);
        for (int i = 0; i < picks.Length; i++)
        {
            values.Add(ReligionCatalog.Values[picks[i]]);
        }

        return values;
    }

    private static List<string> BuildTaboos(ulong root, ulong seed)
    {
        int count = ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.TabooPick, seed, 0L, 0), 2, 4);
        int[] picks = ReligionSeeds.Select(root, ReligionSeedPurpose.TabooPick, seed, ReligionCatalog.Taboos.Count, count);
        var taboos = new List<string>(picks.Length);
        for (int i = 0; i < picks.Length; i++)
        {
            taboos.Add(ReligionCatalog.Taboos[picks[i]]);
        }

        return taboos;
    }

    private static List<HolidayDef> BuildHolidays(ulong root, ulong seed, ReligionArchetypeDefinition definition)
    {
        int min = Math.Min(2, definition.HolidayKinds.Count);
        int max = Math.Min(ReligionLimits.MaxHolidays, definition.HolidayKinds.Count);
        int count = min == max
            ? min
            : ReligionSeeds.Range(ReligionSeeds.For(root, ReligionSeedPurpose.HolidayPick, seed, 0L, 0), min, max + 1);
        int[] kinds = ReligionSeeds.Select(root, ReligionSeedPurpose.HolidayPick, seed, definition.HolidayKinds.Count, count);

        var holidays = new List<HolidayDef>(count);
        var usedDays = new HashSet<int>();
        for (int i = 0; i < kinds.Length; i++)
        {
            HolidayKind kind = definition.HolidayKinds[kinds[i]];
            IReadOnlyList<string> names = ReligionCatalog.HolidayNames(kind);
            int nameIndex = ReligionSeeds.Range(
                ReligionSeeds.For(root, ReligionSeedPurpose.HolidayPick, seed, i, 1),
                0,
                names.Count);
            int day = ReligionSeeds.Range(
                ReligionSeeds.For(root, ReligionSeedPurpose.HolidayPick, seed, i, 2),
                0,
                ReligionLimits.DaysPerYear);
            int guard = 0;
            while (!usedDays.Add(day) && guard < ReligionLimits.DaysPerYear)
            {
                day = (day + 1) % ReligionLimits.DaysPerYear;
                guard++;
            }

            int duration = kind == HolidayKind.HighHolyDay
                ? 2
                : 1 + ReligionSeeds.Range(
                    ReligionSeeds.For(root, ReligionSeedPurpose.HolidayPick, seed, i, 3),
                    0,
                    2);
            holidays.Add(new HolidayDef
            {
                Id = string.Create(CultureInfo.InvariantCulture, $"holiday-{i}"),
                Name = names[nameIndex],
                Kind = kind,
                DayOfYear = day,
                DurationDays = duration,
                Description = ReligionCatalog.HolidayDescription(kind),
            });
        }

        return holidays;
    }

    private static List<RitualDef> BuildRituals(
        ulong root,
        ulong seed,
        ReligionArchetypeDefinition definition,
        ReligionDef religion)
    {
        int count = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.RitualPick, seed, 0L, 0),
            MinRitualCount,
            MaxRitualCount + 1);
        int[] picks = ReligionSeeds.Select(
            root,
            ReligionSeedPurpose.RitualPick,
            seed,
            ReligionCatalog.RitualTemplates.Count,
            count);

        var rituals = new List<RitualDef>(count);
        bool hasPrayer = false;
        for (int i = 0; i < picks.Length; i++)
        {
            RitualTemplate template = ReligionCatalog.RitualTemplates[picks[i]];
            if (template.Kind == RitualKind.Prayer)
            {
                hasPrayer = true;
            }

            rituals.Add(BuildRitual(root, seed, template, religion, i));
        }

        if (!hasPrayer && rituals.Count > 0)
        {
            rituals[rituals.Count - 1] = BuildRitual(
                root,
                seed,
                ReligionCatalog.GetRitualTemplate(RitualKind.Prayer),
                religion,
                rituals.Count - 1);
        }

        return rituals;
    }

    private static RitualDef BuildRitual(
        ulong root,
        ulong seed,
        RitualTemplate template,
        ReligionDef religion,
        int index)
    {
        int pietyBias = (religion.Purity - 500) / 4;
        int sanctityBias = (religion.Purity - 500) / 10;
        var ritual = new RitualDef
        {
            Id = string.Create(CultureInfo.InvariantCulture, $"ritual-{(int)template.Kind}"),
            Kind = template.Kind,
            Name = template.Name,
            Description = template.Description,
            MinPiety = Math.Clamp(template.MinPiety + pietyBias, 0, 1000),
            MinParticipants = template.MinParticipants,
            MinGoods = template.MinGoods,
            MinCredits = template.MinCredits * (1000 + religion.TithePermille) / 1000,
            MinSanctity = template.MinSanctity > 0
                ? Math.Clamp(template.MinSanctity + sanctityBias, 0, 1000)
                : 0,
            NeedsTemple = template.NeedsTemple,
            NeedsHoliday = template.NeedsHoliday,
            CooldownDays = template.CooldownDays,
        };

        for (int i = 0; i < template.Effects.Count; i++)
        {
            RitualEffect effect = template.Effects[i];
            int amount = effect.Amount;
            if (effect.Kind == RitualEffectKind.Piety)
            {
                amount += (religion.Mysticism - 500) / 10;
            }

            ritual.Effects.Add(new RitualEffect(effect.Kind, amount));
        }

        ritual.Normalize(index);
        return ritual;
    }

    private static int Axis(ulong root, ulong seed, int baseValue, int index)
        => Math.Clamp(
            baseValue + ReligionSeeds.Range(
                ReligionSeeds.For(root, ReligionSeedPurpose.AxisPick, seed, 0L, index),
                -AxisVariance,
                AxisVariance + 1),
            0,
            1000);

    private static int RaceBonus(int raceIndex, ReligionArchetype archetype)
    {
        int count = ReligionCatalog.ArchetypeDefinitions.Count;
        int primary = ((raceIndex % count) + count) % count;
        int secondary = (primary + 1) % count;
        int index = (int)archetype;
        if (index == primary)
        {
            return 160;
        }

        return index == secondary ? 60 : 0;
    }

    private static string ProceduralRaceName(ulong root, int raceIndex)
    {
        string[] stems = { "Арк", "Вел", "Нок", "Тар", "Сир", "Мор", "Ксал", "Лум" };
        string[] tails = { "ани", "иты", "ори", "ейцы", "улы", "архи", "ины", "ары" };
        int stem = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.NamePick, (ulong)(uint)raceIndex, 0L, 77),
            0,
            stems.Length);
        int tail = ReligionSeeds.Range(
            ReligionSeeds.For(root, ReligionSeedPurpose.NamePick, (ulong)(uint)raceIndex, 0L, 78),
            0,
            tails.Length);
        return string.Create(CultureInfo.InvariantCulture, $"{stems[stem]}{tails[tail]}");
    }

    private static ulong NonZero(ulong value) => value == 0UL ? 1UL : value;
}
