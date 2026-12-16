using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Alchemy;

/// <summary>
/// Детерминированный генератор процедурных алхимических ресурсов («рецепторный сценарий»).
/// </summary>
/// <remarks>
/// <para>
/// Ресурс зависит только от <c>(worldSeed, seed)</c>, каталогов и <see cref="AlchemyGenerationOptions"/>.
/// Внутри создаётся <see cref="DeterministicRandom"/> от производного сида, поэтому результат
/// воспроизводим бит-в-бит на любой платформе. Системный ГПСЧ, часы и строковые хеши .NET
/// не используются, культура не влияет на результат.
/// </para>
/// <para>
/// Алгоритм: число стихий (2/3) → взвешенный выбор стихий по происхождению и биому → школа →
/// редкость → форма → сочетание первых двух стихий → имя → эффекты → потенция/чистота/стабильность →
/// ценность и описание. Порядок бросков фиксирован и не зависит от ветвлений; изменение порядка
/// требует повышения <see cref="AlchemySeeds.RulesetVersion"/>.
/// </para>
/// </remarks>
public static class ProceduralResourceGenerator
{
    /// <summary>Вероятность трёх стихий вместо двух (35 %).</summary>
    public const double ThreeElementChance = 0.35;

    /// <summary>Порог сродства, выше которого возможен сдвиг редкости вверх.</summary>
    public const double AffinityRarityThreshold = 0.80;

    /// <summary>Вероятность сдвига редкости при высоком сродстве.</summary>
    public const double AffinityRarityChance = 0.35;

    private const int BaseElementWeight = 1;
    private const int PreferredElementWeight = 3;
    private const int BiomeElementWeight = 4;
    private const int PreferredSchoolWeight = 3;
    private const int BaseSchoolWeight = 1;
    private const double CommonElementWeightBlend = 0.5;
    private const double SecondaryElementWeightBlend = 0.3;
    private const double TertiaryElementWeightBlend = 0.2;
    private const double ResultDensityBlend = 0.25;

    private static readonly string[][] Descriptions =
    [
        [
            "«{0}» — сплав, который помнит, чем был до опыта. Стихия {1} в нём ещё спорит с остальными.",
            "«{0}» получается партиями: стихия {1} не любит повторяться, зато любит сюрпризы.",
            "«{0}» пахнет горячим металлом и хранит отпечаток {1} — иногда в буквальном смысле.",
        ],
        [
            "«{0}» — выжимка из сложного состава: {1}, освобождённая от лишних слоёв.",
            "«{0}» после редукции стало проще, чем сырьё, и заметно честнее.",
            "«{0}» оставляет на фильтрах налёт, а на счетах — строку расходов.",
        ],
        [
            "«{0}» чище большинства образцов в лаборатории: {1} не терпит примесей.",
            "«{0}» светится ровно настолько, чтобы его заметили и захотели купить.",
            "«{0}» прошло очистку; осадок ушёл в отчёт, ресурс — в контейнер.",
        ],
        [
            "«{0}» — то, что осталось от сложного состава после распада. {1} в осадке не виновата.",
            "«{0}» разлагается медленно и с достоинством, оставляя едкие следы.",
            "«{0}» нестабильно: храните отдельно от еды, экипажа и надежд.",
        ],
        [
            "«{0}» выросло из соединения стихий: {1} дала форму, остальные — характер.",
            "«{0}» — продукт синтеза, который лучше не пробовать без фильтра.",
            "«{0}» держит состав так же крепко, как экипаж держится за премию.",
        ],
        [
            "«{0}» отзывается эхом на свет и на плохие решения. Стихия {1} где-то рядом.",
            "«{0}» резонирует с {1}: приборы врут, но красиво.",
            "«{0}» хранит время в виде бликов; не спрашивайте, сколько именно.",
        ],
    ];

