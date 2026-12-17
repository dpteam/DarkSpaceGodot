using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Npc.Sleep;

/// <summary>Пороги и тайминги детектора крика (чистые данные, без аудиоустройств).</summary>
public sealed class ShoutThresholds
{
    /// <summary>Минимальная абсолютная громкость крика 0…1.</summary>
    public float MinShoutLevel01 { get; set; } = 0.35f;

    /// <summary>Минимальная длительность удержания крика, секунды.</summary>
    public float MinShoutDurationSeconds { get; set; } = 0.35f;

    /// <summary>Превышение над откалиброванным фоном, необходимое для крика.</summary>
    public float LevelAboveNoise01 { get; set; } = 0.18f;

    /// <summary>Длительность калибровки фонового шума, секунды.</summary>
    public float CalibrationSeconds { get; set; } = 1.5f;

    /// <summary>Верхний предел оценки фонового шума 0…1.</summary>
    public float MaxNoiseFloor01 { get; set; } = 0.35f;

    /// <summary>Гистерезис: насколько уровень должен упасть ниже порога, чтобы считаться «тихо», 0…1.</summary>
    public float Hysteresis01 { get; set; } = 0.04f;

    /// <summary>Порог «слишком тихо»: ниже него уровень считается тишиной (Idle), 0…1.</summary>
    public float TooQuietFloor01 { get; set; } = 0.05f;

    /// <summary>Антидребезг/кулдаун между детекциями, секунды.</summary>
    public float CooldownSeconds { get; set; } = 0.75f;

    /// <summary>Эталонные пороги по умолчанию (новый экземпляр).</summary>
    public static ShoutThresholds Default => new();

    /// <summary>
    /// Эффективный порог громкости с учётом фона: максимум абсолютного порога и фон + запас.
    /// </summary>
    /// <param name="noiseFloor01">Оценка фонового шума 0…1.</param>
    public float EffectiveThreshold01(float noiseFloor01)
    {
        float noise = float.IsFinite(noiseFloor01) ? Math.Clamp(noiseFloor01, 0.0f, 1.0f) : 0.0f;
        float threshold = MathF.Max(MinShoutLevel01, noise + LevelAboveNoise01);
        return Math.Clamp(threshold, 0.02f, 0.98f);
    }

    /// <summary>Нормализует пороги в допустимые диапазоны (NaN/∞ → значения по умолчанию).</summary>
    public void Normalize()
    {
        MinShoutLevel01 = Clamp(MinShoutLevel01, 0.05f, 0.95f, 0.35f);
        MinShoutDurationSeconds = Clamp(MinShoutDurationSeconds, 0.05f, 5.0f, 0.35f);
        LevelAboveNoise01 = Clamp(LevelAboveNoise01, 0.02f, 0.8f, 0.18f);
        CalibrationSeconds = Clamp(CalibrationSeconds, 0.2f, 10.0f, 1.5f);
        MaxNoiseFloor01 = Clamp(MaxNoiseFloor01, 0.05f, 0.8f, 0.35f);
        Hysteresis01 = Clamp(Hysteresis01, 0.0f, 0.3f, 0.04f);
        TooQuietFloor01 = Clamp(TooQuietFloor01, 0.0f, 0.4f, 0.05f);
        CooldownSeconds = Clamp(CooldownSeconds, 0.0f, 10.0f, 0.75f);
        if (TooQuietFloor01 >= MinShoutLevel01)
        {
            TooQuietFloor01 = MathF.Max(0.0f, MinShoutLevel01 * 0.5f);
        }
    }

    /// <summary>Создаёт нормализованную копию порогов.</summary>
    public ShoutThresholds Clone()
    {
        var copy = new ShoutThresholds
        {
            MinShoutLevel01 = MinShoutLevel01,
            MinShoutDurationSeconds = MinShoutDurationSeconds,
            LevelAboveNoise01 = LevelAboveNoise01,
            CalibrationSeconds = CalibrationSeconds,
            MaxNoiseFloor01 = MaxNoiseFloor01,
            Hysteresis01 = Hysteresis01,
            TooQuietFloor01 = TooQuietFloor01,
            CooldownSeconds = CooldownSeconds,
        };
        copy.Normalize();
        return copy;
    }

