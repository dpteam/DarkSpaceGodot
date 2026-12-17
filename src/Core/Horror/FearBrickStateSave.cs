using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Horror;

/// <summary>
/// Сохраняемое состояние модуля «Страх и кирпичи» (JSON schema 1, camelCase).
/// </summary>
/// <remarks>
/// <para>
/// Структурные повреждения (несовместимая версия схемы, отсутствие массива
/// <c>activeBricks</c>, <c>null</c>-элементы, нулевые или дублирующиеся идентификаторы
/// кирпичей, неизвестные значения перечислений, нечисловые/непустые повреждённые данные)
/// отвергаются с <see cref="InvalidDataException"/>; <see cref="TryFromJson"/> возвращает
/// <see langword="false"/> без исключения.
/// </para>
/// <para>
/// Числовые поля вне диапазонов, лишние/просроченные кирпичи и превышение лимитов
/// прижимаются/усекаются в <see cref="Clamped"/> и <see cref="Normalize"/>.
/// Сериализация культуронезависима (System.Text.Json, инвариантные числа).
/// </para>
/// </remarks>
public sealed class FearBrickStateSave
{
    /// <summary>Текущая версия схемы сохранения.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>Версия схемы сохранения.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Последний обработанный игровой тик.</summary>
    public long CurrentTick { get; set; }

    /// <summary>Был ли уже обработан хотя бы один тик.</summary>
    public bool HasProcessedTick { get; set; }

    /// <summary>Значение страха 0..100.</summary>
    public double FearValue { get; set; }

    /// <summary>Стадия страха.</summary>
    public FearLevel Level { get; set; }

    /// <summary>Идентификатор текущего эпизода или 0.</summary>
    public ulong ActiveEpisodeId { get; set; }

    /// <summary>Игровой тик старта текущего эпизода.</summary>
    public long EpisodeStartedTick { get; set; }

    /// <summary>Число всплесков в текущем эпизоде.</summary>
    public int EpisodeBurstCount { get; set; }

    /// <summary>Тик последнего запуска эпизода (−1 — не было).</summary>
    public long LastTerrifiedTriggerTick { get; set; } = -1;

    /// <summary>Тик последнего панического всплеска (−1 — не было).</summary>
    public long LastPanicBurstTick { get; set; } = -1;

    /// <summary>Сколько эпизодов запущено за всё время.</summary>
    public long TotalEpisodes { get; set; }

    /// <summary>Сколько панических всплесков выполнено.</summary>
    public long TotalPanicBursts { get; set; }

    /// <summary>Сколько кирпичей порождено за всё время.</summary>
    public long TotalBricksSpawned { get; set; }

    /// <summary>Активные кирпичи (обязательный массив в JSON).</summary>
    public List<BrickSpawnSpec>? ActiveBricks { get; set; }

    /// <summary>Создаёт сохраняемое состояние из рантайм-состояния.</summary>
    /// <param name="state">Рантайм-состояние.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static FearBrickStateSave Capture(FearBrickState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var bricks = new List<BrickSpawnSpec>();
        if (state.ActiveBricks is not null)
        {
            for (int i = 0; i < state.ActiveBricks.Count; i++)
            {
                BrickSpawnSpec? brick = state.ActiveBricks[i];
                if (brick is not null)
                {
                    bricks.Add(brick.Clamped());
                }
            }
        }

