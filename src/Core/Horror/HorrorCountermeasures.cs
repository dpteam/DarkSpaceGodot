using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Horror;

/// <summary>Описание контрмеры против хоррорных рас.</summary>
public sealed class HorrorCountermeasureDefinition
{
    /// <summary>Уникальный ASCII-слаг контрмеры.</summary>
    public required string Id { get; init; }

    /// <summary>Название для журнала и UI.</summary>
    public required string Name { get; init; }

    /// <summary>Вид контрмеры.</summary>
    public required HorrorCountermeasureKind Kind { get; init; }

    /// <summary>Базовая эффективность 0..1000 до поправки на реакцию расы.</summary>
    public int BaseEffectivenessPermille { get; init; }

    /// <summary>Риск применения (шум, свет, расход) 0..1000.</summary>
    public int RiskPermille { get; init; }

    /// <summary>Лорное описание и инструкция.</summary>
    public required string Text { get; init; }
}

/// <summary>
/// Каталог контрмер: свет, огонь, шум, запах, крест, реликвии, оружие, переводчик, укрытие и ритуал.
/// </summary>
/// <remarks>
/// Эффективность зависит от реакции конкретной расы: отогнанные и испуганные уязвимы,
/// привлечённые и яростные — нет. Одинаковый вход всегда даёт одинаковую оценку.
/// </remarks>
public static class HorrorCountermeasureCatalog
{
    private static readonly HorrorCountermeasureDefinition[] Definitions =
    {
        new()
        {
            Id = "floodlight",
            Name = "Прожектор",
            Kind = HorrorCountermeasureKind.Light,
            BaseEffectivenessPermille = 700,
            RiskPermille = 200,
            Text = "Яркий свет держит большинство тварей на дистанции, но показывает им, где ты стоишь.",
        },
        new()
        {
            Id = "incinerator",
            Name = "Огнемёт и термит",
            Kind = HorrorCountermeasureKind.Fire,
            BaseEffectivenessPermille = 850,
            RiskPermille = 400,
            Text = "Огонь уничтожает гнёзда и стаи. Плохо сочетается с герметичным кораблём и с тобой.",
        },
        new()
        {
            Id = "decoy_siren",
            Name = "Шумовая приманка",
            Kind = HorrorCountermeasureKind.Noise,
            BaseEffectivenessPermille = 650,
            RiskPermille = 250,
            Text = "Сирена уводит слухачей в сторону — если не догадаются, откуда она звучит.",
        },
        new()
        {
            Id = "scent_mask",
            Name = "Маскировка запаха",
            Kind = HorrorCountermeasureKind.Scent,
            BaseEffectivenessPermille = 600,
            RiskPermille = 100,
            Text = "Смесь перца и машинного масла сбивает след. Пахнешь отвратительно, зато живым.",
        },
        new()
        {
            Id = "order_seal",
            Name = "Печать Ордена",
            Kind = HorrorCountermeasureKind.Cross,
            BaseEffectivenessPermille = 600,
            RiskPermille = 150,
            Text = "Знак Ордена Хранителей успокаивает не всех. Некоторых он, наоборот, бесит.",
        },
        new()
        {
            Id = "relic_dust",
            Name = "Реликвия «Пыль Прихода»",
            Kind = HorrorCountermeasureKind.Relic,
            BaseEffectivenessPermille = 800,
            RiskPermille = 300,
            Text = "Настоящая реликвия болезненна для большинства тварей. Сектанты утверждают, что знают почему.",
        },
        new()
        {
            Id = "kinetic_rifle",
            Name = "Кинетическая винтовка",
            Kind = HorrorCountermeasureKind.Weapon,
            BaseEffectivenessPermille = 500,
            RiskPermille = 600,
            Text = "Пули работают по стае и паразитам. По остальным — только злят и выдают твою позицию.",
        },
        new()
        {
            Id = "voice_parser",
            Name = "Переводчик речи",
            Kind = HorrorCountermeasureKind.Translator,
            BaseEffectivenessPermille = 600,
            RiskPermille = 200,
            Text = "Разбирает шёпот на слова. Иногда лучше было не слышать, что именно они повторяют.",
        },
        new()
        {
            Id = "sealed_cover",
            Name = "Герметичное укрытие",
            Kind = HorrorCountermeasureKind.Cover,
            BaseEffectivenessPermille = 500,
            RiskPermille = 100,
            Text = "Тишина и закрытая дверь. Не поможет, если оно уже внутри или умеет ждать.",
        },
        new()
        {
            Id = "silence_rite",
            Name = "Обряд тишины",
            Kind = HorrorCountermeasureKind.Ritual,
            BaseEffectivenessPermille = 700,
            RiskPermille = 350,
            Text = "Сектантский обряд против «лишних голосов». Сектантам он тоже не всегда помогал.",
        },
    };