    /// <summary>
    /// Генерирует процедурный ресурс по мировому сиду и сиду находки.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="seed">Сид находки/узла (например, номер ресурса на планете).</param>
    /// <param name="options">Параметры происхождения; <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="ArgumentOutOfRangeException">Параметры генерации некорректны.</exception>
    public static ProceduralResource Generate(
        ulong worldSeed,
        ulong seed,
        AlchemyGenerationOptions? options = null)
    {
        AlchemyGenerationOptions effective = options ?? AlchemyGenerationOptions.Default;
        effective.Validate();

        ulong root = AlchemySeeds.Root(worldSeed);
        ulong instanceSeed = AlchemySeeds.For(
            root,
            AlchemyDomain.Resource,
            seed,
            AlchemySeeds.PurposeResourceInstance,
            0);
        var random = new DeterministicRandom(instanceSeed);
        AlchemyOriginProfile profile = AlchemyResourceCatalog.GetProfile(effective.Origin);

        int elementCount = effective.ElementCount == 0
            ? (random.NextDouble() < ThreeElementChance ? 3 : 2)
            : effective.ElementCount;
        AlchemyElement[] elements = PickElements(random, profile, effective.Biome, elementCount);

        AlchemySchool school = PickSchool(random, profile);
        if (effective.ForcedSchool is { } forcedSchool)
        {
            school = forcedSchool;
        }

        int rarityRoll = random.NextInt(0, AlchemyResourceCatalog.RarityWeightTotal);
        AlchemyRarity rarity = AlchemyResourceCatalog.PickRarity(profile, rarityRoll);
        if (effective.ForcedRarity is { } forcedRarity)
        {
            rarity = forcedRarity;
        }

        AlchemyForm form = PickForm(random, school);
        ElementCombination? combination = ElementCatalog.GetCombination(elements[0], elements[1]);
        AlchemyElement resultElement = combination?.Result ?? elements[0];
        double affinity = combination?.Affinity01 ?? 0.5;

        // Сдвиг редкости: бросок выполняется всегда, чтобы сид не зависел от ветвления.
        double affinityShiftRoll = random.NextDouble();
        if (affinity >= AffinityRarityThreshold && affinityShiftRoll < AffinityRarityChance)
        {
            rarity = AlchemyResourceCatalog.ShiftRarity(rarity, 1);
        }

        ulong id = AlchemySeeds.For(
            root,
            AlchemyDomain.Resource,
            seed,
            AlchemySeeds.PurposeResourceIdentity,
            0);
        ulong nameSeed = AlchemySeeds.For(
            root,
            AlchemyDomain.Naming,
            seed,
            AlchemySeeds.PurposeResourceName,
            0);
        string name = AlchemyNameGenerator.Generate(nameSeed, elements[0], elements[1], form);

        AlchemyEffect[] effects = BuildEffects(random, school, resultElement, rarity);
        ElementTag tags = BuildTags(elements, school, effects);

        double potencyRoll = random.NextDouble();
        double purityRoll = random.NextDouble();
        double stabilityRoll = random.NextDouble();
        double valueJitter = random.NextDouble();

        double elementPurity = AverageElementPurity(elements);
        double purity = Math.Round(
            AlchemyLimits.Clamp01(elementPurity + SchoolPurityBonus(school) + ((purityRoll - 0.5) * 0.10)),
            3);
        double potency = Math.Round(
            AlchemyLimits.Clamp01(
                (affinity * 0.50)
                + (ElementCatalog.Get(resultElement).Energy01 * 0.20)
                + (potencyRoll * 0.30)),
            3);
        double instability = SumEffect(effects, AlchemyEffectKind.Instability);
        bool timeOrVoid = elements[0] is AlchemyElement.Time or AlchemyElement.Void
            || elements[1] is AlchemyElement.Time or AlchemyElement.Void;
        double stability = Math.Round(
            AlchemyLimits.Clamp01(
                0.80 + (stabilityRoll * 0.15) - (instability * 0.40) - (timeOrVoid ? 0.10 : 0.0)),
            3);

        double density = BlendDensity(elements, resultElement);
        double value = Math.Round(
            AlchemyLimits.ClampValue(
                AlchemyResourceCatalog.BaseValue(rarity)
                * profile.ValueMultiplier
                * (0.60 + (0.70 * potency))
                * (0.85 + (0.30 * valueJitter))),
            1);
        double unitWeight = Math.Round(
            Math.Clamp(
                density * 0.0005,
                AlchemyLimits.MinUnitWeightKg,
                AlchemyLimits.MaxUnitWeightKg),
            2);

        string resultName = ElementCatalog.Get(resultElement).DisplayName;
        string description = BuildDescription(random, school, name, resultName);
        string slug = CreateSlug(elements, id);
        string originDetail = BuildOriginDetail(profile, effective.Biome);

        return new ProceduralResource
        {
            Id = id,
            Seed = seed,
            Name = name,
            Slug = slug,
            Elements = elements,
            ResultElement = resultElement,
            School = school,
            Rarity = rarity,
            Form = form,
            Tags = tags,
            Effects = effects,
            UnitValue = value,
            DensityKgPerM3 = density,
            Stability01 = stability,
            Potency01 = potency,
            Purity01 = purity,
            HexColor = BlendColor(elements, resultElement),
            Origin = effective.Origin,
            Biome = effective.Biome,
            OriginDetail = originDetail,
            CompatibleItemId = AlchemyResourceCatalog.ElementItemId(resultElement),
            InventoryKind = InventoryItemKind.Resource,
            UnitWeightKg = unitWeight,
            StackLimit = AlchemyLimits.DefaultStack,
            Description = description,
        };
    }