        return new FearBrickStateSave
        {
            SchemaVersion = CurrentSchemaVersion,
            WorldSeed = state.WorldSeed,
            CurrentTick = state.CurrentTick,
            HasProcessedTick = state.HasProcessedTick,
            FearValue = state.FearValue,
            Level = state.Level,
            ActiveEpisodeId = state.ActiveEpisodeId,
            EpisodeStartedTick = state.EpisodeStartedTick,
            EpisodeBurstCount = state.EpisodeBurstCount,
            LastTerrifiedTriggerTick = state.LastTerrifiedTriggerTick,
            LastPanicBurstTick = state.LastPanicBurstTick,
            TotalEpisodes = state.TotalEpisodes,
            TotalPanicBursts = state.TotalPanicBursts,
            TotalBricksSpawned = state.TotalBricksSpawned,
            ActiveBricks = bricks,
        };
    }

    /// <summary>Сериализует рантайм-состояние в нормализованный JSON schema 1.</summary>
    /// <param name="state">Рантайм-состояние.</param>
    /// <param name="settings">Настройки для клампов/лимитов или <see langword="null"/> — по умолчанию.</param>
    public static string ToJson(FearBrickState state, FearBrickSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return Capture(state.Clamped(settings)).ToJson();
    }

    /// <summary>Сериализует это состояние в JSON camelCase с проверкой структуры.</summary>
    /// <exception cref="InvalidDataException">Если состояние структурно повреждено.</exception>
    public string ToJson()
    {
        Validate();
        return JsonSerializer.Serialize(this, JsonOptions);
    }

    /// <summary>Разбирает JSON состояния; при повреждении бросает <see cref="InvalidDataException"/>.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson()"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или структурно невалиден.</exception>
    public static FearBrickStateSave FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение «Страха и кирпичей».");
        }

        FearBrickStateSave? state;
        try
        {
            state = JsonSerializer.Deserialize<FearBrickStateSave>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение «Страха и кирпичей» повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение «Страха и кирпичей» имеет неподдерживаемый формат.", ex);
        }

        if (state is null)
        {
            throw new InvalidDataException("Сохранение «Страха и кирпичей» не содержит состояния.");
        }

        state.Validate();
        return state;
    }

    /// <summary>Пытается разобрать JSON состояния без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран и структурно валиден.</returns>
    public static bool TryFromJson(string? json, out FearBrickStateSave? state)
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

    /// <summary>Проверяет структурную целостность состояния.</summary>
    /// <exception cref="InvalidDataException">Если состояние структурно повреждено.</exception>
    public void Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Несовместимая версия схемы сохранения «Страха и кирпичей»: {SchemaVersion}.");
        }

        if (ActiveBricks is null)
        {
            throw new InvalidDataException("Сохранение «Страха и кирпичей» должно содержать массив activeBricks.");
        }

        if (!Enum.IsDefined(typeof(FearLevel), Level))
        {
            throw new InvalidDataException("Недопустимая стадия страха в сохранении.");
        }

        if (!double.IsFinite(FearValue))
        {
            throw new InvalidDataException("Нечисловое значение страха в сохранении.");
        }

        var ids = new HashSet<ulong>();
        for (int i = 0; i < ActiveBricks.Count; i++)
        {
            BrickSpawnSpec? brick = ActiveBricks[i];
            if (brick is null)
            {
                throw new InvalidDataException("Пустая запись кирпича в сохранении.");
            }

            if (brick.BrickId == 0UL)
            {
                throw new InvalidDataException("Идентификатор кирпича в сохранении равен нулю.");
            }

            if (!ids.Add(brick.BrickId))
            {
                throw new InvalidDataException($"Дублирующийся идентификатор кирпича: {brick.BrickId}.");
            }

            if (!Enum.IsDefined(typeof(BrickKind), brick.Kind))
            {
                throw new InvalidDataException("Недопустимый тип кирпича в сохранении.");
            }

            if (!Enum.IsDefined(typeof(BrickSpawnCause), brick.Cause))
            {
                throw new InvalidDataException("Недопустимая причина спавна кирпича в сохранении.");
            }

            if (!IsFiniteSpec(brick))
            {
                throw new InvalidDataException("Нечисловые параметры кирпича в сохранении.");
            }
        }
    }

    /// <summary>Возвращает нормализованную копию сохранения с клампами и лимитами.</summary>
    /// <param name="settings">Настройки или <see langword="null"/> — по умолчанию.</param>
    public FearBrickStateSave Clamped(FearBrickSettings? settings = null)
    {
        FearBrickState state = Normalize(settings);
        return Capture(state);
    }

    /// <summary>
    /// Превращает сохранение в нормализованное рантайм-состояние (с клампами, лимитами,
    /// удалением просроченных/нулевых/дублирующихся кирпичей и согласованием стадии).
    /// </summary>
    /// <param name="settings">Настройки или <see langword="null"/> — по умолчанию.</param>
    public FearBrickState Normalize(FearBrickSettings? settings = null)
    {
        FearBrickSettings effective = (settings ?? FearBrickSettings.Default).Normalize();
        var bricks = new List<BrickSpawnSpec>();
        if (ActiveBricks is not null)
        {
            for (int i = 0; i < ActiveBricks.Count; i++)
            {
                BrickSpawnSpec? brick = ActiveBricks[i];
                if (brick is not null)
                {
                    bricks.Add(brick.Clamped());
                }
            }
        }

        var raw = new FearBrickState
        {
            WorldSeed = WorldSeed,
            CurrentTick = CurrentTick,
            HasProcessedTick = HasProcessedTick,
            FearValue = FearValue,
            Level = Level,
            ActiveEpisodeId = ActiveEpisodeId,
            EpisodeStartedTick = EpisodeStartedTick,
            EpisodeBurstCount = EpisodeBurstCount,
            LastTerrifiedTriggerTick = LastTerrifiedTriggerTick,
            LastPanicBurstTick = LastPanicBurstTick,
            TotalEpisodes = TotalEpisodes,
            TotalPanicBursts = TotalPanicBursts,
            TotalBricksSpawned = TotalBricksSpawned,
            ActiveBricks = bricks,
        };
        return raw.Normalize(effective);
    }

    private static bool IsFiniteSpec(BrickSpawnSpec brick)
        => double.IsFinite(brick.LengthM)
            && double.IsFinite(brick.WidthM)
            && double.IsFinite(brick.HeightM)
            && double.IsFinite(brick.DensityKgM3)
            && double.IsFinite(brick.MassKg)
            && double.IsFinite(brick.LocalX)
            && double.IsFinite(brick.LocalY)
            && double.IsFinite(brick.LocalZ)
            && double.IsFinite(brick.VelocityX)
            && double.IsFinite(brick.VelocityY)
            && double.IsFinite(brick.VelocityZ)
            && double.IsFinite(brick.AngularVelocityX)
            && double.IsFinite(brick.AngularVelocityY)
            && double.IsFinite(brick.AngularVelocityZ)
            && double.IsFinite(brick.OrientationX)
            && double.IsFinite(brick.OrientationY)
            && double.IsFinite(brick.OrientationZ)
            && double.IsFinite(brick.OrientationW)
            && double.IsFinite(brick.Friction)
            && double.IsFinite(brick.Restitution)
            && double.IsFinite(brick.LifetimeSeconds);
}
