using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Horror;

/// <summary>Описание награды из каталога хоррора.</summary>
public sealed class HorrorRewardDefinition
{
    /// <summary>Уникальный ASCII-слаг награды.</summary>
    public required string Id { get; init; }

    /// <summary>Название для журнала.</summary>
    public required string Name { get; init; }

    /// <summary>Вид награды.</summary>
    public required HorrorRewardKind Kind { get; init; }

    /// <summary>Условная ценность 0..10000.</summary>
    public int Value { get; init; }

    /// <summary>Вес при детерминированном выборе 1..1000.</summary>
    public int Weight { get; init; } = 100;

    /// <summary>Лорное описание.</summary>
    public required string Text { get; init; }
}

/// <summary>Выданная награда (результат детерминированного броска).</summary>
public sealed class HorrorReward
{
    /// <summary>Создаёт награду.</summary>
    /// <param name="kind">Вид награды.</param>
    /// <param name="id">Слаг награды.</param>
    /// <param name="name">Название.</param>
    /// <param name="value">Ценность.</param>
    /// <param name="text">Лорное описание.</param>
    public HorrorReward(HorrorRewardKind kind, string id, string name, int value, string text)
    {
        Kind = kind;
        Id = id ?? string.Empty;
        Name = name ?? string.Empty;
        Value = Math.Clamp(value, 0, 10000);
        Text = text ?? string.Empty;
    }

    /// <summary>Вид награды.</summary>
    public HorrorRewardKind Kind { get; }

    /// <summary>Слаг награды.</summary>
    public string Id { get; }

    /// <summary>Название.</summary>
    public string Name { get; }

    /// <summary>Ценность.</summary>
    public int Value { get; }

    /// <summary>Лорное описание.</summary>
    public string Text { get; }

    /// <summary>Возвращает культуронезависимое описание награды.</summary>
    public string Describe() => $"{Kind}: {Name} ({Value})";
}

/// <summary>
/// Каталог наград за хоррорные встречи: трофеи, артефакты, данные, репутация, кредиты и лор.
/// </summary>
/// <remarks>
/// Каждая выдача всегда содержит запись кодекса расы (<see cref="HorrorRewardKind.Lore"/>)
/// и 0–2 материальные награды, выбранные детерминированно от сида и слага расы.
/// </remarks>
public static class HorrorRewardCatalog
{
    private static readonly HorrorRewardDefinition[] Definitions =
    {
        new()
        {
            Id = "trophy_carved_eye",
            Name = "Вырезанный глаз на шнурке",
            Kind = HorrorRewardKind.Trophy,
            Value = 240,
            Weight = 40,
            Text = "Смотрит в сторону, куда не смотришь ты. Хранить в закрытом ящике.",
        },
        new()
        {
            Id = "trophy_rust_halo",
            Name = "Ржавый венец",
            Kind = HorrorRewardKind.Trophy,
            Value = 180,
            Weight = 45,
            Text = "Кусок сварной брони, похожий на венец. Пахнет ладаном и маслом.",
        },
        new()
        {
            Id = "relic_void_lens",
            Name = "Линза пустоты",
            Kind = HorrorRewardKind.Artifact,
            Value = 600,
            Weight = 20,
            Text = "В ней видно комнату, в которой ты сейчас стоишь, но без тебя.",
        },
        new()
        {
            Id = "data_specimen",
            Name = "Образец ткани",
            Kind = HorrorRewardKind.ResearchData,
            Value = 350,
            Weight = 60,
            Text = "Ксенобиологи заплатят за него. Подписывать акт приёма не советуют.",
        },
        new()
        {
            Id = "bounty_credits",
            Name = "Награда за очистку",
            Kind = HorrorRewardKind.Credits,
            Value = 300,
            Weight = 80,
            Text = "Орден Хранителей платит за подтверждённое устранение угрозы.",
        },
        new()
        {
            Id = "order_thanks",
            Name = "Благодарность Ордена",
            Kind = HorrorRewardKind.Reputation,
            Value = 150,
            Weight = 70,
            Text = "Орден не любит хоррор и тех, кто о нём говорит. Но выжившим кивает.",
        },
    };

    private static readonly Dictionary<string, HorrorRewardDefinition> ById = BuildIndex();

    /// <summary>Все материальные награды в фиксированном порядке.</summary>
    public static IReadOnlyList<HorrorRewardDefinition> All { get; } = Array.AsReadOnly(Definitions);

    /// <summary>Число материальных наград в каталоге.</summary>
    public static int Count => Definitions.Length;

