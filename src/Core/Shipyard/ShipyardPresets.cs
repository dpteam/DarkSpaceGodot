using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Shipyard;

/// <summary>Описание предустановленной сборки корабля (данные без состояния).</summary>
public sealed record ShipPresetDefinition
{
    /// <summary>Стабильный идентификатор предустановки.</summary>
    public required string Id { get; init; }

    /// <summary>Название предустановки.</summary>
    public required string Name { get; init; }

    /// <summary>Короткое описание назначения.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Идентификатор корпуса.</summary>
    public required string HullId { get; init; }

    /// <summary>Идентификатор кабины.</summary>
    public required string CabinId { get; init; }

    /// <summary>Идентификатор двигателя.</summary>
    public required string EngineId { get; init; }

    /// <summary>Идентификатор крыльев.</summary>
    public required string WingsId { get; init; }

    /// <summary>Идентификаторы навесных модулей в порядке слотов.</summary>
    public IReadOnlyList<string> UtilityIds { get; init; } = Array.Empty<string>();

    /// <summary>Идентификатор палитры окраски.</summary>
    public required string PaletteId { get; init; }

    /// <summary>Индекс основного цвета.</summary>
    public int PrimaryColorIndex { get; init; }

    /// <summary>Индекс вторичного цвета.</summary>
    public int SecondaryColorIndex { get; init; } = 1;

    /// <summary>Индекс акцентного цвета.</summary>
    public int AccentColorIndex { get; init; } = 2;

    /// <summary>Идентификатор эмблемы-глифа.</summary>
    public required string EmblemId { get; init; }

    /// <summary>Начальная прочность корпуса, проценты.</summary>
    public double HullConditionPercent { get; init; } = 100.0;
}

/// <summary>Детерминированный каталог предустановок редактора кораблей.</summary>
public static class ShipyardPresets
{
    /// <summary>Id эталонной предустановки (совпадает с дефолтной сборкой).</summary>
    public const string ReferenceId = "preset-reference";

    /// <summary>Id предустановки лёгкого курьера.</summary>
    public const string CourierId = "preset-courier";

    /// <summary>Id предустановки шахтёра-торговца.</summary>
    public const string MinerId = "preset-miner";

    /// <summary>Id предустановки фрегата-канонира.</summary>
    public const string FrigateId = "preset-frigate";

    /// <summary>Id предустановки крейсера «Око».</summary>
    public const string CruiserId = "preset-cruiser";

    private static readonly IReadOnlyList<ShipPresetDefinition> PresetsValue = BuildPresets();
    private static readonly Dictionary<string, ShipPresetDefinition> PresetsByIdValue = BuildIndex(PresetsValue);

    /// <summary>Все предустановки каталога.</summary>
    public static IReadOnlyList<ShipPresetDefinition> All => PresetsValue;

    /// <summary>Индекс предустановок по Id (ordinal).</summary>
    public static IReadOnlyDictionary<string, ShipPresetDefinition> ById => PresetsByIdValue;

    /// <summary>Находит предустановку по Id или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор предустановки.</param>
    public static ShipPresetDefinition? Find(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        return PresetsByIdValue.TryGetValue(id, out ShipPresetDefinition? preset) ? preset : null;
    }

