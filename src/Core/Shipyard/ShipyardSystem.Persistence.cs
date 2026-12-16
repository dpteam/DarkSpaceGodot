using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace DarkSpace.Core.Shipyard;

/// <summary>Сохранение и восстановление сборки корабля Phase 0.</summary>
public static partial class ShipyardSystem
{
    private const string FallbackBuildName = "Сборка";

    /// <summary>Создаёт DTO сохраняемого состояния сборки.</summary>
    /// <param name="build">Сборка.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="build"/> равен <see langword="null"/>.</exception>
    public static ShipyardSaveState CaptureSave(ShipBuild build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var utilityIds = new List<string>(build.UtilityModuleIds.Count);
        for (int i = 0; i < build.UtilityModuleIds.Count; i++)
        {
            utilityIds.Add(build.UtilityModuleIds[i]);
        }

        return new ShipyardSaveState
        {
            SchemaVersion = ShipyardSaveState.CurrentSchemaVersion,
            CatalogVersion = ShipyardCatalog.CatalogVersion,
            Name = build.Name,
            HullId = build.HullId,
            CabinId = build.CabinId,
            EngineId = build.EngineId,
            WingsId = build.WingsId,
            UtilityIds = utilityIds,
            PaletteId = build.Paint.PaletteId,
            PrimaryColorIndex = build.Paint.PrimaryColorIndex,
            SecondaryColorIndex = build.Paint.SecondaryColorIndex,
            AccentColorIndex = build.Paint.AccentColorIndex,
            EmblemId = build.Paint.EmblemId,
            HullConditionPercent = build.HullConditionPercent,
        };
    }

    /// <summary>Сериализует сборку в JSON camelCase с инвариантной культурой.</summary>
    /// <param name="build">Сборка.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="build"/> равен <see langword="null"/>.</exception>
    public static string ToJson(ShipBuild build) => ShipyardSaveState.ToJson(CaptureSave(build));