    /// <summary>Возвращает награду по слагу или <see langword="null"/>.</summary>
    /// <param name="id">ASCII-слаг.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static HorrorRewardDefinition? FindById(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ById.TryGetValue(id, out HorrorRewardDefinition? definition) ? definition : null;
    }

    /// <summary>Возвращает награду по слагу или бросает исключение.</summary>
    /// <param name="id">ASCII-слаг.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если награда не найдена.</exception>
    public static HorrorRewardDefinition GetById(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (ById.TryGetValue(id, out HorrorRewardDefinition? definition))
        {
            return definition;
        }

        throw new KeyNotFoundException($"Неизвестная награда: {id}.");
    }

    /// <summary>Возвращает запись кодекса расы.</summary>
    /// <param name="raceId">Слаг расы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="raceId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если раса не найдена.</exception>
    public static HorrorReward LoreFor(string raceId)
    {
        HorrorRaceDefinition race = HorrorCatalog.GetById(raceId);
        return new HorrorReward(
            HorrorRewardKind.Lore,
            "lore_" + race.Id,
            "Кодекс: " + race.Name,
            0,
            race.Lore);
    }

    /// <summary>
    /// Выдаёт детерминированный набор наград: запись кодекса и до <paramref name="count"/> − 1
    /// материальных наград.
    /// </summary>
    /// <param name="seed">Сид встречи.</param>
    /// <param name="raceId">Слаг расы.</param>
    /// <param name="count">Желаемое число наград (1..3).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="raceId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если раса не найдена.</exception>
    public static IReadOnlyList<HorrorReward> Roll(ulong seed, string raceId, int count = 2)
    {
        HorrorRaceDefinition race = HorrorCatalog.GetById(raceId);
        int wanted = Math.Clamp(count, 1, 3);
        var rewards = new List<HorrorReward>(wanted) { LoreFor(race.Id) };
        ulong raceHash = HorrorSeeds.Mix(seed ^ RaceSalt(race.Id));

        long totalWeight = 0;
        for (int i = 0; i < Definitions.Length; i++)
        {
            totalWeight += Definitions[i].Weight;
        }

        for (int pick = 0; pick < wanted - 1; pick++)
        {
            ulong hash = HorrorSeeds.For(raceHash, HorrorDomain.Reward, raceHash, HorrorSeeds.PurposeRewardRoll, pick);
            long roll = (long)(hash % (ulong)totalWeight);
            long accumulated = 0;
            HorrorRewardDefinition chosen = Definitions[Definitions.Length - 1];
            for (int i = 0; i < Definitions.Length; i++)
            {
                accumulated += Definitions[i].Weight;
                if (roll < accumulated)
                {
                    chosen = Definitions[i];
                    break;
                }
            }

            rewards.Add(new HorrorReward(chosen.Kind, chosen.Id, chosen.Name, chosen.Value, chosen.Text));
        }

        return rewards;
    }

    /// <summary>
    /// Выдаёт награды с учётом исхода встречи: бой даёт больше, бегство — только знания.
    /// </summary>
    /// <param name="seed">Сид встречи.</param>
    /// <param name="raceId">Слаг расы.</param>
    /// <param name="verdict">Итог встречи.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="raceId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если раса не найдена.</exception>
    public static IReadOnlyList<HorrorReward> ForVerdict(ulong seed, string raceId, HorrorEncounterVerdict verdict)
    {
        int count = verdict switch
        {
            HorrorEncounterVerdict.Fought => 3,
            HorrorEncounterVerdict.Killed => 3,
            HorrorEncounterVerdict.Rescued => 2,
            HorrorEncounterVerdict.Ransomed => 2,
            _ => 1,
        };

        return Roll(seed, raceId, count);
    }

    /// <summary>Проверяет каталог наград на полноту и корректные диапазоны.</summary>
    /// <param name="error">Описание первой проблемы или <see langword="null"/>.</param>
    public static bool Validate(out string? error)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Definitions.Length; i++)
        {
            HorrorRewardDefinition definition = Definitions[i];
            if (string.IsNullOrWhiteSpace(definition.Id) || !IsSlug(definition.Id) || !ids.Add(definition.Id))
            {
                error = $"Некорректный или повторный id награды: «{definition.Id}».";
                return false;
            }

            if (!Enum.IsDefined(typeof(HorrorRewardKind), definition.Kind))
            {
                error = $"Неизвестный вид награды: {definition.Id}.";
                return false;
            }

            if (definition.Kind == HorrorRewardKind.Lore)
            {
                error = $"Лорные награды генерируются по расе, их нельзя хранить в каталоге: {definition.Id}.";
                return false;
            }

            if (definition.Value is < 0 or > 10000 || definition.Weight is < 1 or > 1000)
            {
                error = $"Ценность/вес награды вне диапазона: {definition.Id}.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(definition.Name) || string.IsNullOrWhiteSpace(definition.Text))
            {
                error = $"Пустое описание награды: {definition.Id}.";
                return false;
            }
        }

        error = null;
        return true;
    }

    private static ulong RaceSalt(string raceId)
    {
        ulong hash = 0xCBF29CE484222325UL;
        for (int i = 0; i < raceId.Length; i++)
        {
            hash ^= raceId[i];
            hash *= 0x100000001B3UL;
        }

        return hash;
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

    private static Dictionary<string, HorrorRewardDefinition> BuildIndex()
    {
        var index = new Dictionary<string, HorrorRewardDefinition>(Definitions.Length, StringComparer.Ordinal);
        for (int i = 0; i < Definitions.Length; i++)
        {
            index[Definitions[i].Id] = Definitions[i];
        }

        return index;
    }
}