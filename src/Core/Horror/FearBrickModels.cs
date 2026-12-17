using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Horror;

/// <summary>
/// Входные данные одного тика модуля «Страх и кирпичи».
/// </summary>
/// <remarks>
/// Все поля — чистые данные; время задаётся игровым тиком <see cref="Tick"/> и (для первого
/// вызова) шагом <see cref="DeltaSeconds"/>. Системные часы не используются.
/// </remarks>
public sealed class FearBrickInput
{
    /// <summary>Игровой тик/секунда; отрицательные значения приводятся к 0.</summary>
    public long Tick { get; init; }

    /// <summary>Шаг времени для первого вызова, секунды (по умолчанию 1).</summary>
    public double DeltaSeconds { get; init; } = 1.0;

    /// <summary>Идентификатор игрока/пилота (входит в сид спавна).</summary>
    public ulong PlayerId { get; init; }

    /// <summary>Дополнительная соль сида (например, номер эпизода/сцены).</summary>
    public ulong SeedSalt { get; init; }

    /// <summary>Текущая стадия хоррорной встречи или <see langword="null"/>.</summary>
    public HorrorEncounterStage? EncounterStage { get; init; }

    /// <summary>Дистанция до угрозы 0..1 (0 — вплотную, 1 — далеко).</summary>
    public double EncounterDistance01 { get; init; } = 0.5;

    /// <summary>Уровень угрозы расы или <see langword="null"/> (по умолчанию серьёзная).</summary>
    public HorrorThreat? Threat { get; init; }

    /// <summary>Темнота вокруг 0..1.</summary>
    public double Darkness01 { get; init; }

    /// <summary>Активна ли гроза.</summary>
    public bool Storm { get; init; }

    /// <summary>Вспышка молнии в этом тике.</summary>
    public bool LightningFlash { get; init; }

    /// <summary>Скрип или резкий звук в этом тике.</summary>
    public bool SharpSound { get; init; }

    /// <summary>Игрок видит чудовище.</summary>
    public bool MonsterSeen { get; init; }

    /// <summary>Идёт погоня.</summary>
    public bool InChase { get; init; }

    /// <summary>Низкий рассудок.</summary>
    public bool LowSanity { get; init; }

    /// <summary>Число союзников/напарников рядом (отрицательные значения — 0).</summary>
    public int AllyCount { get; init; }

    /// <summary>Напарник активно поддерживает игрока.</summary>
    public bool CoopSupport { get; init; }

    /// <summary>Игрок находится в безопасной зоне.</summary>
    public bool InSafeZone { get; init; }

    /// <summary>Есть источник света.</summary>
    public bool HasLight { get; init; }

    /// <summary>Игрок избегает смотреть в глаза угрозе.</summary>
    public bool AvoidsEyeContact { get; init; }

    /// <summary>Действует успокоительное.</summary>
    public bool SedativeActive { get; init; }

    /// <summary>Игрок в укрытии.</summary>
    public bool InCover { get; init; }
}

/// <summary>
/// Спецификация спавна одного кирпича с физическими параметрами (чистые данные).
/// </summary>
/// <remarks>
/// Координаты локальные относительно игрока: X — вправо, Y — вверх от уровня ног,
/// Z — вперёд, метры. Скорости — м/с, угловые скорости — рад/с. Ориентация — единичный
/// кватернион. Все значения нормализуются в <see cref="Clamped"/>.
/// </remarks>
public sealed class BrickSpawnSpec
{
    /// <summary>Стандартная длина кирпича, метры.</summary>
    public const double StandardLengthM = 0.25;

    /// <summary>Стандартная ширина кирпича, метры.</summary>
    public const double StandardWidthM = 0.12;

    /// <summary>Стандартная высота кирпича, метры.</summary>
    public const double StandardHeightM = 0.065;

    /// <summary>Стабильный идентификатор кирпича в мире/эпизоде.</summary>
    public ulong BrickId { get; set; }

    /// <summary>Идентификатор эпизода испуга.</summary>
    public ulong EpisodeId { get; set; }

    /// <summary>Идентификатор игрока, породившего кирпич.</summary>
    public ulong PlayerId { get; set; }

    /// <summary>Игровой тик спавна.</summary>
    public long SpawnTick { get; set; }

    /// <summary>Игровой тик деспавна (включительно: при tick ≥ DespawnTick кирпич удаляется).</summary>
    public long DespawnTick { get; set; }