    private static IReadOnlyList<ShipPresetDefinition> BuildPresets()
    {
        var presets = new[]
        {
            new ShipPresetDefinition
            {
                Id = ReferenceId,
                Name = "Эталон",
                Description = "Базовая сборка «Смены»: характеристики точно совпадают с ShipPhysicsProfile.Default.",
                HullId = ShipyardCatalog.DefaultHullId,
                CabinId = ShipyardCatalog.DefaultCabinId,
                EngineId = ShipyardCatalog.DefaultEngineId,
                WingsId = ShipyardCatalog.DefaultWingsId,
                UtilityIds = Array.Empty<string>(),
                PaletteId = ShipyardCatalog.DefaultPaletteId,
                EmblemId = ShipyardCatalog.DefaultEmblemId,
            },
            new ShipPresetDefinition
            {
                Id = CourierId,
                Name = "Курьер",
                Description = "Быстрый «Воробей» с грузовым контейнером и сканером.",
                HullId = ShipyardCatalog.ScoutHullId,
                CabinId = ShipyardCatalog.DefaultCabinId,
                EngineId = ShipyardCatalog.LightEngineId,
                WingsId = ShipyardCatalog.VectorWingsId,
                UtilityIds = new[] { ShipyardCatalog.CargoPodId, ShipyardCatalog.ScannerId },
                PaletteId = ShipyardCatalog.RustPaletteId,
                PrimaryColorIndex = 0,
                SecondaryColorIndex = 1,
                AccentColorIndex = 3,
                EmblemId = ShipyardCatalog.SyndicateEmblemId,
            },
            new ShipPresetDefinition
            {
                Id = MinerId,
                Name = "Шахтёр",
                Description = "Торговец с буровой навеской и дополнительным контейнером.",
                HullId = ShipyardCatalog.DefaultHullId,
                CabinId = ShipyardCatalog.DefaultCabinId,
                EngineId = ShipyardCatalog.DefaultEngineId,
                WingsId = ShipyardCatalog.BracedWingsId,
                UtilityIds = new[] { ShipyardCatalog.CargoPodId, ShipyardCatalog.DrillRigId },
                PaletteId = ShipyardCatalog.EmberPaletteId,
                PrimaryColorIndex = 0,
                SecondaryColorIndex = 1,
                AccentColorIndex = 2,
                EmblemId = ShipyardCatalog.ClansEmblemId,
            },
            new ShipPresetDefinition
            {
                Id = FrigateId,
                Name = "Канонир",
                Description = "Фрегат «Кадило»: броня, тяжёлый двигатель, щит и импульсный лазер.",
                HullId = ShipyardCatalog.FrigateHullId,
                CabinId = ShipyardCatalog.ArmoredCabinId,
                EngineId = ShipyardCatalog.HeavyEngineId,
                WingsId = ShipyardCatalog.BracedWingsId,
                UtilityIds = new[] { ShipyardCatalog.ShieldEmitterId, ShipyardCatalog.PulseLaserId },
                PaletteId = ShipyardCatalog.DefaultPaletteId,
                EmblemId = ShipyardCatalog.OrderEmblemId,
            },
            new ShipPresetDefinition
            {
                Id = CruiserId,
                Name = "Око",
                Description = "Крейсер «Око»: луч, импульс, щит, сканер и буксирный захват.",
                HullId = ShipyardCatalog.CruiserHullId,
                CabinId = ShipyardCatalog.ArmoredCabinId,
                EngineId = ShipyardCatalog.HeavyEngineId,
                WingsId = ShipyardCatalog.BracedWingsId,
                UtilityIds = new[]
                {
                    ShipyardCatalog.BeamCutterId,
                    ShipyardCatalog.ShieldEmitterId,
                    ShipyardCatalog.ScannerId,
                    ShipyardCatalog.PulseLaserId,
                    ShipyardCatalog.TugClampId,
                },
                PaletteId = ShipyardCatalog.IcePaletteId,
                EmblemId = ShipyardCatalog.DefaultEmblemId,
            },
        };

        foreach (ShipPresetDefinition preset in presets)
        {
            if (string.IsNullOrWhiteSpace(preset.Id) || string.IsNullOrWhiteSpace(preset.Name))
            {
                throw new InvalidOperationException("У предустановки должны быть непустые Id и название.");
            }

            if (preset.UtilityIds is null || preset.UtilityIds.Count > ShipyardRules.MaxUtilityModules)
            {
                throw new InvalidOperationException($"У предустановки «{preset.Id}» недопустимый список навесных модулей.");
            }
        }

        return Array.AsReadOnly(presets);
    }

    private static Dictionary<string, ShipPresetDefinition> BuildIndex(IReadOnlyList<ShipPresetDefinition> presets)
    {
        var index = new Dictionary<string, ShipPresetDefinition>(presets.Count, StringComparer.Ordinal);
        foreach (ShipPresetDefinition preset in presets)
        {
            if (!index.TryAdd(preset.Id, preset))
            {
                throw new InvalidOperationException($"В каталоге предустановок повторяется Id «{preset.Id}».");
            }
        }

        return index;
    }
}
