using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.Combat;

/// <summary>Состояние одного оружейного гнезда корабля.</summary>
public sealed class WeaponSlotState
{
    internal WeaponSlotState(int index, string weaponId, int ammoRemaining)
    {
        Index = index;
        WeaponId = weaponId;
        AmmoRemaining = ammoRemaining;
    }

    /// <summary>Индекс гнезда в профиле корабля.</summary>
    public int Index { get; }

    /// <summary>Идентификатор чертежа оружия (<see cref="WeaponBlueprint.Id"/>).</summary>
    public string WeaponId { get; }

    /// <summary>Остаток кулдауна, секунды.</summary>
    public double CooldownRemaining { get; internal set; }

    /// <summary>Остаток боезапаса; −1 — без боезапаса (энергетическое оружие).</summary>
    public int AmmoRemaining { get; internal set; }

    /// <summary>Активен ли непрерывный луч в этом гнезде.</summary>
    public bool BeamActive { get; internal set; }

    /// <summary>Есть ли у гнезда конечный боезапас.</summary>
    public bool HasFiniteAmmo => AmmoRemaining >= 0;
}

/// <summary>Ракета в полёте, запущенная этим кораблём.</summary>
public sealed class ActiveMissile
{
    internal ActiveMissile(
        int targetId,
        int launcherIndex,
        string weaponId,
        double damage,
        double shieldBleedFraction,
        double baseAccuracy,
        double flightTimeRemaining,
        double totalFlightTime)
    {
        TargetId = targetId;
        LauncherIndex = launcherIndex;
        WeaponId = weaponId;
        Damage = damage;
        ShieldBleedFraction = shieldBleedFraction;
        BaseAccuracy = baseAccuracy;
        FlightTimeRemaining = flightTimeRemaining;
        TotalFlightTime = totalFlightTime;
    }

    /// <summary>Идентификатор цели ракеты.</summary>
    public int TargetId { get; }

    /// <summary>Индекс пусковой установки.</summary>
    public int LauncherIndex { get; }

    /// <summary>Идентификатор чертежа ракеты.</summary>
    public string WeaponId { get; }

    /// <summary>Боевая часть ракеты (урон до щитов и брони).</summary>
    public double Damage { get; }

    /// <summary>Доля урона, проходящая сквозь щит (пробой).</summary>
    public double ShieldBleedFraction { get; }

    /// <summary>Базовая точность ракеты до уклонения и ECM.</summary>
    public double BaseAccuracy { get; }

    /// <summary>Оставшееся время полёта, секунды.</summary>
    public double FlightTimeRemaining { get; internal set; }

    /// <summary>Полное расчётное время полёта при пуске, секунды.</summary>
    public double TotalFlightTime { get; }
}

/// <summary>
/// Детерминированное состояние боевых подсистем одного корабля Phase 0.
/// </summary>
/// <remarks>
/// Состояние изменяется только через <see cref="CombatSystem.Step"/> и
/// <see cref="CombatSystem.ApplyDamage"/>; публичные свойства доступны только на чтение.
/// Для сериализации используйте <see cref="CombatSystem.CaptureSave"/> /
/// <see cref="CombatSystem.ToJson"/>.
/// </remarks>
public sealed class CombatState
{
    private readonly double[] _shieldArcs = new double[4];
    private readonly ReadOnlyCollection<double> _shieldArcsView;
    private readonly List<WeaponSlotState> _weapons = new();
    private readonly List<ActiveMissile> _missiles = new();

    internal CombatState(string shipId, ShipCombatProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ShipId = string.IsNullOrWhiteSpace(shipId) ? "ship" : shipId;
        Profile = profile;
        HullHp = profile.MaxHull;
        Heat = 0.0;
        Overheated = false;
        OverheatLockoutRemaining = 0.0;
        PowerEngPips = profile.DefaultEngPips;
        PowerSysPips = profile.DefaultSysPips;
        PowerWepPips = profile.DefaultWepPips;
        WepCharge = profile.WepCapacity;
        SysCharge = profile.SysCapacity;
        EngCharge = profile.EngCapacity;
        for (int i = 0; i < _shieldArcs.Length; i++)
        {
            _shieldArcs[i] = i < profile.ShieldArcCount ? profile.ShieldCapacityPerArc : 0.0;
        }

        _shieldArcsView = Array.AsReadOnly(_shieldArcs);
        ShieldRegenDelayRemaining = 0.0;
        TargetId = 0;
        LockTargetId = 0;
        LockProgress = 0.0;
        Locked = false;
        EcmActiveRemaining = 0.0;
        EcmCooldownRemaining = 0.0;
        EcmChargesRemaining = profile.EcmChargesMax;
        for (int i = 0; i < profile.Weapons.Count; i++)
        {
            WeaponBlueprint weapon = profile.Weapons[i];
            _weapons.Add(new WeaponSlotState(i, weapon.Id, weapon.AmmoMax));
        }
    }

    /// <summary>Идентификатор экземпляра корабля в бою.</summary>
    public string ShipId { get; internal set; }

    /// <summary>Боевой профиль корабля (неизменяемая ссылка из каталога).</summary>
    public ShipCombatProfile Profile { get; }

    /// <summary>Идентификатор профиля (<see cref="ShipCombatProfile.Id"/>).</summary>
    public string ProfileId => Profile.Id;

    /// <summary>Число обработанных боевых шагов.</summary>
    public long Tick { get; internal set; }

    /// <summary>Текущая прочность корпуса.</summary>
    public double HullHp { get; internal set; }

    /// <summary>Текущий уровень тепла 0..<see cref="ShipCombatProfile.MaxHeat"/>.</summary>
    public double Heat { get; internal set; }

