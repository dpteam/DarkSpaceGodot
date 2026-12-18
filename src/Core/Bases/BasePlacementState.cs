using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Bases;

/// <summary>Сетка участка базы, выведенная из слотов <see cref="BaseSite.Slots"/>.</summary>
/// <remarks>
/// Слоты площадки уже задают прямоугольную сетку (GridX/GridY). Phase 1 использует её как
/// локальную сетку размещения: одна клетка = <see cref="BasePlacementRules.CellSizeMeters"/> метров
/// в локальных координатах площадки (они же координаты бесшовного мира относительно якоря базы).
/// </remarks>
public sealed class BasePlacementGrid
{
    private readonly BaseSite _site;

    private BasePlacementGrid(BaseSite site, int width, int height)
    {
        _site = site;
        Width = width;
        Height = height;
    }

    /// <summary>Ширина сетки, клетки.</summary>
    public int Width { get; }

    /// <summary>Высота сетки, клетки.</summary>
    public int Height { get; }

    /// <summary>Число клеток сетки.</summary>
    public int CellCount => Width * Height;

    /// <summary>Площадка, к которой относится сетка.</summary>
    public BaseSite Site => _site;

    /// <summary>Строит сетку по слотам площадки.</summary>
    /// <param name="site">Площадка.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="site"/> равен <see langword="null"/>.</exception>
    public static BasePlacementGrid FromSite(BaseSite site)
    {
        ArgumentNullException.ThrowIfNull(site);
        int width = 0;
        int height = 0;
        for (int i = 0; i < site.Slots.Count; i++)
        {
            BaseSlot slot = site.Slots[i];
            width = Math.Max(width, slot.GridX + 1);
            height = Math.Max(height, slot.GridY + 1);
        }

        return new BasePlacementGrid(site, width, height);
    }

    /// <summary>Проверяет, что клетка внутри сетки.</summary>
    /// <param name="x">Колонка.</param>
    /// <param name="y">Секция.</param>
    public bool Contains(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    /// <summary>Находит слот по координатам сетки.</summary>
    /// <param name="x">Колонка.</param>
    /// <param name="y">Секция.</param>
    /// <param name="slot">Найденный слот или <see langword="null"/>.</param>
    public bool TryGetSlot(int x, int y, out BaseSlot? slot)
    {
        for (int i = 0; i < _site.Slots.Count; i++)
        {
            BaseSlot candidate = _site.Slots[i];
            if (candidate.GridX == x && candidate.GridY == y)
            {
                slot = candidate;
                return true;
            }
        }

        slot = null;
        return false;
    }

    /// <summary>Находит слот по индексу.</summary>
    /// <param name="slotIndex">Индекс слота.</param>
    /// <param name="slot">Найденный слот или <see langword="null"/>.</param>
    public bool TryGetSlot(int slotIndex, out BaseSlot? slot)
    {
        for (int i = 0; i < _site.Slots.Count; i++)
        {
            BaseSlot candidate = _site.Slots[i];
            if (candidate.Index == slotIndex)
            {
                slot = candidate;
                return true;
            }
        }

        slot = null;
        return false;
    }

    /// <summary>Координаты якоря размещения в локальных метрах центра клетки.</summary>
    /// <param name="slotIndex">Индекс слота.</param>
    /// <param name="xMeters">X, метры.</param>
    /// <param name="yMeters">Y, метры.</param>
    public bool TryGetSlotCenterMeters(int slotIndex, out double xMeters, out double yMeters)
    {
        xMeters = 0.0;
        yMeters = 0.0;
        if (!TryGetSlot(slotIndex, out BaseSlot? slot) || slot is null)
        {
            return false;
        }

        xMeters = BasePlacementRules.CellCenterXMeters(slot.GridX);
        yMeters = BasePlacementRules.CellCenterYMeters(slot.GridY);
        return true;
    }

    /// <summary>Клетки футпринта в координатах сетки или пустой массив при выходе за границы.</summary>
    /// <param name="footprint">Футпринт.</param>
    /// <param name="anchorX">X якоря.</param>
    /// <param name="anchorY">Y якоря.</param>
    public BaseGridCell[] GetCells(BaseFootprint footprint, int anchorX, int anchorY)
    {
        Span<BaseGridCell> buffer = stackalloc BaseGridCell[BasePlacementRules.MaxFootprintCells];
        if (!footprint.TryGetCells(anchorX, anchorY, Width, Height, buffer, out int count))
        {
            return Array.Empty<BaseGridCell>();
        }

        return buffer[..count].ToArray();
    }

    /// <summary>Клетки футпринта модуля для якорного слота.</summary>
    /// <param name="slotIndex">Индекс слота.</param>
    /// <param name="type">Тип модуля.</param>
    /// <param name="rotation">Поворот.</param>
    public BaseGridCell[] GetCells(int slotIndex, BaseModuleType type, BaseRotation rotation)
    {
        if (!TryGetSlot(slotIndex, out BaseSlot? slot) || slot is null)
        {
            return Array.Empty<BaseGridCell>();
        }

        return GetCells(
            BasePlacementCatalog.GetFootprint(type) with { Rotation = rotation },
            slot.GridX,
            slot.GridY);
    }
}

/// <summary>
/// Состояние редактора базы: база + повороты/футпринты размещённых модулей.
/// </summary>
/// <remarks>
/// Модули остаются обычными объектами <see cref="BaseState"/>; здесь хранится только
/// presentation-независимая метаинформация размещения (поворот). Записи без метаданных
/// трактуются как legacy-модули 1×1, поэтому старые сейвы Phase 0 продолжают работать.
/// </remarks>
public sealed class BasePlacementState
{
    private readonly Dictionary<int, BasePlacementEntry> _entries = new();
    private readonly List<int> _scratch = new();

