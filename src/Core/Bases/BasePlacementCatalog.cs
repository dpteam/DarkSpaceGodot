using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Bases;

/// <summary>Правила размещения модулей: шаг сетки, допуски уклона, радиус связей.</summary>
/// <remarks>
/// Все значения — именованные константы, общие для ядра, валидатора, сохранения и панели.
/// Сетка участка задаётся слотами <see cref="BaseSite.Slots"/>; шаг в метрах нужен для
/// выборки рельефа и перевода клеток в мировые координаты бесшовной сцены.
/// </remarks>
public static class BasePlacementRules
{
    /// <summary>Шаг сетки участка в метрах (одна клетка = 8 м).</summary>
    public const double CellSizeMeters = 8.0;

    /// <summary>Максимальное число клеток футпринта (2×2).</summary>
    public const int MaxFootprintCells = 4;

    /// <summary>Радиус связей питания/кислорода в клетках (соседство по Чебышёву).</summary>
    public const int LinkRangeCells = 1;

    /// <summary>Шаг выборки рельефа для расчёта уклона, метры.</summary>
    public const double SlopeSampleStepMeters = 2.0;

    /// <summary>Базовый допуск уклона для модулей без собственного лимита, градусы.</summary>
    public const double DefaultMaxSlopeDegrees = 15.0;

    /// <summary>Число допустимых поворотов (0/90/180/270).</summary>
    public const int RotationCount = 4;

    /// <summary>Максимальная длина списка проблем в предпросмотре.</summary>
    public const int MaxIssues = 24;

    /// <summary>Минимальная ширина/высота футпринта.</summary>
    public const int MinFootprintSide = 1;

    /// <summary>Проверяет, что поворот определён.</summary>
    /// <param name="rotation">Поворот.</param>
    public static bool IsValidRotation(BaseRotation rotation)
        => rotation >= BaseRotation.Deg0 && rotation <= BaseRotation.Deg270;

    /// <summary>Возвращает следующий поворот по часовой стрелке.</summary>
    /// <param name="rotation">Текущий поворот.</param>
    public static BaseRotation NextRotation(BaseRotation rotation)
        => (BaseRotation)((((int)rotation + 1) % RotationCount + RotationCount) % RotationCount);

    /// <summary>Русское название поворота для UI.</summary>
    /// <param name="rotation">Поворот.</param>
    public static string RotationTitle(BaseRotation rotation) => rotation switch
    {
        BaseRotation.Deg0 => "0°",
        BaseRotation.Deg90 => "90°",
        BaseRotation.Deg180 => "180°",
        BaseRotation.Deg270 => "270°",
        _ => "?",
    };

    /// <summary>Центр клетки в локальных метрах участка (X).</summary>
    /// <param name="cellX">Колонка.</param>
    public static double CellCenterXMeters(int cellX)
        => (cellX + 0.5) * CellSizeMeters;

    /// <summary>Центр клетки в локальных метрах участка (Y).</summary>
    /// <param name="cellY">Секция.</param>
    public static double CellCenterYMeters(int cellY)
        => (cellY + 0.5) * CellSizeMeters;

    /// <summary>Форматирует координаты клетки для сообщений.</summary>
    /// <param name="cell">Клетка.</param>
    public static string CellLabel(BaseGridCell cell)
        => string.Create(CultureInfo.InvariantCulture, $"({cell.X}; {cell.Y})");
}

/// <summary>Каталог Phase 1 поверх <see cref="BaseCatalog"/>: футпринты, уклоны и кислород.</summary>
public static class BasePlacementCatalog
{
    /// <summary>Футпринт типа модуля без поворота.</summary>
    /// <param name="type">Тип модуля.</param>
    public static BaseFootprint GetFootprint(BaseModuleType type) => type switch
    {
        BaseModuleType.Storage => new BaseFootprint(2, 1, BaseRotation.Deg0),
        BaseModuleType.Fabricator => new BaseFootprint(2, 1, BaseRotation.Deg0),
        BaseModuleType.Hangar => new BaseFootprint(2, 2, BaseRotation.Deg0),
        BaseModuleType.Habitat => new BaseFootprint(1, 2, BaseRotation.Deg0),
        BaseModuleType.Greenhouse => new BaseFootprint(2, 1, BaseRotation.Deg0),
        _ => new BaseFootprint(1, 1, BaseRotation.Deg0),
    };

