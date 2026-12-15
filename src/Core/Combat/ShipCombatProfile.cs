using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Combat;

/// <summary>Чертёж оружия: дальность, сектор, расход энергии/тепла/боезапаса и точность.</summary>
/// <remarks>
/// Дальности задаются в условных единицах боевой сцены (Phase 0 не привязана к AU/км;
/// при интеграции в <c>WorldSimulation</c> единицы выбираются маппером).
/// </remarks>
public sealed record WeaponBlueprint
{
    /// <summary>Стабильный идентификатор оружия внутри профиля корабля.</summary>
    public required string Id { get; init; }

    /// <summary>Название оружия в лоре Dark Space.</summary>
    public required string Name { get; init; }

    /// <summary>Тип оружия.</summary>
    public required WeaponKind Kind { get; init; }

    /// <summary>Урон: за выстрел (импульс), в секунду (луч) или боевая часть ракеты.</summary>
    public required double Damage { get; init; }

    /// <summary>Минимальная дальность применения.</summary>
    public double MinRange { get; init; } = 0.0;

    /// <summary>Дальность начала падения урона/точности.</summary>
    public double OptimalRange { get; init; }

    /// <summary>Максимальная дальность применения.</summary>
    public double MaxRange { get; init; } = 1000.0;

    /// <summary>Половина угла сектора обстрела, градусы (0..180).</summary>
    public double FiringArcDegrees { get; init; } = 25.0;

    /// <summary>Кулдаун между выстрелами/пусками или повторным включением луча, секунды.</summary>
    public double CooldownSeconds { get; init; } = 0.5;

    /// <summary>Расход энергии WEP: за выстрел (импульс/ракета) или в секунду (луч).</summary>
    public double EnergyCost { get; init; }

    /// <summary>Нагрев: за выстрел (импульс/ракета) или в секунду (луч).</summary>
    public double HeatPerUse { get; init; }

    /// <summary>Ёмкость боезапаса; −1 — без боезапаса (энергетическое оружие).</summary>
    public int AmmoMax { get; init; } = -1;

    /// <summary>Базовая точность 0..1 до поправок на дистанцию, угол, уклонение и ECM.</summary>
    public double BaseAccuracy { get; init; } = 0.85;

    /// <summary>Доля урона и точности, теряемая на максимальной дальности (0..0.95).</summary>
    public double RangeFalloff { get; init; } = 0.0;

    /// <summary>Доля урона, проходящая сквозь щит независимо от его запаса (0..1).</summary>
    public double ShieldBleedFraction { get; init; } = 0.05;

    /// <summary>Скорость ракеты в условных единицах в секунду (только для пусковой установки).</summary>
    public double MissileSpeed { get; init; }

    /// <summary>Минимальное время полёта ракеты, секунды.</summary>
    public double MissileMinFlightSeconds { get; init; }

    /// <summary>Множитель урона и точности от дистанции.</summary>
    /// <param name="distance">Дистанция до цели.</param>
    /// <returns>1 до <see cref="OptimalRange"/>, линейно убывает до <c>1 − RangeFalloff</c> к <see cref="MaxRange"/>.</returns>
    public double RangeFactor(double distance)
    {
        if (distance <= OptimalRange || MaxRange <= OptimalRange)
        {
            return 1.0;
        }

        if (distance >= MaxRange)
        {
            return 1.0 - RangeFalloff;
        }

        double t = (distance - OptimalRange) / (MaxRange - OptimalRange);
        return 1.0 - (RangeFalloff * t);
    }

    /// <summary>Проверяет корректность чертежа оружия.</summary>
    /// <exception cref="InvalidOperationException">Если параметры оружия недопустимы.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id))
        {
            throw new InvalidOperationException("У оружия должен быть непустой Id.");
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new InvalidOperationException($"У оружия «{Id}» должно быть название.");
        }