    /// <summary>Копирует значения из другого экземпляра и нормализует.</summary>
    /// <param name="other">Источник; <see langword="null"/> → значения по умолчанию.</param>
    public void CopyFrom(ShoutThresholds? other)
    {
        if (other is null)
        {
            MinShoutLevel01 = 0.35f;
            MinShoutDurationSeconds = 0.35f;
            LevelAboveNoise01 = 0.18f;
            CalibrationSeconds = 1.5f;
            MaxNoiseFloor01 = 0.35f;
            Hysteresis01 = 0.04f;
            TooQuietFloor01 = 0.05f;
            CooldownSeconds = 0.75f;
            return;
        }

        MinShoutLevel01 = other.MinShoutLevel01;
        MinShoutDurationSeconds = other.MinShoutDurationSeconds;
        LevelAboveNoise01 = other.LevelAboveNoise01;
        CalibrationSeconds = other.CalibrationSeconds;
        MaxNoiseFloor01 = other.MaxNoiseFloor01;
        Hysteresis01 = other.Hysteresis01;
        TooQuietFloor01 = other.TooQuietFloor01;
        CooldownSeconds = other.CooldownSeconds;
    }

    private static float Clamp(float value, float min, float max, float fallback)
    {
        if (!float.IsFinite(value))
        {
            return fallback;
        }

        return Math.Clamp(value, min, max);
    }
}

/// <summary>Статус детектора крика на текущем кадре/выборке.</summary>
public enum ShoutDetectorStatus
{
    /// <summary>Тишина или кулдаун/калибровка.</summary>
    Idle = 0,

    /// <summary>Звук есть, но слишком тихий для крика.</summary>
    TooQuiet = 1,

    /// <summary>Громко, идёт набор длительности (крик ещё не подтверждён).</summary>
    Shouting = 2,

    /// <summary>Крик подтверждён (громкость + длительность), сработал кулдаун.</summary>
    Detected = 3,
}

/// <summary>
/// Чистый детерминированный детектор крика: принимает поток уровней громкости 0…1 или
/// кадровые сэмплы от представления (микрофон/fallback-кнопка), калибрует фон, проверяет
/// порог и длительность, держит антидребезг/кулдаун. Реального аудио и Godot в ядре нет.
/// </summary>
public sealed class MicrophoneShoutDetector
{
    private double _calibrationSum;
    private double _calibrationTime;
    private float _calibrationPeak;
    private float _peakDuringShout;

    /// <summary>Создаёт детектор с заданными порогами.</summary>
    /// <param name="thresholds">Пороги (копируются; <see langword="null"/> → по умолчанию).</param>
    /// <param name="enabled">Включён ли детектор.</param>
    public MicrophoneShoutDetector(ShoutThresholds? thresholds = null, bool enabled = true)
    {
        Thresholds = new ShoutThresholds();
        Thresholds.CopyFrom(thresholds);
        Thresholds.Normalize();
        Enabled = enabled;
        Status = ShoutDetectorStatus.Idle;
    }

    /// <summary>Активные пороги (нормализованные).</summary>
    public ShoutThresholds Thresholds { get; private set; }

    /// <summary>Включён ли детектор (выключенный всегда возвращает <see cref="ShoutDetectorStatus.Idle"/>).</summary>
    public bool Enabled { get; private set; }

    /// <summary>Текущий статус.</summary>
    public ShoutDetectorStatus Status { get; private set; }

    /// <summary>Оценка фонового шума 0…1.</summary>
    public float NoiseFloor01 { get; private set; }

    /// <summary>Была ли выполнена калибровка.</summary>
    public bool IsCalibrated { get; private set; }

    /// <summary>Идёт ли калибровка.</summary>
    public bool IsCalibrating { get; private set; }

    /// <summary>Последний поданный уровень 0…1.</summary>
    public float LastLevel01 { get; private set; }

    /// <summary>Пик последнего подтверждённого крика 0…1.</summary>
    public float LastPeak01 { get; private set; }

    /// <summary>Накопленная длительность текущего громкого участка, секунды.</summary>
    public float ShoutSeconds { get; private set; }

    /// <summary>Остаток кулдауна, секунды.</summary>
    public float CooldownRemaining { get; private set; }

    /// <summary>Остаток калибровки, секунды.</summary>
    public float CalibrationRemaining { get; private set; }