    /// <summary>Допустимый уклон грунта под модулем, градусы.</summary>
    /// <param name="type">Тип модуля.</param>
    public static double GetMaxSlopeDegrees(BaseModuleType type) => type switch
    {
        BaseModuleType.Hangar => 6.0,
        BaseModuleType.Greenhouse => 6.0,
        BaseModuleType.Fabricator => 8.0,
        BaseModuleType.Habitat => 10.0,
        BaseModuleType.Medbay => 10.0,
        BaseModuleType.Storage => 12.0,
        BaseModuleType.Generator => 20.0,
        BaseModuleType.Sensor => 20.0,
        BaseModuleType.Drill => 25.0,
        BaseModuleType.Defense => 30.0,
        _ => BasePlacementRules.DefaultMaxSlopeDegrees,
    };

    /// <summary>Является ли модуль источником кислорода/жизнеобеспечения.</summary>
    /// <param name="type">Тип модуля.</param>
    /// <param name="tier">Тир 1..3.</param>
    public static bool ProvidesOxygen(BaseModuleType type, int tier)
        => type == BaseModuleType.Greenhouse || (type == BaseModuleType.Habitat && tier >= 2);

    /// <summary>Требуется ли модулю кислородная сеть на этой площадке.</summary>
    /// <param name="kind">Тип площадки.</param>
    /// <param name="type">Тип модуля.</param>
    /// <param name="tier">Тир.</param>
    public static bool RequiresOxygen(BaseSiteKind kind, BaseModuleType type, int tier)
    {
        if (kind != BaseSiteKind.Planetary || ProvidesOxygen(type, tier))
        {
            return false;
        }

        return type is BaseModuleType.Habitat or BaseModuleType.Medbay or BaseModuleType.Greenhouse;
    }

    /// <summary>Строит каталог доступных модулей для текущего состояния базы (30 записей).</summary>
    /// <param name="state">Состояние базы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<BaseBuildOption> Options(BaseState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        IReadOnlyList<BaseModuleDefinition> definitions = BaseCatalog.All;
        var options = new List<BaseBuildOption>(definitions.Count);
        for (int i = 0; i < definitions.Count; i++)
        {
            BaseModuleDefinition definition = definitions[i];
            int existing = state.CountModules(definition.Type);
            bool compatible = BaseCatalog.IsCompatible(definition.Type, state.Site.Kind);
            options.Add(new BaseBuildOption(
                definition,
                GetFootprint(definition.Type),
                GetMaxSlopeDegrees(definition.Type),
                existing,
                existing >= definition.MaxPerBase,
                compatible,
                RequiresOxygen(state.Site.Kind, definition.Type, definition.Tier),
                ProvidesOxygen(definition.Type, definition.Tier),
                TotalCostUnits(definition),
                definition.Cost));
        }

        return options;
    }

    /// <summary>Находит строку каталога по типу и тиру.</summary>
    /// <param name="state">Состояние базы.</param>
    /// <param name="type">Тип модуля.</param>
    /// <param name="tier">Тир.</param>
    public static BaseBuildOption? FindOption(BaseState state, BaseModuleType type, int tier)
    {
        IReadOnlyList<BaseBuildOption> options = Options(state);
        for (int i = 0; i < options.Count; i++)
        {
            BaseBuildOption option = options[i];
            if (option.Definition.Type == type && option.Definition.Tier == tier)
            {
                return option;
            }
        }

        return null;
    }

    /// <summary>Суммарное количество единиц ресурсов в стоимости.</summary>
    /// <param name="definition">Определение модуля.</param>
    public static int TotalCostUnits(BaseModuleDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        int total = 0;
        for (int i = 0; i < definition.Cost.Count; i++)
        {
            total += Math.Max(0, definition.Cost[i].Count);
        }

        return total;
    }
}