    /// <summary>Тип кирпича.</summary>
    public BrickKind Kind { get; set; }

    /// <summary>Причина спавна.</summary>
    public BrickSpawnCause Cause { get; set; }

    /// <summary>Производный сид кирпича (для шума/вариаций).</summary>
    public ulong Seed { get; set; }

    /// <summary>Длина кирпича, метры (0.15..0.4).</summary>
    public double LengthM { get; set; }

    /// <summary>Ширина кирпича, метры (0.08..0.2).</summary>
    public double WidthM { get; set; }

    /// <summary>Высота кирпича, метры (0.04..0.12).</summary>
    public double HeightM { get; set; }

    /// <summary>Плотность материала, кг/м³ (900..2600).</summary>
    public double DensityKgM3 { get; set; }

    /// <summary>Масса кирпича, кг (1.0..6.0).</summary>
    public double MassKg { get; set; }

    /// <summary>Локальная координата X относительно игрока, метры.</summary>
    public double LocalX { get; set; }

    /// <summary>Локальная координата Y (вверх от ног), метры.</summary>
    public double LocalY { get; set; }

    /// <summary>Локальная координата Z относительно игрока, метры.</summary>
    public double LocalZ { get; set; }

    /// <summary>Начальная скорость по X, м/с.</summary>
    public double VelocityX { get; set; }

    /// <summary>Начальная скорость по Y (вверх), м/с.</summary>
    public double VelocityY { get; set; }

    /// <summary>Начальная скорость по Z, м/с.</summary>
    public double VelocityZ { get; set; }

    /// <summary>Угловая скорость вокруг X, рад/с.</summary>
    public double AngularVelocityX { get; set; }

    /// <summary>Угловая скорость вокруг Y, рад/с.</summary>
    public double AngularVelocityY { get; set; }

    /// <summary>Угловая скорость вокруг Z, рад/с.</summary>
    public double AngularVelocityZ { get; set; }

    /// <summary>Компонента X единичного кватерниона ориентации.</summary>
    public double OrientationX { get; set; }

    /// <summary>Компонента Y единичного кватерниона ориентации.</summary>
    public double OrientationY { get; set; }

    /// <summary>Компонента Z единичного кватерниона ориентации.</summary>
    public double OrientationZ { get; set; }

    /// <summary>Компонента W единичного кватерниона ориентации.</summary>
    public double OrientationW { get; set; } = 1.0;

    /// <summary>Коэффициент трения покоя/скольжения (0.55..0.9).</summary>
    public double Friction { get; set; }

    /// <summary>Коэффициент упругости (0.08..0.35).</summary>
    public double Restitution { get; set; }

    /// <summary>Срок жизни, секунды (10..45).</summary>
    public double LifetimeSeconds { get; set; }

    /// <summary>Объём кирпича, м³.</summary>
    [JsonIgnore]
    public double VolumeM3 => LengthM * WidthM * HeightM;

