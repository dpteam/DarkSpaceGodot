using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Horror;

/// <summary>Описание типа кирпича: размеры, плотность, трение, материал и текст.</summary>
public sealed class BrickKindDefinition
{
    /// <summary>Тип кирпича.</summary>
    public BrickKind Kind { get; init; }

    /// <summary>Слаг типа.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Отображаемое название.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Длина, метры.</summary>
    public double LengthM { get; init; }

    /// <summary>Ширина, метры.</summary>
    public double WidthM { get; init; }

    /// <summary>Высота, метры.</summary>
    public double HeightM { get; init; }

    /// <summary>Плотность, кг/м³.</summary>
    public double DensityKgM3 { get; init; }

    /// <summary>Номинальное трение.</summary>
    public double Friction { get; init; }

    /// <summary>Номинальная упругость.</summary>
    public double Restitution { get; init; }

    /// <summary>Тег материала.</summary>
    public string MaterialTag { get; init; } = string.Empty;

    /// <summary>Количество единиц материала при разборе.</summary>
    public int MaterialUnits { get; init; }

    /// <summary>Описание предмета.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Объём, м³.</summary>
    public double VolumeM3 => LengthM * WidthM * HeightM;

    /// <summary>Номинальная масса, кг.</summary>
    public double NominalMassKg => VolumeM3 * DensityKgM3;
}

/// <summary>Каталог типов кирпичей и их материалов.</summary>
public static class BrickCatalog
{
    private static readonly BrickKindDefinition[] Definitions =
    {
        new()
        {
            Kind = BrickKind.Standard,
            Id = "standard",
            DisplayName = "Кирпич обыкновенный",
            LengthM = BrickSpawnSpec.StandardLengthM,
            WidthM = BrickSpawnSpec.StandardWidthM,
            HeightM = BrickSpawnSpec.StandardHeightM,
            DensityKgM3 = 1800.0,
            Friction = 0.72,
            Restitution = 0.18,
            MaterialTag = "brick",
            MaterialUnits = 1,
            Description = "Классический строительный кирпич, выпавший из пилота в трудную минуту.",
        },
        new()
        {
            Kind = BrickKind.Hollow,
            Id = "hollow",
            DisplayName = "Кирпич пустотелый",
            LengthM = BrickSpawnSpec.StandardLengthM,
            WidthM = BrickSpawnSpec.StandardWidthM,
            HeightM = BrickSpawnSpec.StandardHeightM,
            DensityKgM3 = 1200.0,
            Friction = 0.68,
            Restitution = 0.22,
            MaterialTag = "brick_hollow",
            MaterialUnits = 1,
            Description = "Легче обычного: внутри пустота, как в плане побега от чудовища.",
        },
        new()
        {
            Kind = BrickKind.Clay,
            Id = "clay",
            DisplayName = "Кирпич глиняный",
            LengthM = 0.24,
            WidthM = 0.115,
            HeightM = 0.06,
            DensityKgM3 = 1900.0,
            Friction = 0.78,
            Restitution = 0.14,
            MaterialTag = "clay",
            MaterialUnits = 1,
            Description = "Пахнет глиной и древними страхами.",
        },
        new()
        {
            Kind = BrickKind.Reinforced,
            Id = "reinforced",
            DisplayName = "Кирпич армированный",
            LengthM = 0.25,
            WidthM = 0.125,
            HeightM = 0.07,
            DensityKgM3 = 2200.0,
            Friction = 0.82,
            Restitution = 0.12,
            MaterialTag = "brick_reinforced",
            MaterialUnits = 2,
            Description = "Тяжёлый кирпич с арматурой. Бросать тяжело, но убедительно.",
        },
    };

    /// <summary>Все определения типов кирпичей в фиксированном порядке.</summary>
    public static IReadOnlyList<BrickKindDefinition> All => Definitions;

