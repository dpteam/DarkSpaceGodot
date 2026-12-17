using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.CosmicEvents;

/// <summary>
/// Контракт последствий космического события для будущей интеграции с A-Life, экономикой,
/// орбитами, населением, репутацией, лутом и границами.
/// </summary>
/// <remarks>
/// <para>
/// Phase 0 только вычисляет и валидирует данные; ни один из этих эффектов не применяется к
/// <c>WorldSimulation</c>, рынку, орбитам или снимку мира. Значения — детерминированные
/// производные от сида события и каталога, поэтому интеграция сможет воспроизвести их один в один.
/// </para>
/// <para>
/// Поля, соответствующие отсутствующим в <see cref="Kinds"/> видам, остаются нулевыми/пустыми.
/// </para>
/// </remarks>
public sealed record CosmicEventConsequence
{
    /// <summary>Максимальный индекс товара (17 товаров рынка, 0..16).</summary>
    public const int MaxCommodityIndex = 16;

    /// <summary>Максимальный индекс фракции (4 фракции, 0..3).</summary>
    public const int MaxFactionIndex = 3;

    /// <summary>Идентификатор события.</summary>
    public required ulong EventId { get; init; }

    /// <summary>Виды последствий события.</summary>
    public required CosmicEventConsequenceKind Kinds { get; init; }

    /// <summary>Индекс затронутого тела или −1.</summary>
    public int BodyIndex { get; init; } = -1;

    /// <summary>Изменение большой полуоси орбиты, а.е.</summary>
    public double OrbitSemiMajorAxisDeltaAu { get; init; }

    /// <summary>Изменение эксцентриситета орбиты.</summary>
    public double OrbitEccentricityDelta { get; init; }

    /// <summary>Изменение массы, масс Солнца.</summary>
    public double MassDeltaSolarMasses { get; init; }

    /// <summary>Скачок цены, промилле (положительный — дороже).</summary>
    public int PriceShockPermille { get; init; }

    /// <summary>Индекс товара, на который действует скачок цены.</summary>
    public int AffectedCommodityId { get; init; } = -1;

    /// <summary>Изменение населения, условные жители.</summary>
    public int PopulationDelta { get; init; }

    /// <summary>Изменение репутации у фракции, −1000..1000.</summary>
    public int ReputationDelta { get; init; }

    /// <summary>Индекс затронутой фракции или −1.</summary>
    public int AffectedFactionIndex { get; init; } = -1;

    /// <summary>Стоимость лута на месте события, кредиты.</summary>
    public long LootCredits { get; init; }

    /// <summary>Радиус опасной зоны, а.е.</summary>
    public double DangerRadiusAu { get; init; }

    /// <summary>Меняются ли границы/контроль.</summary>
    public bool BoundaryChanged { get; init; }

    /// <summary>Длительность потери сигнала, игровые секунды.</summary>
    public long SignalLossSeconds { get; init; }

    /// <summary>Доза радиации на месте события, мЗв.</summary>
    public int RadiationDoseMilliSv { get; init; }

    /// <summary>Действует ли последствие заданного вида.</summary>
    /// <param name="kind">Вид последствия.</param>
    public bool Has(CosmicEventConsequenceKind kind) => (Kinds & kind) != 0;