    /// <summary>
    /// Восстанавливает сборку из DTO с клампами и нормализацией битых данных.
    /// </summary>
    /// <remarks>
    /// Несовместимая <see cref="ShipyardSaveState.SchemaVersion"/> отвергается исключением.
    /// Неизвестные/несовместимые модули заменяются дефолтными для выбранного корпуса,
    /// недопустимая навеска отбрасывается, палитра/эмблема/индексы цветов и прочность
    /// клампятся, название обрезается. Результат всегда валиден.
    /// </remarks>
    /// <param name="state">Состояние модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если версия схемы несовместима.</exception>
    public static ShipBuild FromSave(ShipyardSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.SchemaVersion != ShipyardSaveState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"Несовместимая версия схемы редактора кораблей: {state.SchemaVersion}."));
        }

        HullModule hull = ResolveHull(state.HullId);
        CabinModule cabin = ResolveCabin(state.CabinId, hull);
        EngineModule engine = ResolveEngine(state.EngineId, hull);
        WingsModule wings = ResolveWings(state.WingsId, hull);
        PaintPalette palette = ShipyardCatalog.FindPalette(state.PaletteId)
            ?? ShipyardCatalog.FindPalette(ShipyardCatalog.DefaultPaletteId)!;
        EmblemGlyph emblem = ShipyardCatalog.FindEmblem(state.EmblemId)
            ?? ShipyardCatalog.FindEmblem(ShipyardCatalog.DefaultEmblemId)!;

        var build = new ShipBuild
        {
            Name = NormalizeName(state.Name),
            HullId = hull.Id,
            CabinId = cabin.Id,
            EngineId = engine.Id,
            WingsId = wings.Id,
            Paint = new PaintScheme
            {
                PaletteId = palette.Id,
                PrimaryColorIndex = ClampIndex(state.PrimaryColorIndex, palette.Colors.Count),
                SecondaryColorIndex = ClampIndex(state.SecondaryColorIndex, palette.Colors.Count),
                AccentColorIndex = ClampIndex(state.AccentColorIndex, palette.Colors.Count),
                EmblemId = emblem.Id,
            },
            HullConditionPercent = NormalizeCondition(state.HullConditionPercent),
        };

        if (state.UtilityIds is not null)
        {
            for (int i = 0; i < state.UtilityIds.Count; i++)
            {
                string? id = state.UtilityIds[i];
                if (string.IsNullOrWhiteSpace(id))
                {
                    continue;
                }

                UtilityModule? utility = ShipyardCatalog.FindUtility(id);
                if (utility is null || !ShipyardCatalog.IsCompatibleWithHull(utility, hull))
                {
                    continue;
                }

                if (build.UtilsMutable.Count >= hull.UtilitySlots)
                {
                    break;
                }

                build.UtilsMutable.Add(utility.Id);
            }
        }

        // Если сохранённая комбинация не укладывается в бюджет, снимаем навеску с конца.
        int guard = build.UtilsMutable.Count + 1;
        while (!Validate(build).IsValid && build.UtilsMutable.Count > 0 && guard-- > 0)
        {
            build.UtilsMutable.RemoveAt(build.UtilsMutable.Count - 1);
        }

        if (!Validate(build).IsValid)
        {
            return CreateDefault();
        }

        return build;
    }

    /// <summary>Разбирает JSON и восстанавливает сборку с валидацией и нормализацией.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="InvalidDataException">Если JSON повреждён или версия схемы несовместима.</exception>
    public static ShipBuild ReadJson(string json)
    {
        ShipyardSaveState state = ShipyardSaveState.FromJson(json);
        return FromSave(state);
    }

    /// <summary>Пытается восстановить сборку из DTO без исключения.</summary>
    /// <param name="state">Состояние модуля.</param>
    /// <param name="build">Восстановленная сборка или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если состояние восстановлено.</returns>
    public static bool TryFromSave(ShipyardSaveState? state, out ShipBuild? build)
    {
        build = null;
        if (state is null)
        {
            return false;
        }

        try
        {
            build = FromSave(state);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Пытается разобрать JSON и восстановить сборку без исключения.</summary>
    /// <param name="json">JSON сборки.</param>
    /// <param name="build">Восстановленная сборка или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON разобран и сборка восстановлена.</returns>
    public static bool TryReadJson(string? json, out ShipBuild? build)
    {
        build = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            build = ReadJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static HullModule ResolveHull(string? id)
    {
        ShipModule? module = ShipyardCatalog.FindModule(id);
        if (module is HullModule hull)
        {
            return hull;
        }

        return ShipyardCatalog.FindHull(ShipyardCatalog.DefaultHullId)!;
    }

    private static CabinModule ResolveCabin(string? id, HullModule hull)
    {
        ShipModule? module = ShipyardCatalog.FindModule(id);
        if (module is CabinModule cabin && ShipyardCatalog.IsCompatibleWithHull(cabin, hull))
        {
            return cabin;
        }

        return ShipyardCatalog.FindCabin(ShipyardCatalog.DefaultCabinId)!;
    }

    private static EngineModule ResolveEngine(string? id, HullModule hull)
    {
        ShipModule? module = ShipyardCatalog.FindModule(id);
        if (module is EngineModule engine && ShipyardCatalog.IsCompatibleWithHull(engine, hull))
        {
            return engine;
        }

        return ShipyardCatalog.FindEngine(ShipyardCatalog.DefaultEngineForHull(hull.Id))!;
    }

    private static WingsModule ResolveWings(string? id, HullModule hull)
    {
        ShipModule? module = ShipyardCatalog.FindModule(id);
        if (module is WingsModule wings && ShipyardCatalog.IsCompatibleWithHull(wings, hull))
        {
            return wings;
        }

        return ShipyardCatalog.FindWings(ShipyardCatalog.DefaultWingsId)!;
    }

    private static string NormalizeName(string? name)
    {
        string trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return FallbackBuildName;
        }

        return trimmed.Length > ShipyardRules.MaxNameLength
            ? trimmed.Substring(0, ShipyardRules.MaxNameLength)
            : trimmed;
    }

    private static int ClampIndex(int index, int colorCount)
    {
        if (colorCount <= 0)
        {
            return 0;
        }

        return Math.Clamp(index, 0, colorCount - 1);
    }

    private static double NormalizeCondition(double value)
    {
        if (!double.IsFinite(value))
        {
            return 100.0;
        }

        return Math.Clamp(value, 0.0, 100.0);
    }
}