    /// <summary>Возвращает определение типа кирпича (неизвестный тип — обычный кирпич).</summary>
    /// <param name="kind">Тип кирпича.</param>
    public static BrickKindDefinition Get(BrickKind kind)
    {
        for (int i = 0; i < Definitions.Length; i++)
        {
            if (Definitions[i].Kind == kind)
            {
                return Definitions[i];
            }
        }

        return Definitions[0];
    }

    /// <summary>Ищет определение по слагу; <see langword="null"/>, если не найдено.</summary>
    /// <param name="id">Слаг типа.</param>
    public static BrickKindDefinition? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        for (int i = 0; i < Definitions.Length; i++)
        {
            if (string.Equals(Definitions[i].Id, id, StringComparison.Ordinal))
            {
                return Definitions[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Детерминированно выбирает тип кирпича по промилле 0..999:
    /// Standard 700, Hollow 120, Clay 120, Reinforced 60.
    /// </summary>
    /// <param name="permille">Значение 0..999 (вне диапазона приводится по модулю).</param>
    public static BrickKind Pick(int permille)
    {
        int roll = ((permille % 1000) + 1000) % 1000;
        if (roll < 700)
        {
            return BrickKind.Standard;
        }

        if (roll < 820)
        {
            return BrickKind.Hollow;
        }

        return roll < 940 ? BrickKind.Clay : BrickKind.Reinforced;
    }
}

/// <summary>Параметры запроса генерации всплеска кирпичей.</summary>
public sealed class BrickSpawnRequest
{
    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Идентификатор игрока.</summary>
    public ulong PlayerId { get; init; }

    /// <summary>Игровой тик спавна (отрицательные значения приводятся к 0).</summary>
    public long Tick { get; init; }

    /// <summary>Соль сида.</summary>
    public ulong SeedSalt { get; init; }

    /// <summary>Идентификатор эпизода.</summary>
    public ulong EpisodeId { get; init; }

    /// <summary>Причина всплеска.</summary>
    public BrickSpawnCause Cause { get; init; }

    /// <summary>Стадия страха на момент всплеска.</summary>
    public FearLevel Level { get; init; } = FearLevel.Panic;

    /// <summary>Нормированный страх 0..1.</summary>
    public double Fear01 { get; init; } = 1.0;

    /// <summary>Нормированная угроза 0..1.</summary>
    public double Threat01 { get; init; } = 0.5;

    /// <summary>Желаемое число кирпичей (клампится 1..12).</summary>
    public int RequestedCount { get; init; } = 1;
}

/// <summary>
/// Детерминированный генератор <see cref="BrickSpawnSpec"/> с физически осмысленными параметрами.
/// </summary>
/// <remarks>
/// <para>
/// Результат зависит от <c>(worldSeed, playerId, tick, seedSalt, index)</c>, стадии страха,
/// нормированной угрозы и числа кирпичей. Для каждого кирпича используется собственный поток
/// <see cref="DeterministicRandom"/>; системный ГПСЧ не применяется.
/// </para>
/// <para>
/// Параметры подобраны в разумных пределах: кирпич ~0.25×0.12×0.065 м, масса ~2–5 кг,
/// начальная скорость вверх 0.8–4.0 м/с, в стороны 0.15–2.2 м/с, угловая скорость 1–12 рад/с,
/// трение 0.55–0.9, упругость 0.08–0.35, срок жизни 10–45 с.
/// </para>
/// </remarks>
public static class BrickSpawnGenerator
{
    private const double TwoPi = 2.0 * Math.PI;
    private const double MinMassKg = 1.0;
    private const double MaxMassKg = 6.0;
    private const double MinUpSpeed = 0.8;
    private const double MaxUpSpeed = 4.0;
    private const double MinHorizontalSpeed = 0.15;
    private const double MaxHorizontalSpeed = 2.2;
    private const double MinAngularSpeed = 1.0;
    private const double MaxAngularSpeed = 12.0;
    private const double MinLifetimeSeconds = 10.0;
    private const double MaxLifetimeSeconds = 45.0;

    /// <summary>Максимальное число кирпичей, генерируемых за один вызов.</summary>
    public const int MaxRequestedCount = 12;

    /// <summary>Генерирует детерминированный список спецификаций кирпичей для всплеска.</summary>
    /// <param name="request">Параметры всплеска.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    public static List<BrickSpawnSpec> Generate(BrickSpawnRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        int count = Math.Clamp(request.RequestedCount, 1, MaxRequestedCount);
        long tick = request.Tick < 0 ? 0 : request.Tick;
        double fear01 = FearBrickRules.Safe01(request.Fear01);
        double threat01 = FearBrickRules.Safe01(request.Threat01);
        FearLevel level = Enum.IsDefined(typeof(FearLevel), request.Level) ? request.Level : FearLevel.Panic;
        BrickSpawnCause cause = Enum.IsDefined(typeof(BrickSpawnCause), request.Cause)
            ? request.Cause
            : BrickSpawnCause.TerrifiedThreshold;
        bool panic = level == FearLevel.Panic;

        ulong tickSeed = FearBrickSeeds.For(request.WorldSeed, request.PlayerId, tick, request.SeedSalt);
        ulong burstSeed = FearBrickSeeds.ForPurpose(tickSeed, FearBrickSeeds.PurposeBurst);
        var result = new List<BrickSpawnSpec>(count);

        for (int i = 0; i < count; i++)
        {
            ulong brickSeed = FearBrickSeeds.ForBrick(burstSeed, i);

            // Разные назначения не должны давать одинаковые сиды даже теоретически.
            brickSeed = FearBrickSeeds.Mix(brickSeed ^ FearBrickSeeds.PurposeBrick);
            var rng = new DeterministicRandom(brickSeed);

            BrickKind kind = BrickCatalog.Pick(rng.NextInt(1000));
            BrickKindDefinition def = BrickCatalog.Get(kind);

            double density = def.DensityKgM3 * (0.97 + (0.06 * rng.NextDouble()));
            double mass = Math.Clamp((def.LengthM * def.WidthM * def.HeightM * density), MinMassKg, MaxMassKg);

            double spawnAngle = TwoPi * rng.NextDouble();
            double lateralRadius = 0.08 + (0.27 * rng.NextDouble() * (0.6 + (0.4 * threat01)));
            double localX = Math.Cos(spawnAngle) * lateralRadius;
            double localZ = Math.Sin(spawnAngle) * lateralRadius;
            double localY = 0.02 + (0.16 * rng.NextDouble());

            double yaw = TwoPi * rng.NextDouble();
            double pitch = (rng.NextDouble() - 0.5) * 0.8;
            double roll = (rng.NextDouble() - 0.5) * 0.8;
            QuaternionFromEuler(pitch, yaw, roll, out double qx, out double qy, out double qz, out double qw);

            double upBase = 1.6 + (0.9 * fear01);
            double up = upBase * (panic ? 1.2 : 1.0) * (0.85 + (0.3 * rng.NextDouble()));
            up = Math.Clamp(up, MinUpSpeed, MaxUpSpeed);

            double horizontalBase = (0.4 + (0.8 * fear01)) * (0.75 + (0.5 * threat01));
            double horizontalSpeed = horizontalBase * (0.75 + (0.5 * rng.NextDouble()));
            horizontalSpeed = Math.Clamp(horizontalSpeed, MinHorizontalSpeed, MaxHorizontalSpeed);
            double horizontalAngle = TwoPi * rng.NextDouble();
            double velocityX = Math.Cos(horizontalAngle) * horizontalSpeed;
            double velocityZ = Math.Sin(horizontalAngle) * horizontalSpeed;

            double axisX = rng.NextDouble() - 0.5;
            double axisY = rng.NextDouble() - 0.5;
            double axisZ = rng.NextDouble() - 0.5;
            double axisNorm = Math.Sqrt((axisX * axisX) + (axisY * axisY) + (axisZ * axisZ));
            if (axisNorm < 1e-9)
            {
                axisX = 1.0;
                axisY = 0.0;
                axisZ = 0.0;
                axisNorm = 1.0;
            }

            axisX /= axisNorm;
            axisY /= axisNorm;
            axisZ /= axisNorm;
            double angularMagnitude = (2.5 + (7.0 * fear01)) * (0.8 + (0.4 * rng.NextDouble()));
            angularMagnitude = Math.Clamp(angularMagnitude, MinAngularSpeed, MaxAngularSpeed);

            double friction = Math.Clamp(def.Friction + ((rng.NextDouble() - 0.5) * 0.08), 0.55, 0.9);
            double restitution = Math.Clamp(def.Restitution + ((rng.NextDouble() - 0.5) * 0.06), 0.08, 0.35);

            double lifetimeBase = 20.0 + (20.0 * fear01);
            double lifetime = lifetimeBase * (panic ? 0.85 : 1.0) * (0.9 + (0.2 * rng.NextDouble()));
            lifetime = Math.Clamp(lifetime, MinLifetimeSeconds, MaxLifetimeSeconds);
            long despawnTick = tick + (long)Math.Ceiling(lifetime);

            ulong brickId = NextUniqueId(brickSeed, result);
            result.Add(new BrickSpawnSpec
            {
                BrickId = brickId,
                EpisodeId = request.EpisodeId,
                PlayerId = request.PlayerId,
                SpawnTick = tick,
                DespawnTick = despawnTick,
                Kind = kind,
                Cause = cause,
                Seed = brickSeed,
                LengthM = def.LengthM,
                WidthM = def.WidthM,
                HeightM = def.HeightM,
                DensityKgM3 = density,
                MassKg = mass,
                LocalX = localX,
                LocalY = localY,
                LocalZ = localZ,
                VelocityX = velocityX,
                VelocityY = up,
                VelocityZ = velocityZ,
                AngularVelocityX = axisX * angularMagnitude,
                AngularVelocityY = axisY * angularMagnitude,
                AngularVelocityZ = axisZ * angularMagnitude,
                OrientationX = qx,
                OrientationY = qy,
                OrientationZ = qz,
                OrientationW = qw,
                Friction = friction,
                Restitution = restitution,
                LifetimeSeconds = lifetime,
            });
        }

        return result;
    }

    private static ulong NextUniqueId(ulong brickSeed, List<BrickSpawnSpec> existing)
    {
        ulong id = FearBrickSeeds.Mix(brickSeed ^ 0xD1B54A32D192ED03UL);
        if (id == 0UL)
        {
            id = 1UL;
        }

        while (ContainsId(existing, id))
        {
            id = FearBrickSeeds.Mix(id + 0x9E3779B97F4A7C15UL);
            if (id == 0UL)
            {
                id = 1UL;
            }
        }

        return id;
    }

    private static bool ContainsId(List<BrickSpawnSpec> specs, ulong id)
    {
        for (int i = 0; i < specs.Count; i++)
        {
            if (specs[i].BrickId == id)
            {
                return true;
            }
        }

        return false;
    }

    private static void QuaternionFromEuler(
        double pitch,
        double yaw,
        double roll,
        out double x,
        out double y,
        out double z,
        out double w)
    {
        double cr = Math.Cos(roll * 0.5);
        double sr = Math.Sin(roll * 0.5);
        double cp = Math.Cos(pitch * 0.5);
        double sp = Math.Sin(pitch * 0.5);
        double cy = Math.Cos(yaw * 0.5);
        double sy = Math.Sin(yaw * 0.5);

        x = (sr * cp * cy) - (cr * sp * sy);
        y = (cr * sp * cy) + (sr * cp * sy);
        z = (cr * cp * sy) - (sr * sp * cy);
        w = (cr * cp * cy) + (sr * sp * sy);

        double norm = Math.Sqrt((x * x) + (y * y) + (z * z) + (w * w));
        if (norm > 1e-12)
        {
            x /= norm;
            y /= norm;
            z /= norm;
            w /= norm;
        }
        else
        {
            x = 0.0;
            y = 0.0;
            z = 0.0;
            w = 1.0;
        }
    }
}

/// <summary>
/// Правила подбора/использования кирпичей как данных (без инвентаря и физики движка).
/// </summary>
public static class BrickPickupRules
{
    private const double MinThrowSpeedMps = 3.5;
    private const double MaxThrowSpeedMps = 8.5;
    private const double ThrowUpFactor = 0.35;

    /// <summary>Создаёт данные подобранного кирпича по спецификации.</summary>
    /// <param name="spec">Спецификация кирпича.</param>
    /// <param name="playerId">Идентификатор игрока.</param>
    /// <param name="tick">Игровой тик подбора.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="spec"/> равен <see langword="null"/>.</exception>
    public static BrickPickup CreatePickup(BrickSpawnSpec spec, ulong playerId, long tick)
    {
        ArgumentNullException.ThrowIfNull(spec);
        BrickSpawnSpec clamped = spec.Clamped();
        BrickKindDefinition def = BrickCatalog.Get(clamped.Kind);
        double throwSpeed = Math.Clamp(9.5 - clamped.MassKg, MinThrowSpeedMps, MaxThrowSpeedMps);
        return new BrickPickup
        {
            BrickId = clamped.BrickId,
            PlayerId = playerId,
            PickedUpAtTick = tick < 0 ? 0 : tick,
            Kind = clamped.Kind,
            MassKg = clamped.MassKg,
            MaterialTag = def.MaterialTag,
            MaterialUnits = def.MaterialUnits,
            CanThrow = true,
            ThrowSpeedMps = throwSpeed,
            Description = def.Description,
        };
    }

    /// <summary>Применяет подобранный кирпич выбранным способом (данные результата).</summary>
    /// <param name="pickup">Подобранный кирпич.</param>
    /// <param name="use">Способ применения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="pickup"/> равен <see langword="null"/>.</exception>
    public static BrickUseResult Use(BrickPickup pickup, BrickUseKind use)
    {
        ArgumentNullException.ThrowIfNull(pickup);
        if (!Enum.IsDefined(typeof(BrickUseKind), use))
        {
            return new BrickUseResult
            {
                Success = false,
                Use = use,
                Kind = pickup.Kind,
                Text = "Неизвестный способ использования кирпича.",
            };
        }

        switch (use)
        {
            case BrickUseKind.Throw:
                return new BrickUseResult
                {
                    Success = pickup.CanThrow,
                    Use = use,
                    Kind = pickup.Kind,
                    ThrowSpeedMps = pickup.CanThrow ? pickup.ThrowSpeedMps : 0.0,
                    ThrowUpSpeedMps = pickup.CanThrow ? pickup.ThrowSpeedMps * ThrowUpFactor : 0.0,
                    MaterialTag = pickup.MaterialTag,
                    Text = pickup.CanThrow
                        ? $"Кирпич {pickup.Kind} брошен со скоростью "
                            + pickup.ThrowSpeedMps.ToString("0.0", CultureInfo.InvariantCulture)
                            + " м/с."
                        : "Этот кирпич слишком тяжёл для броска.",
                };
            case BrickUseKind.Material:
                return new BrickUseResult
                {
                    Success = true,
                    Use = use,
                    Kind = pickup.Kind,
                    MaterialUnits = pickup.MaterialUnits,
                    MaterialTag = pickup.MaterialTag,
                    Text = $"Кирпич разобран на материал {pickup.MaterialTag} ({pickup.MaterialUnits} ед.).",
                };
            default:
                return new BrickUseResult
                {
                    Success = true,
                    Use = use,
                    Kind = pickup.Kind,
                    MaterialTag = pickup.MaterialTag,
                    Text = "Кирпич занял почётное место в каюте.",
                };
        }
    }
}