        if (!Enum.IsDefined(Kind))
        {
            throw new InvalidOperationException($"У оружия «{Id}» неизвестный тип.");
        }

        RequireFinitePositive(Damage, "Damage", Id);
        RequireFiniteNonNegative(MinRange, "MinRange", Id);
        RequireFiniteNonNegative(OptimalRange, "OptimalRange", Id);
        RequireFinitePositive(MaxRange, "MaxRange", Id);
        if (MaxRange <= MinRange)
        {
            throw new InvalidOperationException($"У оружия «{Id}» MaxRange должен быть больше MinRange.");
        }

        if (OptimalRange < MinRange || OptimalRange > MaxRange)
        {
            throw new InvalidOperationException($"У оружия «{Id}» OptimalRange должен лежать в [MinRange; MaxRange].");
        }

        if (!double.IsFinite(FiringArcDegrees) || FiringArcDegrees <= 0.0 || FiringArcDegrees > 180.0)
        {
            throw new InvalidOperationException($"У оружия «{Id}» FiringArcDegrees должен быть в (0; 180].");
        }

        RequireFiniteNonNegative(CooldownSeconds, "CooldownSeconds", Id);
        RequireFiniteNonNegative(EnergyCost, "EnergyCost", Id);
        RequireFiniteNonNegative(HeatPerUse, "HeatPerUse", Id);
        if (AmmoMax < -1)
        {
            throw new InvalidOperationException($"У оружия «{Id}» AmmoMax должен быть ≥ −1.");
        }

        if (!double.IsFinite(BaseAccuracy) || BaseAccuracy <= 0.0 || BaseAccuracy > 1.0)
        {
            throw new InvalidOperationException($"У оружия «{Id}» BaseAccuracy должен быть в (0; 1].");
        }

        if (!double.IsFinite(RangeFalloff) || RangeFalloff < 0.0 || RangeFalloff > 0.95)
        {
            throw new InvalidOperationException($"У оружия «{Id}» RangeFalloff должен быть в [0; 0.95].");
        }

        if (!double.IsFinite(ShieldBleedFraction) || ShieldBleedFraction < 0.0 || ShieldBleedFraction > 1.0)
        {
            throw new InvalidOperationException($"У оружия «{Id}» ShieldBleedFraction должен быть в [0; 1].");
        }

        if (Kind == WeaponKind.MissileLauncher)
        {
            RequireFinitePositive(MissileSpeed, "MissileSpeed", Id);
            RequireFiniteNonNegative(MissileMinFlightSeconds, "MissileMinFlightSeconds", Id);
            if (AmmoMax <= 0)
            {
                throw new InvalidOperationException($"У ракетного оружия «{Id}» должен быть конечный боезапас.");
            }
        }
        else if (AmmoMax == 0)
        {
            throw new InvalidOperationException($"У энергетического оружия «{Id}» AmmoMax должен быть −1 или > 0.");
        }

        if (Kind == WeaponKind.BeamLaser && EnergyCost <= 0.0)
        {
            throw new InvalidOperationException($"У луча «{Id}» должен быть ненулевой расход энергии.");
        }
    }

    private static void RequireFinitePositive(double value, string name, string id)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            throw new InvalidOperationException($"У оружия «{id}» {name} должен быть положительным числом.");
        }
    }

    private static void RequireFiniteNonNegative(double value, string name, string id)
    {
        if (!double.IsFinite(value) || value < 0.0)
        {
            throw new InvalidOperationException($"У оружия «{id}» {name} не может быть отрицательным или NaN.");
        }
    }
}

/// <summary>Боевой профиль (чертёж) класса корабля: корпус, щиты, энергия, тепло, оружие и ECM.</summary>
public sealed record ShipCombatProfile
{
    /// <summary>Стабильный идентификатор профиля (используется в сохранении и каталоге).</summary>
    public required string Id { get; init; }

    /// <summary>Название корабля в лоре Dark Space.</summary>
    public required string Name { get; init; }

