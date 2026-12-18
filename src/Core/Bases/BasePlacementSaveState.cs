using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Bases;

/// <summary>
/// Сохраняемое состояние редактора базы Phase 1: мировые координаты площадки и повороты модулей.
/// </summary>
/// <remarks>
/// <para>
/// Это отдельная схема от <see cref="BaseSaveState"/>: Phase 0-сейв модуля остаётся совместимым,
/// а размещение (повороты/футпринты) лежит рядом и адресуется ключом площадки. Модули, тиры,
/// склад и очередь по-прежнему восстанавливаются из <see cref="BaseSaveState"/>.
/// </para>
/// <para>
/// JSON — camelCase, инвариантная культура, детерминированный порядок записей по слоту.
/// </para>
/// </remarks>
public sealed class BasePlacementSaveState
{
    /// <summary>Текущая версия схемы размещения.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Версия схемы.</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Мировой сид площадки (для проверки совпадения с базой).</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Детерминированный ключ площадки.</summary>
    public ulong SiteKey { get; set; }

    /// <summary>Ширина сетки участка на момент сохранения.</summary>
    public int GridWidth { get; set; }

    /// <summary>Высота сетки участка на момент сохранения.</summary>
    public int GridHeight { get; set; }

    /// <summary>Записи размещения (по возрастанию слота).</summary>
    public List<BasePlacementEntrySaveData>? Placements { get; set; } = new();

    /// <summary>Сериализует DTO в JSON camelCase.</summary>
    /// <param name="state">Состояние размещения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(BasePlacementSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Placements?.Sort(static (left, right)
            => (left?.SlotIndex ?? int.MaxValue).CompareTo(right?.SlotIndex ?? int.MaxValue));
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Разбирает JSON размещения; при повреждении бросает <see cref="InvalidDataException"/>.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит состояния.</exception>
    public static BasePlacementSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение размещения базы.");
        }

        try
        {
            BasePlacementSaveState? state = JsonSerializer.Deserialize<BasePlacementSaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение размещения не содержит состояния.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение размещения базы повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение размещения имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON размещения без исключения.</summary>
    /// <param name="json">JSON размещения.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    public static bool TryFromJson(string? json, out BasePlacementSaveState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = FromJson(json);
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
}

/// <summary>DTO одной записи размещения (якорный слот и поворот).</summary>
public sealed class BasePlacementEntrySaveData
{
    /// <summary>Индекс якорного слота.</summary>
    public int SlotIndex { get; set; }

    /// <summary>Поворот футпринта.</summary>
    public BaseRotation Rotation { get; set; }
}

/// <summary>Захват, валидация и восстановление размещения базы.</summary>
public static class BasePlacementPersistence
{
    /// <summary>Создаёт DTO сохранения размещения текущей базы.</summary>
    /// <param name="placement">Состояние редактора.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="placement"/> равен <see langword="null"/>.</exception>
    public static BasePlacementSaveState Capture(BasePlacementState placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        IReadOnlyList<BasePlacementEntry> entries = placement.Entries;
        var placements = new List<BasePlacementEntrySaveData>(entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            BasePlacementEntry entry = entries[i];
            placements.Add(new BasePlacementEntrySaveData
            {
                SlotIndex = entry.AnchorSlot,
                Rotation = entry.Rotation,
            });
        }

        return new BasePlacementSaveState
        {
            SchemaVersion = BasePlacementSaveState.CurrentSchemaVersion,
            WorldSeed = placement.Base.Site.WorldSeed,
            SiteKey = placement.Base.Site.SiteKey,
            GridWidth = placement.Grid.Width,
            GridHeight = placement.Grid.Height,
            Placements = placements,
        };
    }

    /// <summary>Сериализует размещение в JSON.</summary>
    /// <param name="placement">Состояние редактора.</param>
    public static string ToJson(BasePlacementState placement)
        => BasePlacementSaveState.ToJson(Capture(placement));

    /// <summary>
    /// Восстанавливает размещение для уже загруженной базы. Некорректные записи отбрасываются,
    /// несовпадение площадки/схемы — <see cref="InvalidDataException"/>.
    /// </summary>
    /// <param name="state">Загруженная база Phase 0.</param>
    /// <param name="save">Сохранённое размещение.</param>
    /// <param name="terrain">Поставщик рельефа или <see langword="null"/>.</param>
    /// <returns>Состояние редактора с проверенными записями.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> или <paramref name="save"/> равны <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если схема, сид или ключ площадки не совпадают.</exception>
    public static BasePlacementState Restore(
        BaseState state,
        BasePlacementSaveState save,
        IBaseTerrainSampler? terrain = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(save);
        if (save.SchemaVersion != BasePlacementSaveState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"Несовместимая версия схемы размещения баз: {save.SchemaVersion}."));
        }

        if (save.WorldSeed != state.Site.WorldSeed || save.SiteKey != state.Site.SiteKey)
        {
            throw new InvalidDataException("Сохранение размещения относится к другой площадке/миру.");
        }

        BasePlacementState placement = BasePlacementState.Create(state, terrain);
        if (save.GridWidth != placement.Grid.Width || save.GridHeight != placement.Grid.Height)
        {
            throw new InvalidDataException("Размер сетки в сохранении размещения не совпадает с площадкой.");
        }

        if (save.Placements is null)
        {
            return placement;
        }

        var seen = new bool[state.Site.SlotCount];
        for (int i = 0; i < save.Placements.Count; i++)
        {
            BasePlacementEntrySaveData? dto = save.Placements[i];
            if (dto is null)
            {
                continue;
            }

            int slot = dto.SlotIndex;
            if ((uint)slot >= (uint)state.Site.SlotCount || seen[slot])
            {
                continue;
            }

            if (!BasePlacementRules.IsValidRotation(dto.Rotation))
            {
                continue;
            }

            BaseModuleState? module = state.GetModule(slot);
            if (module is null)
            {
                continue;
            }

            BaseGridCell[] cells = placement.Grid.GetCells(slot, module.Type, dto.Rotation);
            if (cells.Length == 0)
            {
                continue;
            }

            placement.SetEntry(new BasePlacementEntry(slot, module.Type, module.Tier, dto.Rotation));
            seen[slot] = true;
        }

        placement.Sync();
        return placement;
    }

    /// <summary>Разбирает JSON и восстанавливает размещение для базы.</summary>
    /// <param name="state">Загруженная база.</param>
    /// <param name="json">JSON, созданный <see cref="ToJson(BasePlacementState)"/>.</param>
    /// <param name="terrain">Поставщик рельефа или <see langword="null"/>.</param>
    public static BasePlacementState ReadJson(
        BaseState state,
        string json,
        IBaseTerrainSampler? terrain = null)
        => Restore(state, BasePlacementSaveState.FromJson(json), terrain);

    /// <summary>Пытается разобрать и восстановить размещение без исключения.</summary>
    /// <param name="state">Загруженная база.</param>
    /// <param name="json">JSON размещения.</param>
    /// <param name="placement">Восстановленное состояние или <see langword="null"/>.</param>
    /// <param name="terrain">Поставщик рельефа или <see langword="null"/>.</param>
    public static bool TryReadJson(
        BaseState state,
        string? json,
        out BasePlacementState? placement,
        IBaseTerrainSampler? terrain = null)
    {
        placement = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            placement = ReadJson(state, json, terrain);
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
}