    private BasePlacementState(BaseState state, IBaseTerrainSampler terrain)
    {
        Base = state;
        Terrain = terrain;
        Grid = BasePlacementGrid.FromSite(state.Site);
    }

    /// <summary>База, к которой относится размещение.</summary>
    public BaseState Base { get; }

    /// <summary>Поставщик рельефа для проверки уклона.</summary>
    public IBaseTerrainSampler Terrain { get; }

    /// <summary>Сетка участка.</summary>
    public BasePlacementGrid Grid { get; }

    /// <summary>Число записей размещения (не считая legacy-модулей).</summary>
    public int Count => _entries.Count;

    /// <summary>Записи размещения в детерминированном порядке (по возрастанию слота).</summary>
    public IReadOnlyList<BasePlacementEntry> Entries
    {
        get
        {
            var list = new List<BasePlacementEntry>(_entries.Count);
            foreach (KeyValuePair<int, BasePlacementEntry> pair in _entries)
            {
                list.Add(pair.Value);
            }

            list.Sort(static (left, right) => left.AnchorSlot.CompareTo(right.AnchorSlot));
            return list;
        }
    }

    /// <summary>Создаёт состояние редактора для базы (с детерминированным рельефом по умолчанию).</summary>
    /// <param name="state">Состояние базы.</param>
    /// <param name="terrain">Поставщик рельефа или <see langword="null"/> для <see cref="BaseTerrainSampler"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static BasePlacementState Create(BaseState state, IBaseTerrainSampler? terrain = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new BasePlacementState(state, terrain ?? BaseTerrainSampler.Instance);
    }

    /// <summary>Запись размещения для слота или <see langword="null"/> (legacy-модуль/пусто).</summary>
    /// <param name="slotIndex">Индекс слота.</param>
    public BasePlacementEntry? GetEntry(int slotIndex)
        => _entries.TryGetValue(slotIndex, out BasePlacementEntry? entry) ? entry : null;