    /// <summary>Короткое описание корабля/роли.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Класс корабля из общей классификации <see cref="ShipType"/>.</summary>
    public ShipType ShipClass { get; init; } = ShipType.Frigate;

    /// <summary>Фракция-владелец.</summary>
    public CombatFaction Faction { get; init; } = CombatFaction.OrderOfKeepers;

    /// <summary>Условная боевая ценность/угроза для баланса и подбора противников.</summary>
    public double ThreatRating { get; init; } = 1.0;

    /// <summary>Максимальная прочность корпуса.</summary>
    public double MaxHull { get; init; } = 100.0;

    /// <summary>Доля урона, поглощаемая бронёй при попадании в корпус (0..0.9).</summary>
    public double ArmorMitigation { get; init; } = 0.1;

    /// <summary>Число секторов щита: 3 (нос/корма/борт) или 4 (нос/корма/левый/правый борт).</summary>
    public int ShieldArcCount { get; init; } = 4;

    /// <summary>Ёмкость щита одного сектора.</summary>
    public double ShieldCapacityPerArc { get; init; } = 50.0;

    /// <summary>Скорость регенерации одного повреждённого сектора, единиц щита в секунду.</summary>
    public double ShieldRegenPerSecond { get; init; } = 4.0;

    /// <summary>Задержка регенерации щитов после любого попадания, секунды.</summary>
    public double ShieldRegenDelaySeconds { get; init; } = 5.0;

    /// <summary>Расход энергии SYS на единицу восстановленного щита.</summary>
    public double ShieldRegenEnergyPerPoint { get; init; } = 0.5;

    /// <summary>Нагрев на единицу восстановленного щита.</summary>
    public double ShieldRegenHeatPerPoint { get; init; } = 0.1;

    /// <summary>Суммарное число пипсов распределения энергии (по умолчанию 4, как в Elite).</summary>
    public int PowerPips { get; init; } = 4;

    /// <summary>Стартовые пипсы шины ENG.</summary>
    public int DefaultEngPips { get; init; } = 1;

    /// <summary>Стартовые пипсы шины SYS.</summary>
    public int DefaultSysPips { get; init; } = 1;

    /// <summary>Стартовые пипсы шины WEP.</summary>
    public int DefaultWepPips { get; init; } = 2;

    /// <summary>Ёмкость капаситора WEP.</summary>
    public double WepCapacity { get; init; } = 100.0;

    /// <summary>Базовое восстановление WEP при 1 пипсе, единиц/с (умножается на <see cref="CombatRules.PipScale"/>).</summary>
    public double WepRechargePerSecond { get; init; } = 12.0;

    /// <summary>Ёмкость капаситора SYS.</summary>
    public double SysCapacity { get; init; } = 100.0;

    /// <summary>Базовое восстановление SYS при 1 пипсе, единиц/с.</summary>
    public double SysRechargePerSecond { get; init; } = 10.0;

    /// <summary>Ёмкость капаситора ENG.</summary>
    public double EngCapacity { get; init; } = 80.0;

    /// <summary>Базовое восстановление ENG при 1 пипсе, единиц/с.</summary>
    public double EngRechargePerSecond { get; init; } = 8.0;

    /// <summary>Максимальный уровень тепла (шкала 0..MaxHeat).</summary>
    public double MaxHeat { get; init; } = 100.0;

    /// <summary>Порог перегрева: при достижении включается блокировка оружия.</summary>
    public double OverheatThreshold { get; init; } = 90.0;

    /// <summary>Длительность блокировки оружия после перегрева, секунды.</summary>
    public double OverheatLockoutSeconds { get; init; } = 5.0;

    /// <summary>Базовое охлаждение, единиц тепла в секунду (умножается на множитель среды).</summary>
    public double CoolingPerSecond { get; init; } = 14.0;