    /// <summary>Активна ли блокировка оружия из-за перегрева.</summary>
    public bool Overheated { get; internal set; }

    /// <summary>Остаток блокировки после перегрева, секунды.</summary>
    public double OverheatLockoutRemaining { get; internal set; }

    /// <summary>Пипсы шины ENG.</summary>
    public int PowerEngPips { get; internal set; }

    /// <summary>Пипсы шины SYS.</summary>
    public int PowerSysPips { get; internal set; }

    /// <summary>Пипсы шины WEP.</summary>
    public int PowerWepPips { get; internal set; }

    /// <summary>Заряд капаситора WEP.</summary>
    public double WepCharge { get; internal set; }

    /// <summary>Заряд капаситора SYS.</summary>
    public double SysCharge { get; internal set; }

    /// <summary>Заряд капаситора ENG.</summary>
    public double EngCharge { get; internal set; }

    /// <summary>Текущие заряды щитов по индексам секторов (только чтение).</summary>
    public IReadOnlyList<double> ShieldArcs => _shieldArcsView;

    /// <summary>Остаток задержки регенерации щитов после удара, секунды.</summary>
    public double ShieldRegenDelayRemaining { get; internal set; }

    /// <summary>Идентификатор выбранной цели (0 — цели нет).</summary>
    public int TargetId { get; internal set; }

    /// <summary>Идентификатор цели, на которую построен/строится захват.</summary>
    public int LockTargetId { get; internal set; }

    /// <summary>Прогресс захвата цели 0..1.</summary>
    public double LockProgress { get; internal set; }

    /// <summary>Захват цели завершён (можно пускать ракеты).</summary>
    public bool Locked { get; internal set; }

    /// <summary>Остаток активного ECM/контрмер, секунды.</summary>
    public double EcmActiveRemaining { get; internal set; }

    /// <summary>Остаток кулдауна ECM/контрмер, секунды.</summary>
    public double EcmCooldownRemaining { get; internal set; }

    /// <summary>Остаток зарядов ECM/контрмер.</summary>
    public int EcmChargesRemaining { get; internal set; }

    /// <summary>Оружейные гнёзда корабля (только чтение).</summary>
    public IReadOnlyList<WeaponSlotState> Weapons => _weapons;

    /// <summary>Ракеты в полёте (только чтение).</summary>
    public IReadOnlyList<ActiveMissile> ActiveMissiles => _missiles;

    /// <summary>Корабль уничтожен.</summary>
    public bool Destroyed => HullHp <= 0.0;

    /// <summary>ECM/контрмеры активны.</summary>
    public bool EcmActive => EcmActiveRemaining > 0.0;

    /// <summary>Возвращает заряд щита указанного сектора (с учётом трёхсекторной схемы).</summary>
    /// <param name="arc">Сектор щита.</param>
    public double GetShield(ShieldArc arc)
    {
        ShieldArc normalized = ShieldGeometry.NormalizeArc(arc, Profile.ShieldArcCount);
        return _shieldArcs[ShieldGeometry.ArcIndex(normalized)];
    }

    /// <summary>Создаёт глубокую копию состояния (для тестов, предпросмотра и отката).</summary>
    public CombatState Clone()
    {
        var copy = new CombatState(ShipId, Profile)
        {
            Tick = Tick,
            HullHp = HullHp,
            Heat = Heat,
            Overheated = Overheated,
            OverheatLockoutRemaining = OverheatLockoutRemaining,
            PowerEngPips = PowerEngPips,
            PowerSysPips = PowerSysPips,
            PowerWepPips = PowerWepPips,
            WepCharge = WepCharge,
            SysCharge = SysCharge,
            EngCharge = EngCharge,
            ShieldRegenDelayRemaining = ShieldRegenDelayRemaining,
            TargetId = TargetId,
            LockTargetId = LockTargetId,
            LockProgress = LockProgress,
            Locked = Locked,
            EcmActiveRemaining = EcmActiveRemaining,
            EcmCooldownRemaining = EcmCooldownRemaining,
            EcmChargesRemaining = EcmChargesRemaining,
        };

        Array.Copy(_shieldArcs, copy._shieldArcs, _shieldArcs.Length);
        for (int i = 0; i < _weapons.Count; i++)
        {
            WeaponSlotState source = _weapons[i];
            WeaponSlotState target = copy._weapons[i];
            target.CooldownRemaining = source.CooldownRemaining;
            target.AmmoRemaining = source.AmmoRemaining;
            target.BeamActive = source.BeamActive;
        }

        foreach (ActiveMissile missile in _missiles)
        {
            copy._missiles.Add(new ActiveMissile(
                missile.TargetId,
                missile.LauncherIndex,
                missile.WeaponId,
                missile.Damage,
                missile.ShieldBleedFraction,
                missile.BaseAccuracy,
                missile.FlightTimeRemaining,
                missile.TotalFlightTime));
        }

        return copy;
    }

    internal double[] ShieldArcArray => _shieldArcs;

    internal List<WeaponSlotState> WeaponList => _weapons;

    internal List<ActiveMissile> MissileList => _missiles;

    internal void NormalizeShieldArcCount()
    {
        for (int i = Profile.ShieldArcCount; i < _shieldArcs.Length; i++)
        {
            _shieldArcs[i] = 0.0;
        }

        double max = Profile.ShieldCapacityPerArc;
        for (int i = 0; i < Profile.ShieldArcCount; i++)
        {
            double value = _shieldArcs[i];
            _shieldArcs[i] = double.IsFinite(value) ? Math.Min(max, Math.Max(0.0, value)) : 0.0;
        }
    }
}