    private static readonly Dictionary<string, HorrorCountermeasureDefinition> ById = BuildIndex();

    /// <summary>Все контрмеры в фиксированном порядке.</summary>
    public static IReadOnlyList<HorrorCountermeasureDefinition> All { get; } = Array.AsReadOnly(Definitions);

    /// <summary>Число контрмер в каталоге.</summary>
    public static int Count => Definitions.Length;

    /// <summary>Возвращает контрмеру по слагу или <see langword="null"/>.</summary>
    /// <param name="id">ASCII-слаг.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static HorrorCountermeasureDefinition? FindById(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ById.TryGetValue(id, out HorrorCountermeasureDefinition? definition) ? definition : null;
    }

    /// <summary>Возвращает контрмеру по слагу или бросает исключение.</summary>
    /// <param name="id">ASCII-слаг.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если контрмера не найдена.</exception>
    public static HorrorCountermeasureDefinition GetById(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (ById.TryGetValue(id, out HorrorCountermeasureDefinition? definition))
        {
            return definition;
        }

        throw new KeyNotFoundException($"Неизвестная контрмера: {id}.");
    }

    /// <summary>
    /// Оценивает эффективность вида контрмеры против расы, 0..1000.
    /// </summary>
    /// <param name="race">Раса.</param>
    /// <param name="kind">Вид контрмеры.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="race"/> равен <see langword="null"/>.</exception>
    public static int EffectivenessAgainst(HorrorRaceDefinition race, HorrorCountermeasureKind kind)
    {
        ArgumentNullException.ThrowIfNull(race);
        int baseValue = BaseFor(kind);
        if (baseValue == 0)
        {
            return 0;
        }

        return kind switch
        {
            HorrorCountermeasureKind.Weapon => WeaponEffectiveness(race, baseValue),
            HorrorCountermeasureKind.Translator => TranslatorEffectiveness(race, baseValue),
            HorrorCountermeasureKind.Ritual => RitualEffectiveness(race, baseValue),
            _ => StimulusEffectiveness(race, kind, baseValue),
        };
    }

    /// <summary>
    /// Возвращает лучшую контрмеру против расы (при равенстве — первую по порядку каталога).
    /// </summary>
    /// <param name="race">Раса.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="race"/> равен <see langword="null"/>.</exception>
    public static HorrorCountermeasureDefinition BestAgainst(HorrorRaceDefinition race)
    {
        ArgumentNullException.ThrowIfNull(race);
        HorrorCountermeasureDefinition best = Definitions[0];
        int bestValue = -1;
        for (int i = 0; i < Definitions.Length; i++)
        {
            int value = EffectivenessAgainst(race, Definitions[i].Kind);
            if (value > bestValue)
            {
                bestValue = value;
                best = Definitions[i];
            }
        }

        return best;
    }

    /// <summary>Проверяет каталог контрмер на полноту и корректные диапазоны.</summary>
    /// <param name="error">Описание первой проблемы или <see langword="null"/>.</param>
    public static bool Validate(out string? error)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var kinds = new HashSet<HorrorCountermeasureKind>();
        for (int i = 0; i < Definitions.Length; i++)
        {
            HorrorCountermeasureDefinition definition = Definitions[i];
            if (string.IsNullOrWhiteSpace(definition.Id) || !IsSlug(definition.Id) || !ids.Add(definition.Id))
            {
                error = $"Некорректный или повторный id контрмеры: «{definition.Id}».";
                return false;
            }

            if (!Enum.IsDefined(typeof(HorrorCountermeasureKind), definition.Kind) || !kinds.Add(definition.Kind))
            {
                error = $"Повторный или неизвестный вид контрмеры: {definition.Id}.";
                return false;
            }

            if (definition.BaseEffectivenessPermille is < 0 or > 1000
                || definition.RiskPermille is < 0 or > 1000)
            {
                error = $"Эффективность/риск контрмеры вне 0..1000: {definition.Id}.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(definition.Name) || string.IsNullOrWhiteSpace(definition.Text))
            {
                error = $"Пустое описание контрмеры: {definition.Id}.";
                return false;
            }
        }

        for (int kind = 0; kind <= (int)HorrorCountermeasureKind.Ritual; kind++)
        {
            if (!kinds.Contains((HorrorCountermeasureKind)kind))
            {
                error = $"В каталоге нет контрмеры вида: {(HorrorCountermeasureKind)kind}.";
                return false;
            }
        }

        error = null;
        return true;
    }

    private static int BaseFor(HorrorCountermeasureKind kind) => kind switch
    {
        HorrorCountermeasureKind.Light => 700,
        HorrorCountermeasureKind.Fire => 850,
        HorrorCountermeasureKind.Noise => 650,
        HorrorCountermeasureKind.Scent => 600,
        HorrorCountermeasureKind.Cross => 600,
        HorrorCountermeasureKind.Relic => 800,
        HorrorCountermeasureKind.Weapon => 500,
        HorrorCountermeasureKind.Translator => 600,
        HorrorCountermeasureKind.Cover => 500,
        HorrorCountermeasureKind.Ritual => 700,
        _ => 0,
    };

    private static int WeaponEffectiveness(HorrorRaceDefinition race, int baseValue)
    {
        bool softTarget = race.HasTrait(HorrorTraits.Swarm) || race.HasTrait(HorrorTraits.Parasite);
        return Math.Clamp(softTarget ? baseValue + 200 : baseValue - 150, 0, 1000);
    }

    private static int TranslatorEffectiveness(HorrorRaceDefinition race, int baseValue)
    {
        bool speaks = race.HasTrait(HorrorTraits.Whispers) || race.HasTrait(HorrorTraits.Mimicry)
            || race.HasTrait(HorrorTraits.CopiesVoices);
        return speaks ? Math.Clamp(baseValue + 300, 0, 1000) : Math.Clamp(baseValue / 6, 0, 1000);
    }

    private static int RitualEffectiveness(HorrorRaceDefinition race, int baseValue)
    {
        bool ritualistic = race.HasTrait(HorrorTraits.CannibalCult) || race.Kind == HorrorRaceKind.HollowSaint
            || race.HasTrait(HorrorTraits.RelicFearing);
        return ritualistic ? Math.Clamp(baseValue + 100, 0, 1000) : Math.Clamp(baseValue / 4, 0, 1000);
    }

    private static int StimulusEffectiveness(HorrorRaceDefinition race, HorrorCountermeasureKind kind, int baseValue)
    {
        HorrorStimulus stimulus = kind switch
        {
            HorrorCountermeasureKind.Light => HorrorStimulus.Light,
            HorrorCountermeasureKind.Fire => HorrorStimulus.Fire,
            HorrorCountermeasureKind.Noise => HorrorStimulus.Noise,
            HorrorCountermeasureKind.Scent => HorrorStimulus.Scent,
            HorrorCountermeasureKind.Cross => HorrorStimulus.Cross,
            HorrorCountermeasureKind.Relic => HorrorStimulus.Relic,
            HorrorCountermeasureKind.Cover => HorrorStimulus.Cover,
            _ => HorrorStimulus.Light,
        };

        HorrorReaction reaction = race.ReactionFor(stimulus);
        int strength = race.ReactionStrengthPermille(stimulus);
        long value = reaction switch
        {
            HorrorReaction.Repelled => (long)baseValue * strength / 1000L,
            HorrorReaction.Terrified => (long)baseValue * Math.Min(1000, strength + 200) / 1000L,
            HorrorReaction.Enraged => baseValue / 4L,
            HorrorReaction.Attracted => baseValue / 10L,
            HorrorReaction.Neutral => baseValue / 2L,
            HorrorReaction.Ignored => 0L,
            _ => 0L,
        };

        return (int)Math.Clamp(value, 0, 1000);
    }

    private static bool IsSlug(string value)
    {
        if (value.Length is < 1 or > 64)
        {
            return false;
        }

        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_';
            if (!ok)
            {
                return false;
            }
        }

        return true;
    }

    private static Dictionary<string, HorrorCountermeasureDefinition> BuildIndex()
    {
        var index = new Dictionary<string, HorrorCountermeasureDefinition>(Definitions.Length, StringComparer.Ordinal);
        for (int i = 0; i < Definitions.Length; i++)
        {
            index[Definitions[i].Id] = Definitions[i];
        }

        return index;
    }
}