    /// <summary>Нагрев двигателя при множителе (0.5 + EngineLoad), единиц/с.</summary>
    public double EngineHeatPerSecond { get; init; } = 1.2;

    /// <summary>Расход энергии ENG при полной нагрузке двигателя (EngineLoad = 1), единиц/с.</summary>
    public double EngineDrainPerSecond { get; init; } = 4.0;

    /// <summary>Базовое уклонение корабля (0..1).</summary>
    public double BaseEvasion { get; init; } = 0.08;

    /// <summary>Добавка к уклонению за каждый пипс ENG.</summary>
    public double EvasionPerEngPip { get; init; } = 0.03;

    /// <summary>Скорость набора захвата цели, доля в секунду (1 / LockRatePerSecond ≈ время захвата).</summary>
    public double LockRatePerSecond { get; init; } = 0.7;

    /// <summary>Скорость распада захвата при уходе цели из конуса/дальности, доля в секунду.</summary>
    public double LockDecayPerSecond { get; init; } = 0.5;

    /// <summary>Половина угла конуса захвата цели, градусы.</summary>
    public double LockConeDegrees { get; init; } = 30.0;

    /// <summary>Максимальная дальность захвата цели.</summary>
    public double LockMaxRange { get; init; } = 1500.0;

    /// <summary>Длительность активного ECM/контрмер, секунды.</summary>
    public double EcmDurationSeconds { get; init; } = 4.0;

    /// <summary>Кулдаун ECM/контрмер, секунды (стартует в момент активации).</summary>
    public double EcmCooldownSeconds { get; init; } = 12.0;

    /// <summary>Максимальный запас зарядов ECM/контрмер.</summary>
    public int EcmChargesMax { get; init; } = 2;

    /// <summary>Оружейные банки/слоты корабля.</summary>
    public IReadOnlyList<WeaponBlueprint> Weapons { get; init; } = Array.Empty<WeaponBlueprint>();

    /// <summary>Проверяет согласованность профиля корабля и всех его оружейных чертежей.</summary>
    /// <exception cref="InvalidOperationException">Если параметры профиля недопустимы.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id))
        {
            throw new InvalidOperationException("У боевого профиля должен быть непустой Id.");
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new InvalidOperationException($"У профиля «{Id}» должно быть название.");
        }

        if (!Enum.IsDefined(ShipClass))
        {
            throw new InvalidOperationException($"У профиля «{Id}» неизвестный класс корабля.");
        }

        if (!Enum.IsDefined(Faction))
        {
            throw new InvalidOperationException($"У профиля «{Id}» неизвестная фракция.");
        }

        RequirePositive(ThreatRating, "ThreatRating");
        RequirePositive(MaxHull, "MaxHull");
        RequireRange(ArmorMitigation, 0.0, 0.9, "ArmorMitigation");
        ShieldGeometry.ValidateArcCount(ShieldArcCount);
        RequireNonNegative(ShieldCapacityPerArc, "ShieldCapacityPerArc");
        RequireNonNegative(ShieldRegenPerSecond, "ShieldRegenPerSecond");
        RequireNonNegative(ShieldRegenDelaySeconds, "ShieldRegenDelaySeconds");
        RequireNonNegative(ShieldRegenEnergyPerPoint, "ShieldRegenEnergyPerPoint");
        RequireNonNegative(ShieldRegenHeatPerPoint, "ShieldRegenHeatPerPoint");

        if (PowerPips < CombatRules.MinPips + 1 || PowerPips > CombatRules.MaxPips)
        {
            throw new InvalidOperationException($"У профиля «{Id}» PowerPips должен быть в [1; {CombatRules.MaxPips}].");
        }

        ValidatePips(DefaultEngPips, DefaultSysPips, DefaultWepPips);
        RequirePositive(WepCapacity, "WepCapacity");
        RequireNonNegative(WepRechargePerSecond, "WepRechargePerSecond");
        RequirePositive(SysCapacity, "SysCapacity");
        RequireNonNegative(SysRechargePerSecond, "SysRechargePerSecond");
        RequirePositive(EngCapacity, "EngCapacity");
        RequireNonNegative(EngRechargePerSecond, "EngRechargePerSecond");