    /// <summary>Сколько секунд длился последний подтверждённый крик.</summary>
    public float LastDetectedDurationSeconds { get; private set; }

    /// <summary>Сколько раз крик был подтверждён.</summary>
    public int DetectionCount { get; private set; }

    /// <summary>Эффективный порог с учётом фона.</summary>
    public float DynamicThreshold01 => Thresholds.EffectiveThreshold01(NoiseFloor01);

    /// <summary>Применяет настройки микрофона (вкл/выкл и пороги).</summary>
    /// <param name="settings">Настройки; <see langword="null"/> → значения по умолчанию.</param>
    public void ApplySettings(NpcSleepSettings? settings)
    {
        if (settings is null)
        {
            Enabled = false;
            Thresholds = new ShoutThresholds();
            return;
        }

        Enabled = settings.MicrophoneEnabled;
        Thresholds = new ShoutThresholds();
        Thresholds.CopyFrom(settings.Shout);
        Thresholds.Normalize();
        if (!Enabled)
        {
            Status = ShoutDetectorStatus.Idle;
            ShoutSeconds = 0.0f;
        }
    }

    /// <summary>Настраивает детектор напрямую.</summary>
    /// <param name="enabled">Включён ли.</param>
    /// <param name="thresholds">Пороги (необязательно).</param>
    public void Configure(bool enabled, ShoutThresholds? thresholds = null)
    {
        Enabled = enabled;
        if (thresholds is not null)
        {
            Thresholds = thresholds.Clone();
        }

        if (!enabled)
        {
            Status = ShoutDetectorStatus.Idle;
            ShoutSeconds = 0.0f;
        }
    }

    /// <summary>Запускает калибровку фонового шума на <see cref="ShoutThresholds.CalibrationSeconds"/>.</summary>
    public void BeginCalibration()
    {
        IsCalibrating = true;
        IsCalibrated = false;
        CalibrationRemaining = Math.Clamp(Thresholds.CalibrationSeconds, 0.2f, 10.0f);
        _calibrationSum = 0.0;
        _calibrationTime = 0.0;
        _calibrationPeak = 0.0f;
        ShoutSeconds = 0.0f;
        Status = ShoutDetectorStatus.Idle;
    }

    /// <summary>
    /// Подаёт один уровень громкости 0…1 и шаг времени. Возвращает статус после обработки.
    /// </summary>
    /// <param name="level01">Уровень громкости 0…1 (NaN/∞ → 0).</param>
    /// <param name="dtSeconds">Шаг времени, секунды (неположительный игнорируется).</param>
    public ShoutDetectorStatus FeedLevel(double level01, double dtSeconds)
    {
        if (!Enabled)
        {
            Status = ShoutDetectorStatus.Idle;
            return Status;
        }

        float level = float.IsFinite((float)level01) ? Math.Clamp((float)level01, 0.0f, 1.0f) : 0.0f;
        if (!double.IsFinite(dtSeconds) || dtSeconds <= 0.0)
        {
            return Status;
        }

        double dt = Math.Min(dtSeconds, 0.5);
        LastLevel01 = level;
        if (IsCalibrating)
        {
            _calibrationSum += level * dt;
            _calibrationTime += dt;
            if (level > _calibrationPeak)
            {
                _calibrationPeak = level;
            }

            CalibrationRemaining -= (float)dt;
            if (CalibrationRemaining <= 0.0f)
            {
                double mean = _calibrationTime > 0.0 ? _calibrationSum / _calibrationTime : 0.0;
                double estimate = 0.5 * mean + 0.5 * _calibrationPeak;
                NoiseFloor01 = Math.Clamp((float)estimate, 0.0f, Thresholds.MaxNoiseFloor01);
                IsCalibrating = false;
                IsCalibrated = true;
                CalibrationRemaining = 0.0f;
            }

            Status = ShoutDetectorStatus.Idle;
            return Status;
        }

        if (CooldownRemaining > 0.0f)
        {
            CooldownRemaining = MathF.Max(0.0f, CooldownRemaining - (float)dt);
            ShoutSeconds = 0.0f;
            _peakDuringShout = 0.0f;
            Status = ShoutDetectorStatus.Idle;
            return Status;
        }

        float threshold = DynamicThreshold01;
        bool active = level >= threshold;
        if (active)
        {
            ShoutSeconds = MathF.Min(Thresholds.MinShoutDurationSeconds + 1.0f, ShoutSeconds + (float)dt);
            if (level > _peakDuringShout)
            {
                _peakDuringShout = level;
            }
        }
        else
        {
            // Мягкое затухание: короткая пауза между слогами не сбрасывает крик мгновенно.
            ShoutSeconds = MathF.Max(0.0f, ShoutSeconds - ((float)dt * 2.0f));
            if (ShoutSeconds <= 0.0f)
            {
                _peakDuringShout = 0.0f;
            }
        }

        if (active && ShoutSeconds >= Thresholds.MinShoutDurationSeconds)
        {
            LastPeak01 = _peakDuringShout;
            LastDetectedDurationSeconds = ShoutSeconds;
            DetectionCount = Math.Clamp(DetectionCount + 1, 0, int.MaxValue);
            CooldownRemaining = Thresholds.CooldownSeconds;
            ShoutSeconds = 0.0f;
            _peakDuringShout = 0.0f;
            Status = ShoutDetectorStatus.Detected;
            return Status;
        }

        if (ShoutSeconds > 0.0f)
        {
            Status = ShoutDetectorStatus.Shouting;
            return Status;
        }

        if (level >= Thresholds.TooQuietFloor01 && level < threshold - Thresholds.Hysteresis01)
        {
            Status = ShoutDetectorStatus.TooQuiet;
            return Status;
        }

        if (level >= threshold)
        {
            // Уровень выше порога, но длительность ещё нулевая (не должно случаться после active-ветки).
            Status = ShoutDetectorStatus.Shouting;
            return Status;
        }

        Status = ShoutDetectorStatus.Idle;
        return Status;
    }

