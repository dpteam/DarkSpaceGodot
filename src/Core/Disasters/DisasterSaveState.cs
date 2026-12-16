using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Disasters;

/// <summary>
/// Сохраняемое состояние подсистемы бедствий «Течи» Phase 0 (data-only DTO для будущего сейва/снимка).
/// </summary>
/// <remarks>
/// JSON сериализуется в camelCase с инвариантной культурой средствами System.Text.Json.
/// Схема модуля версионируется отдельно от <c>SimulationSnapshot</c> и <c>SaveGame</c>;
/// в <c>WorldSimulation</c>/снимок/сеть Phase 0 не интегрируется.
/// </remarks>
public sealed class DisasterSaveState
{
    /// <summary>Текущая версия схемы модуля бедствий.</summary>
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
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента каталога на момент сохранения.</summary>
    public int ContentVersion { get; set; } = 1;

    /// <summary>Версия правил/формул подсистемы на момент сохранения.</summary>
    public int RulesetVersion { get; set; } = 1;

    /// <summary>Номер следующего шага симуляции.</summary>
    public long Tick { get; set; }

    /// <summary>Суммарное игровое время, секунды.</summary>
    public double ElapsedSeconds { get; set; }

    /// <summary>Следующий идентификатор экземпляра бедствия.</summary>
    public long NextInstanceId { get; set; } = 1;

    /// <summary>Сколько бедствий было запущено.</summary>
    public long SpawnCount { get; set; }

    /// <summary>Сколько бедствий было завершено.</summary>
    public long ResolvedCount { get; set; }

    /// <summary>Сколько раз отдавался приказ об эвакуации.</summary>
    public int EvacuationsOrdered { get; set; }

    /// <summary>Статус корабля на момент сохранения (при восстановлении пересчитывается по корпусу).</summary>
    public ShipStatus Status { get; set; }

    /// <summary>Секунда, с которой директору разрешён следующий штатный запуск.</summary>
    public double NextSpawnAllowedSecond { get; set; }

    /// <summary>Тип последнего запущенного бедствия (если было).</summary>
    public DisasterKind? LastSpawnedKind { get; set; }

    /// <summary>Тепло реактора 0..100.</summary>
    public double ReactorHeat { get; set; }

    /// <summary>Мощность реактора 0..100.</summary>
    public double ReactorPower { get; set; }

    /// <summary>Реактор заглушен.</summary>
    public bool ReactorScrammed { get; set; }

    /// <summary>Уровень гравитации 0..100.</summary>
    public double GravityLevel { get; set; }

    /// <summary>Остаток перезапуска гравитации, секунды.</summary>
    public double GravityRestartRemainingSeconds { get; set; }

    /// <summary>Остаток кулдауна сброса тепла, секунды.</summary>
    public double HeatDumpCooldownRemaining { get; set; }

    /// <summary>Последнее показание дозиметрии.</summary>
    public double LastDosimetryReading { get; set; }

    /// <summary>Тик последней дозиметрии (−1 — не проводилась).</summary>
    public long LastDosimetryTick { get; set; } = -1;

    /// <summary>Отсеки корабля (по одному на каждый из 6 отсеков).</summary>
    public List<CompartmentSaveData>? Compartments { get; set; } = new();

    /// <summary>Активные и телеграфируемые бедствия.</summary>
    public List<DisasterInstanceSaveData>? ActiveDisasters { get; set; } = new();

    /// <summary>Кулдауны типов бедствий (только ненулевые/актуальные).</summary>
    public List<DisasterCooldownSaveData>? Cooldowns { get; set; } = new();

    /// <summary>Сериализует состояние в JSON camelCase (инвариантная культура).</summary>
    /// <param name="state">Состояние подсистемы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(DisasterSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Разбирает JSON состояния; при повреждении бросает <see cref="InvalidDataException"/>.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит объекта состояния.</exception>
    public static DisasterSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение подсистемы бедствий.");
        }

        try
        {
            DisasterSaveState? state = JsonSerializer.Deserialize<DisasterSaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение подсистемы бедствий не содержит состояния.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение подсистемы бедствий повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение подсистемы бедствий имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON состояния без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out DisasterSaveState? state)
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

    /// <summary>DTO состояния отсека.</summary>
    public sealed class CompartmentSaveData
    {
        /// <summary>Отсек.</summary>
        public ShipCompartmentKind Kind { get; set; }

        /// <summary>Целостность 0..100.</summary>
        public double Integrity { get; set; }

        /// <summary>Давление 0..100.</summary>
        public double Pressure { get; set; }

        /// <summary>Кислород 0..100.</summary>
        public double Oxygen { get; set; }

        /// <summary>Температура 0..150 °C.</summary>
        public double Temperature { get; set; }

        /// <summary>Радиация 0..100.</summary>
        public double Radiation { get; set; }

        /// <summary>Пожар 0..100.</summary>
        public double Fire { get; set; }

        /// <summary>Отсек перекрыт.</summary>
        public bool Sealed { get; set; }

        /// <summary>Остаток экранирования после дозиметрии, секунды.</summary>
        public double ShieldingRemainingSeconds { get; set; }
    }

    /// <summary>DTO активного/телеграфируемого экземпляра бедствия.</summary>
    public sealed class DisasterInstanceSaveData
    {
        /// <summary>Идентификатор экземпляра.</summary>
        public long InstanceId { get; set; }

        /// <summary>Тип бедствия.</summary>
        public DisasterKind Kind { get; set; }

        /// <summary>Тяжесть.</summary>
        public DisasterSeverity Severity { get; set; }

        /// <summary>Основной отсек.</summary>
        public ShipCompartmentKind Compartment { get; set; }

        /// <summary>Источник запуска.</summary>
        public DisasterSource Source { get; set; }

        /// <summary>Фаза жизни.</summary>
        public DisasterPhase Phase { get; set; }

        /// <summary>Тик запуска.</summary>
        public long StartedAtTick { get; set; }

        /// <summary>Игровая секунда запуска.</summary>
        public double StartedAtSecond { get; set; }

        /// <summary>Остаток телеграфа, секунды.</summary>
        public double TelegraphRemainingSeconds { get; set; }

        /// <summary>Время в активной фазе, секунды.</summary>
        public double ElapsedSeconds { get; set; }

        /// <summary>Прогресс локализации 0..1.</summary>
        public double ContainmentProgress { get; set; }

        /// <summary>Ступень эскалации 0..2.</summary>
        public int EscalationStage { get; set; }

        /// <summary>Сработала ли цепочка экземпляра.</summary>
        public bool ChainFired { get; set; }

        /// <summary>Было ли объявлено событие телеграфа.</summary>
        public bool Announced { get; set; }

        /// <summary>Остаток до следующего удара метеоритного обстрела, секунды.</summary>
        public double ImpactTimerSeconds { get; set; }

        /// <summary>Номер последнего удара метеоритного обстрела.</summary>
        public int ImpactIndex { get; set; }
    }

    /// <summary>DTO кулдауна типа бедствия.</summary>
    public sealed class DisasterCooldownSaveData
    {
        /// <summary>Тип бедствия.</summary>
        public DisasterKind Kind { get; set; }

        /// <summary>Секунда, до которой действует кулдаун.</summary>
        public double CooldownUntilSecond { get; set; }
    }
}