        RequirePositive(MaxHeat, "MaxHeat");
        if (!double.IsFinite(OverheatThreshold) || OverheatThreshold <= 0.0 || OverheatThreshold > MaxHeat)
        {
            throw new InvalidOperationException($"У профиля «{Id}» OverheatThreshold должен быть в (0; MaxHeat].");
        }

        RequireNonNegative(OverheatLockoutSeconds, "OverheatLockoutSeconds");
        RequireNonNegative(CoolingPerSecond, "CoolingPerSecond");
        RequireNonNegative(EngineHeatPerSecond, "EngineHeatPerSecond");
        RequireNonNegative(EngineDrainPerSecond, "EngineDrainPerSecond");
        RequireRange(BaseEvasion, 0.0, CombatRules.MaxEvasion, "BaseEvasion");
        RequireNonNegative(EvasionPerEngPip, "EvasionPerEngPip");
        RequirePositive(LockRatePerSecond, "LockRatePerSecond");
        RequireNonNegative(LockDecayPerSecond, "LockDecayPerSecond");
        RequireRange(LockConeDegrees, 1.0, 180.0, "LockConeDegrees");
        RequirePositive(LockMaxRange, "LockMaxRange");
        RequireNonNegative(EcmDurationSeconds, "EcmDurationSeconds");
        RequireNonNegative(EcmCooldownSeconds, "EcmCooldownSeconds");
        if (EcmChargesMax < 0)
        {
            throw new InvalidOperationException($"У профиля «{Id}» EcmChargesMax не может быть отрицательным.");
        }

        if (Weapons is null || Weapons.Count == 0)
        {
            throw new InvalidOperationException($"У профиля «{Id}» должно быть хотя бы одно оружейное гнездо.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (WeaponBlueprint weapon in Weapons)
        {
            if (weapon is null)
            {
                throw new InvalidOperationException($"У профиля «{Id}» пустой чертёж оружия.");
            }

            weapon.Validate();
            if (!ids.Add(weapon.Id))
            {
                throw new InvalidOperationException($"У профиля «{Id}» повторяется Id оружия «{weapon.Id}».");
            }
        }
    }

    /// <summary>Проверяет распределение пипсов относительно <see cref="PowerPips"/>.</summary>
    /// <param name="eng">Пипсы ENG.</param>
    /// <param name="sys">Пипсы SYS.</param>
    /// <param name="wep">Пипсы WEP.</param>
    /// <returns><see langword="true"/>, если каждый пипс в [0..PowerPips] и сумма равна PowerPips.</returns>
    public bool IsValidDistribution(int eng, int sys, int wep)
        => eng >= 0 && sys >= 0 && wep >= 0
            && eng <= PowerPips && sys <= PowerPips && wep <= PowerPips
            && eng + sys + wep == PowerPips;

    private void ValidatePips(int eng, int sys, int wep)
    {
        if (!IsValidDistribution(eng, sys, wep))
        {
            throw new InvalidOperationException($"У профиля «{Id}» стартовые пипсы не дают сумму PowerPips = {PowerPips}.");
        }
    }

    private void RequirePositive(double value, string name)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            throw new InvalidOperationException($"У профиля «{Id}» {name} должен быть положительным числом.");
        }
    }

    private void RequireNonNegative(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0.0)
        {
            throw new InvalidOperationException($"У профиля «{Id}» {name} не может быть отрицательным или NaN.");
        }
    }

    private void RequireRange(double value, double min, double max, string name)
    {
        if (!double.IsFinite(value) || value < min || value > max)
        {
            throw new InvalidOperationException($"У профиля «{Id}» {name} должен быть в [{min}; {max}].");
        }
    }
}