    /// <summary>
    /// Строит детерминированный контракт последствий для события.
    /// </summary>
    /// <param name="instance">Событие.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    public static CosmicEventConsequence Build(CosmicEventInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        var random = new DeterministicRandom(
            CosmicEventSeeds.Mix(instance.Seed ^ CosmicEventSeeds.PurposeConsequence));
        CosmicEventConsequenceKind kinds = instance.Consequences;
        double energy = Math.Clamp(instance.EnergyMagnitude, 0.0, 1.0);
        var consequence = new CosmicEventConsequence
        {
            EventId = instance.Id,
            Kinds = kinds,
            BodyIndex = instance.Address.BodyIndex,
        };

        if ((kinds & CosmicEventConsequenceKind.OrbitShift) != 0)
        {
            consequence = consequence with
            {
                OrbitSemiMajorAxisDeltaAu = Math.Round(
                    random.NextDouble(-0.5, 0.5) * (0.5 + (energy * 0.5)),
                    6),
                OrbitEccentricityDelta = Math.Round(
                    random.NextDouble(-0.15, 0.15) * (0.5 + (energy * 0.5)),
                    6),
            };
        }

        if ((kinds & CosmicEventConsequenceKind.MassChange) != 0)
        {
            bool positive = instance.Kind is CosmicEventKind.BlackHoleMerger
                or CosmicEventKind.Supernova
                or CosmicEventKind.Hypernova
                or CosmicEventKind.StarCollision
                or CosmicEventKind.StarBirth;
            double magnitude = random.NextDouble(0.1, 10.0) * (0.5 + (energy * 0.5));
            consequence = consequence with
            {
                MassDeltaSolarMasses = Math.Round(positive ? magnitude : -magnitude, 6),
            };
        }

        if ((kinds & CosmicEventConsequenceKind.PriceShock) != 0)
        {
            consequence = consequence with
            {
                PriceShockPermille = random.NextInt(-500, 501),
                AffectedCommodityId = random.NextInt(0, MaxCommodityIndex + 1),
            };
        }

        if ((kinds & CosmicEventConsequenceKind.PopulationChange) != 0)
        {
            consequence = consequence with
            {
                PopulationDelta = random.NextInt(-10_000, 10_001),
            };
        }

        if ((kinds & CosmicEventConsequenceKind.ReputationShift) != 0)
        {
            consequence = consequence with
            {
                ReputationDelta = random.NextInt(-250, 251),
                AffectedFactionIndex = random.NextInt(0, MaxFactionIndex + 1),
            };
        }

        if ((kinds & CosmicEventConsequenceKind.Loot) != 0)
        {
            consequence = consequence with
            {
                LootCredits = random.NextLong(1_000L, 200_001L),
            };
        }

        if ((kinds & CosmicEventConsequenceKind.DangerZone) != 0)
        {
            consequence = consequence with
            {
                DangerRadiusAu = Math.Round(random.NextDouble(0.01, 10.0) * (0.25 + (energy * 0.75)), 6),
            };
        }

        if ((kinds & CosmicEventConsequenceKind.SignalLoss) != 0)
        {
            consequence = consequence with
            {
                SignalLossSeconds = random.NextLong(60L, 86_401L),
            };
        }

        if ((kinds & CosmicEventConsequenceKind.Radiation) != 0)
        {
            consequence = consequence with
            {
                RadiationDoseMilliSv = random.NextInt(1, 100_001),
            };
        }

        consequence = consequence with
        {
            BoundaryChanged = (kinds & CosmicEventConsequenceKind.BoundaryChange) != 0,
        };
        consequence.Validate();
        return consequence;
    }

    /// <summary>Проверяет диапазоны контракта последствий.</summary>
    /// <exception cref="ArgumentException">Если видов последствий нет.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если значения вне диапазонов.</exception>
    public void Validate()
    {
        if (Kinds == CosmicEventConsequenceKind.None)
        {
            throw new ArgumentException("Контракт последствий должен содержать хотя бы один вид.", nameof(Kinds));
        }

        if (BodyIndex < -1 || BodyIndex > CosmicEventAddress.MaxBodyIndex)
        {
            throw new ArgumentOutOfRangeException(nameof(BodyIndex), BodyIndex, "Индекс тела вне диапазона.");
        }

        if (!double.IsFinite(OrbitSemiMajorAxisDeltaAu) || Math.Abs(OrbitSemiMajorAxisDeltaAu) > 10.0)
        {
            throw new ArgumentOutOfRangeException(nameof(OrbitSemiMajorAxisDeltaAu), OrbitSemiMajorAxisDeltaAu, "Сдвиг орбиты вне диапазона.");
        }

        if (!double.IsFinite(OrbitEccentricityDelta) || Math.Abs(OrbitEccentricityDelta) > 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(OrbitEccentricityDelta), OrbitEccentricityDelta, "Сдвиг эксцентриситета вне диапазона.");
        }

        if (!double.IsFinite(MassDeltaSolarMasses) || Math.Abs(MassDeltaSolarMasses) > 100.0)
        {
            throw new ArgumentOutOfRangeException(nameof(MassDeltaSolarMasses), MassDeltaSolarMasses, "Изменение массы вне диапазона.");
        }

        if (PriceShockPermille is < -1000 or > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(PriceShockPermille), PriceShockPermille, "Скачок цены должен быть −1000..1000 промилле.");
        }

        if (AffectedCommodityId < -1 || AffectedCommodityId > MaxCommodityIndex)
        {
            throw new ArgumentOutOfRangeException(nameof(AffectedCommodityId), AffectedCommodityId, "Индекс товара вне диапазона.");
        }

        if (PopulationDelta is < -1_000_000 or > 1_000_000)
        {
            throw new ArgumentOutOfRangeException(nameof(PopulationDelta), PopulationDelta, "Изменение населения вне диапазона.");
        }

        if (ReputationDelta is < -1000 or > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(ReputationDelta), ReputationDelta, "Изменение репутации должно быть −1000..1000.");
        }

        if (AffectedFactionIndex < -1 || AffectedFactionIndex > MaxFactionIndex)
        {
            throw new ArgumentOutOfRangeException(nameof(AffectedFactionIndex), AffectedFactionIndex, "Индекс фракции вне диапазона.");
        }

        if (LootCredits is < 0 or > 10_000_000)
        {
            throw new ArgumentOutOfRangeException(nameof(LootCredits), LootCredits, "Лут вне диапазона кредитов.");
        }

        if (!double.IsFinite(DangerRadiusAu) || DangerRadiusAu < 0.0 || DangerRadiusAu > 100.0)
        {
            throw new ArgumentOutOfRangeException(nameof(DangerRadiusAu), DangerRadiusAu, "Радиус опасной зоны вне диапазона.");
        }

        if (SignalLossSeconds is < 0 or > 31_536_000)
        {
            throw new ArgumentOutOfRangeException(nameof(SignalLossSeconds), SignalLossSeconds, "Потеря сигнала вне диапазона.");
        }

        if (RadiationDoseMilliSv is < 0 or > 1_000_000)
        {
            throw new ArgumentOutOfRangeException(nameof(RadiationDoseMilliSv), RadiationDoseMilliSv, "Доза радиации вне диапазона.");
        }
    }
}