    /// <summary>Футпринт модуля в слоте с учётом записи (legacy — 1×1, без поворота).</summary>
    /// <param name="slotIndex">Индекс слота.</param>
    public BaseFootprint GetFootprint(int slotIndex)
    {
        BaseModuleState? module = Base.GetModule(slotIndex);
        if (module is null)
        {
            return new BaseFootprint(1, 1, BaseRotation.Deg0);
        }

        BasePlacementEntry? entry = GetEntry(slotIndex);
        BaseRotation rotation = entry is not null && entry.Type == module.Type
            ? entry.Rotation
            : BaseRotation.Deg0;
        return BasePlacementCatalog.GetFootprint(module.Type) with { Rotation = rotation };
    }

    /// <summary>Клетки, занятые модулем в слоте.</summary>
    /// <param name="slotIndex">Индекс слота.</param>
    public BaseGridCell[] GetCells(int slotIndex)
    {
        BaseModuleState? module = Base.GetModule(slotIndex);
        if (module is null)
        {
            return Array.Empty<BaseGridCell>();
        }

        if (!Grid.TryGetSlot(slotIndex, out BaseSlot? slot) || slot is null)
        {
            return Array.Empty<BaseGridCell>();
        }

        return Grid.GetCells(GetFootprint(slotIndex), slot.GridX, slot.GridY);
    }

    /// <summary>Проверяет занятость клетки любым модулем.</summary>
    /// <param name="cell">Клетка.</param>
    /// <param name="ownerSlot">Слот владельца или −1.</param>
    public bool IsCellOccupied(BaseGridCell cell, out int ownerSlot)
    {
        for (int i = 0; i < Base.Site.Slots.Count; i++)
        {
            int slotIndex = Base.Site.Slots[i].Index;
            BaseModuleState? module = Base.GetModule(slotIndex);
            if (module is null)
            {
                continue;
            }

            BaseGridCell[] cells = GetCells(slotIndex);
            for (int c = 0; c < cells.Length; c++)
            {
                if (cells[c] == cell)
                {
                    ownerSlot = slotIndex;
                    return true;
                }
            }
        }

        ownerSlot = -1;
        return false;
    }

    /// <summary>Записывает размещение модуля (внутренняя операция системы размещения).</summary>
    internal void SetEntry(BasePlacementEntry entry)
    {
        _entries[entry.AnchorSlot] = entry;
    }

    /// <summary>Удаляет запись размещения слота.</summary>
    /// <param name="slotIndex">Индекс слота.</param>
    internal bool RemoveEntry(int slotIndex) => _entries.Remove(slotIndex);

    /// <summary>Очищает все записи (модули базы не трогаются).</summary>
    internal void Clear() => _entries.Clear();

    /// <summary>
    /// Синхронизирует записи с фактическими модулями базы: удаляет записи без модуля,
    /// записи с несовпадающим типом и обновляет тир после завершённых апгрейдов.
    /// </summary>
    public void Sync()
    {
        _scratch.Clear();
        foreach (KeyValuePair<int, BasePlacementEntry> pair in _entries)
        {
            _scratch.Add(pair.Key);
        }

        for (int i = 0; i < _scratch.Count; i++)
        {
            int slotIndex = _scratch[i];
            BasePlacementEntry entry = _entries[slotIndex];
            BaseModuleState? module = Base.GetModule(slotIndex);
            if (module is null || module.Type != entry.Type)
            {
                _entries.Remove(slotIndex);
                continue;
            }

            if (!BasePlacementRules.IsValidRotation(entry.Rotation))
            {
                _entries.Remove(slotIndex);
                continue;
            }

            if (!Grid.TryGetSlot(slotIndex, out BaseSlot? slot) || slot is null)
            {
                _entries.Remove(slotIndex);
                continue;
            }

            BaseGridCell[] cells = Grid.GetCells(
                BasePlacementCatalog.GetFootprint(module.Type) with { Rotation = entry.Rotation },
                slot.GridX,
                slot.GridY);
            if (cells.Length == 0)
            {
                _entries.Remove(slotIndex);
                continue;
            }

            if (entry.Tier != module.Tier)
            {
                _entries[slotIndex] = entry with { Tier = module.Tier };
            }
        }
    }
}