    /// <summary>
    /// Возвращает нормализованную копию спецификации с конечными значениями в допустимых пределах.
    /// </summary>
    public BrickSpawnSpec Clamped()
    {
        BrickKind kind = Enum.IsDefined(typeof(BrickKind), Kind) ? Kind : BrickKind.Standard;
        BrickSpawnCause cause = Enum.IsDefined(typeof(BrickSpawnCause), Cause) ? Cause : BrickSpawnCause.TerrifiedThreshold;
        long spawnTick = SpawnTick < 0 ? 0 : SpawnTick;
        double lifetime = Finite(LifetimeSeconds, 25.0, 10.0, 45.0);
        long despawnTick = DespawnTick <= spawnTick ? spawnTick + (long)Math.Ceiling(lifetime) : DespawnTick;

        double length = Finite(LengthM, StandardLengthM, 0.15, 0.4);
        double width = Finite(WidthM, StandardWidthM, 0.08, 0.2);
        double height = Finite(HeightM, StandardHeightM, 0.04, 0.12);
        double density = Finite(DensityKgM3, 1800.0, 900.0, 2600.0);
        double mass = Finite(MassKg, (length * width * height) * density, 1.0, 6.0);

        double qx = Finite(OrientationX, 0.0, -1.0, 1.0);
        double qy = Finite(OrientationY, 0.0, -1.0, 1.0);
        double qz = Finite(OrientationZ, 0.0, -1.0, 1.0);
        double qw = Finite(OrientationW, 1.0, -1.0, 1.0);
        double norm = Math.Sqrt((qx * qx) + (qy * qy) + (qz * qz) + (qw * qw));
        if (norm < 1e-9)
        {
            qx = 0.0;
            qy = 0.0;
            qz = 0.0;
            qw = 1.0;
        }
        else
        {
            qx /= norm;
            qy /= norm;
            qz /= norm;
            qw /= norm;
        }

        return new BrickSpawnSpec
        {
            BrickId = BrickId,
            EpisodeId = EpisodeId,
            PlayerId = PlayerId,
            SpawnTick = spawnTick,
            DespawnTick = despawnTick,
            Kind = kind,
            Cause = cause,
            Seed = Seed,
            LengthM = length,
            WidthM = width,
            HeightM = height,
            DensityKgM3 = density,
            MassKg = mass,
            LocalX = Finite(LocalX, 0.0, -2.0, 2.0),
            LocalY = Finite(LocalY, 0.05, 0.0, 1.0),
            LocalZ = Finite(LocalZ, 0.0, -2.0, 2.0),
            VelocityX = Finite(VelocityX, 0.0, -25.0, 25.0),
            VelocityY = Finite(VelocityY, 1.5, -5.0, 8.0),
            VelocityZ = Finite(VelocityZ, 0.0, -25.0, 25.0),
            AngularVelocityX = Finite(AngularVelocityX, 0.0, -40.0, 40.0),
            AngularVelocityY = Finite(AngularVelocityY, 0.0, -40.0, 40.0),
            AngularVelocityZ = Finite(AngularVelocityZ, 0.0, -40.0, 40.0),
            OrientationX = qx,
            OrientationY = qy,
            OrientationZ = qz,
            OrientationW = qw,
            Friction = Finite(Friction, 0.72, 0.55, 0.9),
            Restitution = Finite(Restitution, 0.18, 0.08, 0.35),
            LifetimeSeconds = lifetime,
        };
    }

    private static double Finite(double value, double fallback, double min, double max)
    {
        double safe = double.IsFinite(value) ? value : fallback;
        return Math.Clamp(safe, min, max);
    }
}

/// <summary>Нарративные данные «кирпичного» события (для UI/звука/TTS/дневника/СМИ).</summary>
public sealed class FearBrickNarrative
{
    /// <summary>Включён ли цензурный (мягкий) вариант текстов.</summary>
    public bool Censored { get; init; }

    /// <summary>Текст субтитра.</summary>
    public string Subtitle { get; init; } = string.Empty;

    /// <summary>Текст для озвучки TTS.</summary>
    public string TtsText { get; init; } = string.Empty;

    /// <summary>Текст тоста HUD.</summary>
    public string Toast { get; init; } = string.Empty;

    /// <summary>Запись бортового дневника.</summary>
    public string DiaryEntry { get; init; } = string.Empty;

    /// <summary>Заголовок СМИ/жёлтой прессы.</summary>
    public string MediaHeadline { get; init; } = string.Empty;

    /// <summary>Реакция питомца.</summary>
    public string PetReaction { get; init; } = string.Empty;

    /// <summary>Реплика кооп-напарника.</summary>
    public string CoopReaction { get; init; } = string.Empty;

    /// <summary>Идентификатор достижения или пустая строка.</summary>
    public string AchievementId { get; init; } = string.Empty;

    /// <summary>Текст достижения или пустая строка.</summary>
    public string AchievementText { get; init; } = string.Empty;

    /// <summary>Идентификатор звукового события.</summary>
    public string SoundCue { get; init; } = string.Empty;

    /// <summary>Идентификатор визуального эффекта.</summary>
    public string VisualCue { get; init; } = string.Empty;

    /// <summary>Лор-крючок (отсылка к «Футураме» как шутка, без цитат).</summary>
    public string LoreHook { get; init; } = string.Empty;
}

/// <summary>Результат одного тика <see cref="FearBrickDirector"/>.</summary>
public sealed class FearBrickTickResult
{
    /// <summary>Обработанный игровой тик.</summary>
    public long Tick { get; init; }

    /// <summary>Фактически прошедший шаг времени, секунды.</summary>
    public double DeltaSeconds { get; init; }

    /// <summary>Идентификатор игрока.</summary>
    public ulong PlayerId { get; init; }

    /// <summary>Значение страха 0..100 после тика.</summary>
    public double FearValue { get; init; }

    /// <summary>Стадия страха после тика.</summary>
    public FearLevel Level { get; init; }

