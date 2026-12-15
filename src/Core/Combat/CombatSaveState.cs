using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Combat;

/// <summary>
/// Сохраняемое состояние боевой подсистемы корабля Phase 0 (DTO для будущего сейва/снимка).
/// </summary>
/// <remarks>
/// JSON сериализуется в camelCase с инвариантной культурой средствами System.Text.Json.
/// Схема модуля версионируется отдельно от <c>SimulationSnapshot</c> и <c>SaveGame</c>.
/// </remarks>
public sealed class CombatSaveState
{
    /// <summary>Текущая версия схемы модуля.</summary>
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

    /// <summary>Версия схемы структуры сохранения.</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Версия каталога боевых профилей на момент сохранения.</summary>
    public int CatalogVersion { get; set; }

    /// <summary>Идентификатор экземпляра корабля.</summary>
    public string? ShipId { get; set; }

    /// <summary>Идентификатор боевого профиля корабля.</summary>
    public string? ProfileId { get; set; }

    /// <summary>Число обработанных боевых шагов.</summary>
    public long Tick { get; set; }

    /// <summary>Прочность корпуса.</summary>
    public double HullHp { get; set; }

    /// <summary>Уровень тепла.</summary>
    public double Heat { get; set; }

    /// <summary>Активна ли блокировка оружия из-за перегрева.</summary>
    public bool Overheated { get; set; }

    /// <summary>Остаток блокировки после перегрева, секунды.</summary>
    public double OverheatLockoutRemaining { get; set; }

    /// <summary>Пипсы ENG.</summary>
    public int PowerEngPips { get; set; }

    /// <summary>Пипсы SYS.</summary>
    public int PowerSysPips { get; set; }

    /// <summary>Пипсы WEP.</summary>
    public int PowerWepPips { get; set; }

    /// <summary>Заряд капаситора WEP.</summary>
    public double WepCharge { get; set; }

    /// <summary>Заряд капаситора SYS.</summary>
    public double SysCharge { get; set; }

    /// <summary>Заряд капаситора ENG.</summary>
    public double EngCharge { get; set; }

    /// <summary>Заряды щитов по индексам секторов (0..3).</summary>
    public double[]? ShieldArcs { get; set; }

    /// <summary>Остаток задержки регенерации щитов, секунды.</summary>
    public double ShieldRegenDelayRemaining { get; set; }

    /// <summary>Идентификатор выбранной цели.</summary>
    public int TargetId { get; set; }

    /// <summary>Идентификатор цели захвата.</summary>
    public int LockTargetId { get; set; }

    /// <summary>Прогресс захвата 0..1.</summary>
    public double LockProgress { get; set; }

    /// <summary>Захват завершён.</summary>
    public bool Locked { get; set; }

    /// <summary>Остаток активного ECM, секунды.</summary>
    public double EcmActiveRemaining { get; set; }

    /// <summary>Остаток кулдауна ECM, секунды.</summary>
    public double EcmCooldownRemaining { get; set; }

    /// <summary>Остаток зарядов ECM.</summary>
    public int EcmChargesRemaining { get; set; }

    /// <summary>Состояния оружейных гнёзд.</summary>
    public List<CombatWeaponSaveData>? Weapons { get; set; } = new();

    /// <summary>Ракеты в полёте.</summary>
    public List<CombatMissileSaveData>? ActiveMissiles { get; set; } = new();

    /// <summary>Сериализует состояние в JSON camelCase.</summary>
    /// <param name="state">Состояние модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(CombatSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Разбирает JSON состояния; при повреждении бросает <see cref="InvalidDataException"/>.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит объекта состояния.</exception>
    public static CombatSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение боевой подсистемы.");
        }

        try
        {
            CombatSaveState? state = JsonSerializer.Deserialize<CombatSaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение боевой подсистемы не содержит состояния.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение боевой подсистемы повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение боевой подсистемы имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON состояния без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out CombatSaveState? state)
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

/// <summary>Сохраняемое состояние оружейного гнезда.</summary>
public sealed class CombatWeaponSaveData
{
    /// <summary>Индекс гнезда в профиле.</summary>
    public int Index { get; set; }

    /// <summary>Идентификатор чертежа оружия (для проверки совместимости).</summary>
    public string? WeaponId { get; set; }

    /// <summary>Остаток кулдауна, секунды.</summary>
    public double CooldownRemaining { get; set; }

    /// <summary>Остаток боезапаса (−1 — без боезапаса).</summary>
    public int AmmoRemaining { get; set; } = -1;

    /// <summary>Активен ли луч.</summary>
    public bool BeamActive { get; set; }
}

/// <summary>Сохраняемое состояние ракеты в полёте.</summary>
public sealed class CombatMissileSaveData
{
    /// <summary>Идентификатор цели.</summary>
    public int TargetId { get; set; }

    /// <summary>Индекс пусковой установки.</summary>
    public int LauncherIndex { get; set; }

    /// <summary>Идентификатор чертежа ракеты (для проверки совместимости).</summary>
    public string? WeaponId { get; set; }

    /// <summary>Боевая часть ракеты.</summary>
    public double Damage { get; set; }

    /// <summary>Доля пробоя щита 0..1.</summary>
    public double ShieldBleedFraction { get; set; }

    /// <summary>Базовая точность 0..1.</summary>
    public double BaseAccuracy { get; set; }

    /// <summary>Оставшееся время полёта, секунды.</summary>
    public double FlightTimeRemaining { get; set; }

    /// <summary>Полное время полёта, секунды.</summary>
    public double TotalFlightTime { get; set; }
}