    /// <summary>
    /// Подаёт кадр моно-сэмплов (например, PCM -1…1): вычисляет RMS-уровень и передаёт в
    /// <see cref="FeedLevel"/>.
    /// </summary>
    /// <param name="samples">Моно-сэмплы кадра.</param>
    /// <param name="dtSeconds">Длительность кадра, секунды.</param>
    public ShoutDetectorStatus FeedFrame(ReadOnlySpan<float> samples, double dtSeconds)
        => FeedLevel(ComputeRmsLevel(samples), dtSeconds);

    /// <summary>Вычисляет RMS-уровень 0…1 по моно-сэмплам (NaN/∞ игнорируются как 0).</summary>
    /// <param name="samples">Моно-сэмплы.</param>
    public static float ComputeRmsLevel(ReadOnlySpan<float> samples)
    {
        if (samples.Length == 0)
        {
            return 0.0f;
        }

        double sum = 0.0;
        for (int i = 0; i < samples.Length; i++)
        {
            float sample = samples[i];
            if (!float.IsFinite(sample))
            {
                continue;
            }

            double value = Math.Clamp(sample, -1.0f, 1.0f);
            sum += value * value;
        }

        double rms = Math.Sqrt(sum / samples.Length);
        return (float)Math.Clamp(rms, 0.0, 1.0);
    }

    /// <summary>Сигнал альтернативного «крика» кнопкой/клавишей без микрофона.</summary>
    /// <param name="thresholds">Пороги (необязательно).</param>
    /// <returns>Пик 0…1 и длительность, гарантированно проходящие проверку крика.</returns>
    public static (float Peak01, float DurationSeconds) FallbackShout(ShoutThresholds? thresholds = null)
    {
        ShoutThresholds limits = thresholds?.Clone() ?? new ShoutThresholds();
        float peak = Math.Clamp(MathF.Max(0.62f, limits.MinShoutLevel01 + 0.20f), 0.0f, 1.0f);
        float duration = MathF.Max(0.45f, limits.MinShoutDurationSeconds + 0.15f);
        return (peak, duration);
    }

    /// <summary>Имитирует подтверждённый «крик» кнопкой (fallback), выставляя кулдаун и счётчики.</summary>
    /// <param name="thresholds">Пороги (необязательно).</param>
    /// <returns><see cref="ShoutDetectorStatus.Detected"/>.</returns>
    public ShoutDetectorStatus TriggerFallbackShout(ShoutThresholds? thresholds = null)
    {
        (float peak, float duration) = FallbackShout(thresholds ?? Thresholds);
        LastPeak01 = peak;
        LastDetectedDurationSeconds = duration;
        LastLevel01 = peak;
        DetectionCount = Math.Clamp(DetectionCount + 1, 0, int.MaxValue);
        CooldownRemaining = Thresholds.CooldownSeconds;
        ShoutSeconds = 0.0f;
        _peakDuringShout = 0.0f;
        Status = ShoutDetectorStatus.Detected;
        return Status;
    }