    /// <summary>Стадия страха до тика.</summary>
    public FearLevel PreviousLevel { get; init; }

    /// <summary>Сменилась ли стадия страха на этом тике.</summary>
    public bool LevelChanged { get; init; }

    /// <summary>Игрок в безопасной зоне.</summary>
    public bool InSafeZone { get; init; }

    /// <summary>Дрожь 0..100.</summary>
    public int TremorPercent { get; init; }

    /// <summary>Частота дыхания, вдохов/мин (12..40).</summary>
    public int BreathPerMinute { get; init; }

    /// <summary>Уровень шума от дрожи/дыхания 0..1 (привлекает внимание).</summary>
    public double AttentionNoise01 { get; init; }

    /// <summary>Шум достаточно громкий, чтобы привлечь внимание (≥ 0.35).</summary>
    public bool AttractsAttention { get; init; }

    /// <summary>Активные драйверы страха в этом тике.</summary>
    public FearDriverKind Drivers { get; init; }

    /// <summary>Активные модификаторы страха в этом тике.</summary>
    public FearModifierKind Modifiers { get; init; }

    /// <summary>Порождённые за тик кирпичи.</summary>
    public IReadOnlyList<BrickSpawnSpec> SpawnedBricks { get; init; } = Array.Empty<BrickSpawnSpec>();

    /// <summary>Идентификаторы удалённых по сроку жизни кирпичей.</summary>
    public IReadOnlyList<ulong> DespawnedBrickIds { get; init; } = Array.Empty<ulong>();

    /// <summary>Число активных кирпичей после тика.</summary>
    public int ActiveBrickCount { get; init; }

    /// <summary>Текущий активный эпизод или 0.</summary>
    public ulong EpisodeId { get; init; }

    /// <summary>Число всплесков в текущем эпизоде.</summary>
    public int EpisodeBurstCount { get; init; }

    /// <summary>Активна ли серия панических всплесков.</summary>
    public bool PanicSeriesActive { get; init; }

    /// <summary>Нарративные данные, если на тике был всплеск; иначе <see langword="null"/>.</summary>
    public FearBrickNarrative? Narrative { get; init; }
}

/// <summary>Данные подобранного кирпича (без реализации инвентаря).</summary>
public sealed class BrickPickup
{
    /// <summary>Идентификатор подобранного кирпича.</summary>
    public ulong BrickId { get; init; }

    /// <summary>Идентификатор игрока, подобравшего кирпич.</summary>
    public ulong PlayerId { get; init; }

    /// <summary>Игровой тик подбора.</summary>
    public long PickedUpAtTick { get; init; }

    /// <summary>Тип кирпича.</summary>
    public BrickKind Kind { get; init; }

    /// <summary>Масса, кг.</summary>
    public double MassKg { get; init; }

    /// <summary>Тег материала для будущего крафта/инвентаря.</summary>
    public string MaterialTag { get; init; } = string.Empty;

    /// <summary>Количество единиц материала.</summary>
    public int MaterialUnits { get; init; }

    /// <summary>Можно ли бросить кирпич.</summary>
    public bool CanThrow { get; init; }

    /// <summary>Начальная скорость броска, м/с.</summary>
    public double ThrowSpeedMps { get; init; }

    /// <summary>Описание предмета.</summary>
    public string Description { get; init; } = string.Empty;
}

/// <summary>Результат применения подобранного кирпича (данные без инвентаря).</summary>
public sealed class BrickUseResult
{
    /// <summary>Успешно ли применение.</summary>
    public bool Success { get; init; }

    /// <summary>Способ применения.</summary>
    public BrickUseKind Use { get; init; }

    /// <summary>Тип кирпича.</summary>
    public BrickKind Kind { get; init; }

    /// <summary>Скорость броска, м/с (для <see cref="BrickUseKind.Throw"/>).</summary>
    public double ThrowSpeedMps { get; init; }

    /// <summary>Вертикальная составляющая броска, м/с.</summary>
    public double ThrowUpSpeedMps { get; init; }

    /// <summary>Получено единиц материала (для <see cref="BrickUseKind.Material"/>).</summary>
    public int MaterialUnits { get; init; }

    /// <summary>Тег материала.</summary>
    public string MaterialTag { get; init; } = string.Empty;

    /// <summary>Культуронезависимое описание результата.</summary>
    public string Text { get; init; } = string.Empty;
}
