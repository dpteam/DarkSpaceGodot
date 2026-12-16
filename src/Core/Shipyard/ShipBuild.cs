using System.Collections.Generic;

namespace DarkSpace.Core.Shipyard;

/// <summary>
/// Сборка корабля: выбранные модули, окраска и прочность корпуса.
/// </summary>
/// <remarks>
/// Класс изменяемый для удобства UI/команд, но операции <see cref="ShipyardSystem"/> транзакционны:
/// при отказе валидации сборка не меняется. Для передачи/сравнения используйте <see cref="Clone"/>.
/// </remarks>
public sealed class ShipBuild
{
    private readonly List<string> _utilityModuleIds = new();

    /// <summary>Название сборки (до <see cref="ShipyardRules.MaxNameLength"/> символов после нормализации).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Идентификатор корпуса.</summary>
    public string HullId { get; set; } = string.Empty;

    /// <summary>Идентификатор кабины.</summary>
    public string CabinId { get; set; } = string.Empty;

    /// <summary>Идентификатор двигателя.</summary>
    public string EngineId { get; set; } = string.Empty;

    /// <summary>Идентификатор крыльев.</summary>
    public string WingsId { get; set; } = string.Empty;

    /// <summary>Идентификаторы навесных модулей в порядке слотов (только чтение).</summary>
    public IReadOnlyList<string> UtilityModuleIds => _utilityModuleIds;

    /// <summary>Схема окраски и эмблема.</summary>
    public PaintScheme Paint { get; set; } = PaintScheme.Default;

    /// <summary>Прочность корпуса 0..100, проценты.</summary>
    public double HullConditionPercent { get; set; } = 100.0;

    /// <summary>Число занятых слотов навесного оборудования.</summary>
    public int UtilityCount => _utilityModuleIds.Count;

    internal List<string> UtilsMutable => _utilityModuleIds;

    /// <summary>Создаёт глубокую копию сборки.</summary>
    public ShipBuild Clone()
    {
        var copy = new ShipBuild
        {
            Name = Name,
            HullId = HullId,
            CabinId = CabinId,
            EngineId = EngineId,
            WingsId = WingsId,
            Paint = Paint with { },
            HullConditionPercent = HullConditionPercent,
        };
        copy._utilityModuleIds.AddRange(_utilityModuleIds);
        return copy;
    }

    internal void CopyFrom(ShipBuild source)
    {
        Name = source.Name;
        HullId = source.HullId;
        CabinId = source.CabinId;
        EngineId = source.EngineId;
        WingsId = source.WingsId;
        Paint = source.Paint with { };
        HullConditionPercent = source.HullConditionPercent;
        _utilityModuleIds.Clear();
        _utilityModuleIds.AddRange(source._utilityModuleIds);
    }
}