    /// <summary>
    /// Генерирует серию ресурсов с сидами <c>0..count−1</c> для указанного происхождения.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="origin">Происхождение.</param>
    /// <param name="biome">Биом или <see langword="null"/>.</param>
    /// <param name="count">Число ресурсов (0..1024).</param>
    /// <exception cref="ArgumentOutOfRangeException">Число ресурсов вне диапазона.</exception>
    public static IReadOnlyList<ProceduralResource> GenerateBatch(
        ulong worldSeed,
        AlchemyOrigin origin,
        PlanetType? biome,
        int count)
    {
        if (count < 0 || count > 1_024)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "Число ресурсов должно быть 0..1024.");
        }

        var options = new AlchemyGenerationOptions { Origin = origin, Biome = biome };
        var result = new List<ProceduralResource>(count);
        for (int i = 0; i < count; i++)
        {
            result.Add(Generate(worldSeed, (ulong)(uint)i, options));
        }

        return result;
    }

    private static AlchemyElement[] PickElements(
        DeterministicRandom random,
        AlchemyOriginProfile profile,
        PlanetType? biome,
        int count)
    {
        var chosen = new List<AlchemyElement>(count);
        IReadOnlyList<AlchemyElement> biomeElements = biome is { } biomeType
            ? AlchemyResourceCatalog.BiomeElements(biomeType)
            : Array.Empty<AlchemyElement>();

        for (int slot = 0; slot < count; slot++)
        {
            int totalWeight = 0;
            for (int i = 0; i < ElementCatalog.ElementCount; i++)
            {
                var element = (AlchemyElement)i;
                if (!chosen.Contains(element))
                {
                    totalWeight += ElementWeight(profile, biomeElements, element);
                }
            }

            int roll = random.NextInt(0, totalWeight);
            for (int i = 0; i < ElementCatalog.ElementCount; i++)
            {
                var element = (AlchemyElement)i;
                if (chosen.Contains(element))
                {
                    continue;
                }

                roll -= ElementWeight(profile, biomeElements, element);
                if (roll < 0)
                {
                    chosen.Add(element);
                    break;
                }
            }
        }

        return chosen.ToArray();
    }

    private static int ElementWeight(
        AlchemyOriginProfile profile,
        IReadOnlyList<AlchemyElement> biomeElements,
        AlchemyElement element)
    {
        int weight = BaseElementWeight;
        for (int i = 0; i < profile.PreferredElements.Length; i++)
        {
            if (profile.PreferredElements[i] == element)
            {
                weight += PreferredElementWeight;
                break;
            }
        }

        for (int i = 0; i < biomeElements.Count; i++)
        {
            if (biomeElements[i] == element)
            {
                weight += BiomeElementWeight;
                break;
            }
        }

        return weight;
    }

    private static AlchemySchool PickSchool(DeterministicRandom random, AlchemyOriginProfile profile)
    {
        int totalWeight = 0;
        for (int i = 0; i < 6; i++)
        {
            totalWeight += SchoolWeight(profile, (AlchemySchool)i);
        }

        int roll = random.NextInt(0, totalWeight);
        for (int i = 0; i < 6; i++)
        {
            var school = (AlchemySchool)i;
            roll -= SchoolWeight(profile, school);
            if (roll < 0)
            {
                return school;
            }
        }

        return AlchemySchool.Synthesis;
    }

    private static int SchoolWeight(AlchemyOriginProfile profile, AlchemySchool school)
    {
        for (int i = 0; i < profile.PreferredSchools.Length; i++)
        {
            if (profile.PreferredSchools[i] == school)
            {
                return PreferredSchoolWeight;
            }
        }

        return BaseSchoolWeight;
    }

    private static AlchemyForm PickForm(DeterministicRandom random, AlchemySchool school)
    {
        IReadOnlyList<AlchemyForm> forms = AlchemyResourceCatalog.FormsForSchool(school);
        return forms[random.NextInt(forms.Count)];
    }

    private static AlchemyEffect[] BuildEffects(
        DeterministicRandom random,
        AlchemySchool school,
        AlchemyElement resultElement,
        AlchemyRarity rarity)
    {
        IReadOnlyList<AlchemyEffectDefinition> pool = AlchemyResourceCatalog.EffectsFor(school, resultElement);
        int count = Math.Min(1 + (int)rarity, Math.Min(AlchemyLimits.MaxEffects, pool.Count));
        var effects = new List<AlchemyEffect>(count);
        var used = new List<AlchemyEffectKind>(count);
        int attempts = 0;
        int maxAttempts = pool.Count * 2;

        while (effects.Count < count && attempts < maxAttempts && pool.Count > 0)
        {
            int index = random.NextInt(pool.Count);
            attempts++;
            AlchemyEffectDefinition definition = pool[index];
            if (used.Contains(definition.Kind))
            {
                continue;
            }

            used.Add(definition.Kind);
            double magnitude = Math.Round(
                random.NextDouble(definition.MinMagnitude01, definition.MaxMagnitude01),
                2);
            effects.Add(new AlchemyEffect(definition.Kind, magnitude, definition.Title));
        }

        if (effects.Count == 0)
        {
            effects.Add(new AlchemyEffect(AlchemyEffectKind.ValueBonus, 0.05, "Повышает цену"));
        }

        return effects.ToArray();
    }

    private static ElementTag BuildTags(
        IReadOnlyList<AlchemyElement> elements,
        AlchemySchool school,
        IReadOnlyList<AlchemyEffect> effects)
    {
        ElementTag tags = ElementTag.None;
        for (int i = 0; i < elements.Count; i++)
        {
            tags |= ElementCatalog.Get(elements[i]).Tags;
        }

        tags |= school switch
        {
            AlchemySchool.Purification => ElementTag.Sacred,
            AlchemySchool.Decomposition => ElementTag.Corrosive,
            AlchemySchool.Resonance => ElementTag.Temporal,
            _ => ElementTag.None,
        };

        for (int i = 0; i < effects.Count; i++)
        {
            tags |= effects[i].Kind switch
            {
                AlchemyEffectKind.Glow => ElementTag.Radiant,
                AlchemyEffectKind.Toxicity => ElementTag.Toxic,
                AlchemyEffectKind.Instability => ElementTag.Volatile,
                AlchemyEffectKind.TimeDilation => ElementTag.Temporal,
                _ => ElementTag.None,
            };
        }

        return tags;
    }

    private static double AverageElementPurity(IReadOnlyList<AlchemyElement> elements)
    {
        double sum = 0.0;
        for (int i = 0; i < elements.Count; i++)
        {
            sum += ElementCatalog.Get(elements[i]).Purity01;
        }

        return sum / elements.Count;
    }

    private static double SchoolPurityBonus(AlchemySchool school) => school switch
    {
        AlchemySchool.Purification => 0.12,
        AlchemySchool.Reduction => 0.05,
        AlchemySchool.Decomposition => -0.05,
        _ => 0.0,
    };

    private static double SumEffect(IReadOnlyList<AlchemyEffect> effects, AlchemyEffectKind kind)
    {
        double sum = 0.0;
        for (int i = 0; i < effects.Count; i++)
        {
            if (effects[i].Kind == kind)
            {
                sum += effects[i].Magnitude01;
            }
        }

        return Math.Clamp(sum, 0.0, 1.0);
    }

    private static double BlendDensity(
        IReadOnlyList<AlchemyElement> elements,
        AlchemyElement resultElement)
    {
        double sum = 0.0;
        double weightSum = 0.0;
        for (int i = 0; i < elements.Count; i++)
        {
            double weight = i switch
            {
                0 => CommonElementWeightBlend,
                1 => SecondaryElementWeightBlend,
                _ => TertiaryElementWeightBlend,
            };
            sum += ElementCatalog.Get(elements[i]).DensityKgPerM3 * weight;
            weightSum += weight;
        }

        double blend = weightSum > 0.0 ? sum / weightSum : 0.0;
        double resultDensity = ElementCatalog.Get(resultElement).DensityKgPerM3;
        double density = (blend * (1.0 - ResultDensityBlend)) + (resultDensity * ResultDensityBlend);
        return Math.Round(AlchemyLimits.ClampDensity(density), 3);
    }

    private static string BlendColor(IReadOnlyList<AlchemyElement> elements, AlchemyElement resultElement)
    {
        int red = 0;
        int green = 0;
        int blue = 0;
        double weightSum = 0.0;
        for (int i = 0; i < elements.Count; i++)
        {
            double weight = i switch
            {
                0 => 0.55,
                1 => 0.30,
                _ => 0.15,
            };
            (int r, int g, int b) = ParseHex(ElementCatalog.Get(elements[i]).HexColor);
            red += (int)Math.Round(r * weight);
            green += (int)Math.Round(g * weight);
            blue += (int)Math.Round(b * weight);
            weightSum += weight;
        }

        (int rr, int gg, int bb) = ParseHex(ElementCatalog.Get(resultElement).HexColor);
        red += (int)Math.Round(rr * 0.15);
        green += (int)Math.Round(gg * 0.15);
        blue += (int)Math.Round(bb * 0.15);
        weightSum += 0.15;

        int normalizedRed = Math.Clamp((int)Math.Round(red / weightSum), 0, 255);
        int normalizedGreen = Math.Clamp((int)Math.Round(green / weightSum), 0, 255);
        int normalizedBlue = Math.Clamp((int)Math.Round(blue / weightSum), 0, 255);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"#{normalizedRed:X2}{normalizedGreen:X2}{normalizedBlue:X2}");
    }

    private static (int Red, int Green, int Blue) ParseHex(string hex)
    {
        if (hex.Length != 7 || hex[0] != '#')
        {
            return (255, 255, 255);
        }

        int red = ParseByte(hex, 1);
        int green = ParseByte(hex, 3);
        int blue = ParseByte(hex, 5);
        return (red, green, blue);
    }

    private static int ParseByte(string hex, int offset)
    {
        int high = HexDigit(hex[offset]);
        int low = HexDigit(hex[offset + 1]);
        return high < 0 || low < 0 ? 255 : (high << 4) | low;
    }

    private static int HexDigit(char value) => value switch
    {
        >= '0' and <= '9' => value - '0',
        >= 'A' and <= 'F' => value - 'A' + 10,
        >= 'a' and <= 'f' => value - 'a' + 10,
        _ => -1,
    };

    private static string BuildDescription(
        DeterministicRandom random,
        AlchemySchool school,
        string name,
        string resultElementName)
    {
        string[] templates = Descriptions[Math.Clamp((int)school, 0, Descriptions.Length - 1)];
        string template = templates[random.NextInt(templates.Length)];
        return string.Format(CultureInfo.InvariantCulture, template, name, resultElementName);
    }

    /// <summary>
    /// Строит стабильный машинный идентификатор ресурса из стихий и 64-битного id.
    /// </summary>
    /// <param name="elements">Стихии состава (2–3 штуки).</param>
    /// <param name="id">Идентификатор ресурса.</param>
    /// <exception cref="AlchemyException">Стихий меньше двух или они отсутствуют в каталоге.</exception>
    public static string CreateSlug(IReadOnlyList<AlchemyElement> elements, ulong id)
    {
        ArgumentNullException.ThrowIfNull(elements);
        if (elements.Count < 2)
        {
            throw new AlchemyException(
                AlchemyErrorCode.InvalidInput,
                "Для машинного идентификатора ресурса нужно минимум две стихии.");
        }

        string primary = ElementCatalog.Get(elements[0]).Id;
        string secondary = ElementCatalog.Get(elements[1]).Id;
        string suffix = string.Create(CultureInfo.InvariantCulture, $"{id:x16}");
        if (elements.Count > 2)
        {
            string tertiary = ElementCatalog.Get(elements[2]).Id;
            return string.Create(
                CultureInfo.InvariantCulture,
                $"alchemy-{primary}-{secondary}-{tertiary}-{suffix}");
        }

        return string.Create(CultureInfo.InvariantCulture, $"alchemy-{primary}-{secondary}-{suffix}");
    }

    private static string BuildOriginDetail(AlchemyOriginProfile profile, PlanetType? biome)
    {
        if (biome is { } biomeType)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"{profile.OriginDetail} · {AlchemyResourceCatalog.BiomeDisplayName(biomeType)}");
        }

        return profile.OriginDetail;
    }
}