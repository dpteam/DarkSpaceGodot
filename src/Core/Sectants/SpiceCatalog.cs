using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Sectants;

/// <summary>Определение редкой пряности — локального ресурса-валюты.</summary>
public sealed class SpiceDefinition
{
    /// <summary>Идентификатор пряности (не пересекается с 17 базовыми товарами).</summary>
    public required string Id { get; init; }

    /// <summary>Официальное название.</summary>
    public required string Name { get; init; }

    /// <summary>Базовая цена за единицу в кредитах.</summary>
    public int BasePrice { get; init; }

    /// <summary>Основное применение.</summary>
    public SpiceUseKind Use { get; init; }

    /// <summary>Пряность запрещена к открытой торговле.</summary>
    public bool IsContraband { get; init; }

    /// <summary>Локальные названия у разных миров.</summary>
    public required string[] LocalNames { get; init; }

    /// <summary>Прибавка к тяге/дальности прыжка в permille.</summary>
    public int EngineBoostPermille { get; init; }

    /// <summary>Прибавка к росту колонии в permille.</summary>
    public int ColonyBonusPermille { get; init; }

    /// <summary>Прибавка к награде за миссии в permille.</summary>
    public int MissionRewardPermille { get; init; }

    /// <summary>Лорное описание.</summary>
    public required string Description { get; init; }
}

/// <summary>Каталог пряности: 5 сортов, локальные названия и эффекты.</summary>
public static class SpiceCatalog
{
    /// <summary>Идентификатор контрабандной «Пустотной пряности».</summary>
    public const string ContrabandSpiceId = "spice_void";

    private static readonly SpiceDefinition[] Definitions =
    {
        new()
        {
            Id = "spice_amber",
            Name = "Янтарная пряность",
            BasePrice = 300,
            Use = SpiceUseKind.Engines,
            LocalNames = new[] { "Янтарка", "Солнечная смола", "Мёд пустоты" },
            EngineBoostPermille = 120,
            ColonyBonusPermille = 40,
            MissionRewardPermille = 30,
            Description = "Пахнет нагретой смолой; двигатели на ней поют.",
        },
        new()
        {
            Id = ContrabandSpiceId,
            Name = "Пустотная пряность",
            BasePrice = 450,
            Use = SpiceUseKind.Contraband,
            IsContraband = true,
            LocalNames = new[] { "Пустотка", "Чёрная пыль", "Немота" },
            EngineBoostPermille = 0,
            ColonyBonusPermille = 0,
            MissionRewardPermille = 60,
            Description = "Запрещённый порошок; Сектанты и пираты платят за него без вопросов.",
        },
        new()
        {
            Id = "spice_ember",
            Name = "Тлеющая пряность",
            BasePrice = 380,
            Use = SpiceUseKind.Colonies,
            LocalNames = new[] { "Тлеянка", "Огневка", "Пепел" },
            EngineBoostPermille = 60,
            ColonyBonusPermille = 120,
            MissionRewardPermille = 20,
            Description = "Ускоряет рост колоний на бесплодных мирах.",
        },
        new()
        {
            Id = "spice_frost",
            Name = "Морозная пряность",
            BasePrice = 520,
            Use = SpiceUseKind.Missions,
            LocalNames = new[] { "Морозка", "Стужа", "Иней" },
            EngineBoostPermille = 80,
            ColonyBonusPermille = 50,
            MissionRewardPermille = 100,
            Description = "Холодит ладони; ею расплачиваются за молчание.",
        },
        new()
        {
            Id = "spice_sun",
            Name = "Солнечная пряность",
            BasePrice = 650,
            Use = SpiceUseKind.Engines,
            LocalNames = new[] { "Солнцевик", "Заря", "Корона" },
            EngineBoostPermille = 180,
            ColonyBonusPermille = 90,
            MissionRewardPermille = 40,
            Description = "Жёлтый кристалл из центра галактики; светится в темноте.",
        },
    };

    private static readonly Dictionary<string, SpiceDefinition> ById = BuildIndex();

    /// <summary>Все сорта пряности в детерминированном порядке.</summary>
    public static IReadOnlyList<SpiceDefinition> All { get; } = Array.AsReadOnly(Definitions);

    /// <summary>Число сортов пряности.</summary>
    public static int Count => Definitions.Length;

    /// <summary>Находит сорт по идентификатору; <see langword="null"/> — неизвестный.</summary>
    public static SpiceDefinition? Find(string? id)
        => string.IsNullOrEmpty(id) ? null : ById.TryGetValue(id, out SpiceDefinition? def) ? def : null;

    /// <summary>Возвращает сорт пряности по идентификатору или бросает исключение.</summary>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если сорт не найден.</exception>
    public static SpiceDefinition Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return Find(id) ?? throw new ArgumentOutOfRangeException(nameof(id), id, "Неизвестный сорт пряности.");
    }

    /// <summary>Проверяет каталог на дубликаты и корректные цены/названия.</summary>
    /// <param name="error">Описание первой проблемы или <see langword="null"/>.</param>
    public static bool Validate(out string? error)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        bool hasContraband = false;
        for (int i = 0; i < Definitions.Length; i++)
        {
            SpiceDefinition def = Definitions[i];
            if (string.IsNullOrWhiteSpace(def.Id) || !ids.Add(def.Id))
            {
                error = $"Пустой или повторный идентификатор пряности: {def.Id}.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(def.Name) || string.IsNullOrWhiteSpace(def.Description))
            {
                error = $"Пустое название/описание пряности: {def.Id}.";
                return false;
            }

            if (def.BasePrice <= 0)
            {
                error = $"Неположительная цена пряности: {def.Id}.";
                return false;
            }

            if (!Enum.IsDefined(def.Use))
            {
                error = $"Неизвестное применение пряности: {def.Id}.";
                return false;
            }

            if (def.LocalNames.Length == 0)
            {
                error = $"Нет локальных названий пряности: {def.Id}.";
                return false;
            }

            if (def.IsContraband)
            {
                hasContraband = true;
            }
        }

        if (!hasContraband)
        {
            error = "В каталоге нет контрабандной пряности.";
            return false;
        }

        error = null;
        return true;
    }

    private static Dictionary<string, SpiceDefinition> BuildIndex()
    {
        var index = new Dictionary<string, SpiceDefinition>(Definitions.Length, StringComparer.Ordinal);
        for (int i = 0; i < Definitions.Length; i++)
        {
            index[Definitions[i].Id] = Definitions[i];
        }

        return index;
    }
}