    /// <summary>Сбрасывает детектор (уровни, кулдаун, калибровку), сохраняя настройки.</summary>
    public void Reset()
    {
        Status = ShoutDetectorStatus.Idle;
        IsCalibrating = false;
        IsCalibrated = false;
        NoiseFloor01 = 0.0f;
        LastLevel01 = 0.0f;
        LastPeak01 = 0.0f;
        LastDetectedDurationSeconds = 0.0f;
        ShoutSeconds = 0.0f;
        CooldownRemaining = 0.0f;
        CalibrationRemaining = 0.0f;
        DetectionCount = 0;
        _calibrationSum = 0.0;
        _calibrationTime = 0.0;
        _calibrationPeak = 0.0f;
        _peakDuringShout = 0.0f;
    }
}

/// <summary>
/// Пользовательские настройки модуля сна/микрофона (<c>user://npc_sleep.json</c>).
/// Отдельный файл, чтобы не конфликтовать с <c>settings.json</c> и <c>SettingsPanel</c>.
/// </summary>
public sealed class NpcSleepSettings
{
    /// <summary>Текущая версия схемы.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальная длина имени устройства.</summary>
    public const int MaxDeviceNameLength = 64;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Версия схемы.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Включён ли захват микрофона (по умолчанию выключен — opt-in, приватность).</summary>
    public bool MicrophoneEnabled { get; set; }

    /// <summary>Разрешена ли кнопка/клавиша «Крик» без микрофона (fallback).</summary>
    public bool FallbackShoutEnabled { get; set; } = true;

    /// <summary>Имя устройства ввода (<c>Default</c> — системное по умолчанию).</summary>
    public string MicrophoneDevice { get; set; } = "Default";

    /// <summary>Пороги детектора крика.</summary>
    public ShoutThresholds Shout { get; set; } = new();

    /// <summary>Нормализует настройки (null/битые значения → дефолты и клампы).</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        MicrophoneDevice = string.IsNullOrWhiteSpace(MicrophoneDevice)
            ? "Default"
            : (MicrophoneDevice.Trim().Length <= MaxDeviceNameLength
                ? MicrophoneDevice.Trim()
                : MicrophoneDevice.Trim()[..MaxDeviceNameLength]);
        Shout ??= new ShoutThresholds();
        Shout.Normalize();
    }

    /// <summary>Создаёт нормализованную копию настроек.</summary>
    public NpcSleepSettings Clone()
    {
        var copy = new NpcSleepSettings
        {
            SchemaVersion = CurrentSchemaVersion,
            MicrophoneEnabled = MicrophoneEnabled,
            FallbackShoutEnabled = FallbackShoutEnabled,
            MicrophoneDevice = MicrophoneDevice,
            Shout = Shout?.Clone() ?? new ShoutThresholds(),
        };
        copy.Normalize();
        return copy;
    }

    /// <summary>Сериализует настройки в JSON camelCase.</summary>
    public string ToJson()
    {
        Normalize();
        return JsonSerializer.Serialize(this, JsonOptions);
    }

    /// <summary>Разбирает и нормализует JSON настроек.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static NpcSleepSettings FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустые настройки сна NPC.");
        }

        try
        {
            NpcSleepSettings? settings = JsonSerializer.Deserialize<NpcSleepSettings>(json, JsonOptions);
            if (settings is null)
            {
                throw new InvalidDataException("Настройки сна NPC не содержат состояния.");
            }

            if (settings.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы настроек сна NPC: {settings.SchemaVersion}."));
            }

            settings.Normalize();
            return settings;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Настройки сна NPC повреждены.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Настройки сна NPC имеют неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON настроек без исключения.</summary>
    /// <param name="json">JSON.</param>
    /// <param name="settings">Нормализованные настройки или <see langword="null"/> при ошибке.</param>
    public static bool TryFromJson(string? json, out NpcSleepSettings? settings)
    {
        settings = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            settings = FromJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentNullException)
        {
            return false;
        }
    }
}
