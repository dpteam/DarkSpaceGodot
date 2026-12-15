using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace DarkSpace.Core.Combat;

/// <summary>Сериализация и восстановление состояния боевой подсистемы Phase 0.</summary>
public static partial class CombatSystem
{
    private const int MaxShipIdLength = 64;
    private const int MaxRestoredMissiles = 32;
    private const double MaxRestoredMissileFlightSeconds = 3600.0;

    /// <summary>Создаёт DTO сохраняемого состояния боевой подсистемы.</summary>
    /// <param name="state">Состояние корабля.</param>
    /// <exception cref="ArgumentNullException">Если состояние равно <see langword="null"/>.</exception>
    public static CombatSaveState CaptureSave(CombatState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var weapons = new List<CombatWeaponSaveData>(state.WeaponList.Count);
        foreach (WeaponSlotState slot in state.WeaponList)
        {
            weapons.Add(new CombatWeaponSaveData
            {
                Index = slot.Index,
                WeaponId = slot.WeaponId,
                CooldownRemaining = slot.CooldownRemaining,
                AmmoRemaining = slot.AmmoRemaining,
                BeamActive = slot.BeamActive,
            });
        }

        var missiles = new List<CombatMissileSaveData>(state.MissileList.Count);
        foreach (ActiveMissile missile in state.MissileList)
        {
            missiles.Add(new CombatMissileSaveData
            {
                TargetId = missile.TargetId,
                LauncherIndex = missile.LauncherIndex,
                WeaponId = missile.WeaponId,
                Damage = missile.Damage,
                ShieldBleedFraction = missile.ShieldBleedFraction,
                BaseAccuracy = missile.BaseAccuracy,
                FlightTimeRemaining = missile.FlightTimeRemaining,
                TotalFlightTime = missile.TotalFlightTime,
            });
        }

        return new CombatSaveState
        {
            SchemaVersion = CombatSaveState.CurrentSchemaVersion,
            CatalogVersion = ShipCombatCatalog.CatalogVersion,
            ShipId = state.ShipId,
            ProfileId = state.ProfileId,
            Tick = state.Tick,
            HullHp = state.HullHp,
            Heat = state.Heat,
            Overheated = state.Overheated,
            OverheatLockoutRemaining = state.OverheatLockoutRemaining,
            PowerEngPips = state.PowerEngPips,
            PowerSysPips = state.PowerSysPips,
            PowerWepPips = state.PowerWepPips,
            WepCharge = state.WepCharge,
            SysCharge = state.SysCharge,
            EngCharge = state.EngCharge,
            ShieldArcs = (double[])state.ShieldArcArray.Clone(),
            ShieldRegenDelayRemaining = state.ShieldRegenDelayRemaining,
            TargetId = state.TargetId,
            LockTargetId = state.LockTargetId,
            LockProgress = state.LockProgress,
            Locked = state.Locked,
            EcmActiveRemaining = state.EcmActiveRemaining,
            EcmCooldownRemaining = state.EcmCooldownRemaining,
            EcmChargesRemaining = state.EcmChargesRemaining,
            Weapons = weapons,
            ActiveMissiles = missiles,
        };
    }

    /// <summary>Сериализует состояние корабля в JSON camelCase (инвариантная культура).</summary>
    /// <param name="state">Состояние корабля.</param>
    public static string ToJson(CombatState state) => CombatSaveState.ToJson(CaptureSave(state));

    /// <summary>
    /// Восстанавливает состояние корабля из DTO с валидацией и клампами: некорректные значения
    /// обнуляются/клампятся, отсутствующие оружейные гнёзда берутся из профиля, неизвестные
    /// ракеты и чужие чертежи отбрасываются.
    /// </summary>
    /// <param name="save">Состояние боевой подсистемы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="save"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если версия схемы несовместима или профиль неизвестен.</exception>
    public static CombatState FromSave(CombatSaveState save)
    {
        ArgumentNullException.ThrowIfNull(save);
        if (save.SchemaVersion != CombatSaveState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"Несовместимая версия схемы боевой подсистемы: {save.SchemaVersion}."));
        }

        ShipCombatProfile? profile = ShipCombatCatalog.Find(save.ProfileId);
        if (profile is null)
        {
            throw new InvalidDataException($"Неизвестный боевой профиль в сохранении: «{save.ProfileId}».");
        }

        string shipId = string.IsNullOrWhiteSpace(save.ShipId) ? "ship" : save.ShipId.Trim();
        if (shipId.Length > MaxShipIdLength)
        {
            shipId = shipId.Substring(0, MaxShipIdLength);
        }

        var state = new CombatState(shipId, profile)
        {
            Tick = Math.Max(0L, save.Tick),
            HullHp = double.IsFinite(save.HullHp)
                ? Math.Min(profile.MaxHull, Math.Max(0.0, save.HullHp))
                : profile.MaxHull,
            Heat = double.IsFinite(save.Heat) ? Math.Min(profile.MaxHeat, Math.Max(0.0, save.Heat)) : 0.0,
            WepCharge = SanitizeCharge(save.WepCharge, profile.WepCapacity),
            SysCharge = SanitizeCharge(save.SysCharge, profile.SysCapacity),
            EngCharge = SanitizeCharge(save.EngCharge, profile.EngCapacity),
            ShieldRegenDelayRemaining = FiniteClamp(save.ShieldRegenDelayRemaining, 0.0, profile.ShieldRegenDelaySeconds, 0.0),
            EcmActiveRemaining = FiniteClamp(save.EcmActiveRemaining, 0.0, profile.EcmDurationSeconds, 0.0),
            EcmCooldownRemaining = FiniteClamp(save.EcmCooldownRemaining, 0.0, profile.EcmCooldownSeconds, 0.0),
            EcmChargesRemaining = Math.Max(0, Math.Min(profile.EcmChargesMax, save.EcmChargesRemaining)),
        };

        if (profile.IsValidDistribution(save.PowerEngPips, save.PowerSysPips, save.PowerWepPips))
        {
            state.PowerEngPips = save.PowerEngPips;
            state.PowerSysPips = save.PowerSysPips;
            state.PowerWepPips = save.PowerWepPips;
        }

        for (int i = 0; i < state.ShieldArcArray.Length; i++)
        {
            double max = i < profile.ShieldArcCount ? profile.ShieldCapacityPerArc : 0.0;
            double value = save.ShieldArcs is not null && i < save.ShieldArcs.Length ? save.ShieldArcs[i] : 0.0;
            state.ShieldArcArray[i] = max > 0.0 ? FiniteClamp(value, 0.0, max, 0.0) : 0.0;
        }

        ApplyOverheat(state, profile, save);
        ApplyTargetAndLock(state, save);

        if (save.Weapons is not null)
        {
            foreach (CombatWeaponSaveData? entry in save.Weapons)
            {
                RestoreWeapon(state, profile, entry);
            }
        }

        if (save.ActiveMissiles is not null)
        {
            RestoreMissiles(state, profile, save.ActiveMissiles);
        }

        NormalizeState(state, profile);
        return state;
    }

    /// <summary>Разбирает JSON и восстанавливает состояние корабля с валидацией.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="InvalidDataException">Если JSON повреждён, версия схемы несовместима или профиль неизвестен.</exception>
    public static CombatState ReadJson(string json)
    {
        CombatSaveState save = CombatSaveState.FromJson(json);
        return FromSave(save);
    }

    /// <summary>Пытается разобрать JSON и восстановить состояние корабля без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Восстановленное состояние или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран и состояние валидно.</returns>
    public static bool TryReadJson(string? json, out CombatState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = ReadJson(json);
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

    private static void ApplyOverheat(CombatState state, ShipCombatProfile profile, CombatSaveState save)
    {
        if (!save.Overheated)
        {
            state.Overheated = false;
            state.OverheatLockoutRemaining = 0.0;
            return;
        }

        state.Overheated = true;
        state.OverheatLockoutRemaining = FiniteClamp(
            save.OverheatLockoutRemaining,
            0.0,
            profile.OverheatLockoutSeconds,
            0.0);
    }

    private static void ApplyTargetAndLock(CombatState state, CombatSaveState save)
    {
        int targetId = Math.Max(0, save.TargetId);
        state.TargetId = targetId;
        state.LockTargetId = targetId;
        if (targetId == 0 || save.LockTargetId != targetId)
        {
            state.LockProgress = 0.0;
            state.Locked = false;
            return;
        }

        state.LockProgress = FiniteClamp(save.LockProgress, 0.0, 1.0, 0.0);
        state.Locked = save.Locked;
        if (state.Locked)
        {
            state.LockProgress = 1.0;
        }
    }

    private static void RestoreWeapon(CombatState state, ShipCombatProfile profile, CombatWeaponSaveData? entry)
    {
        if (entry is null || entry.Index < 0 || entry.Index >= profile.Weapons.Count)
        {
            return;
        }

        WeaponBlueprint weapon = profile.Weapons[entry.Index];
        if (!string.IsNullOrEmpty(entry.WeaponId) && !string.Equals(entry.WeaponId, weapon.Id, StringComparison.Ordinal))
        {
            return;
        }

        WeaponSlotState slot = state.WeaponList[entry.Index];
        slot.CooldownRemaining = FiniteClamp(entry.CooldownRemaining, 0.0, weapon.CooldownSeconds, 0.0);
        slot.AmmoRemaining = weapon.AmmoMax < 0
            ? -1
            : Math.Max(0, Math.Min(weapon.AmmoMax, entry.AmmoRemaining));
        slot.BeamActive = entry.BeamActive && weapon.Kind == WeaponKind.BeamLaser && !state.Overheated;
    }

    private static void RestoreMissiles(CombatState state, ShipCombatProfile profile, List<CombatMissileSaveData> entries)
    {
        foreach (CombatMissileSaveData? entry in entries)
        {
            if (state.MissileList.Count >= MaxRestoredMissiles)
            {
                break;
            }

            if (entry is null || entry.LauncherIndex < 0 || entry.LauncherIndex >= profile.Weapons.Count)
            {
                continue;
            }

            WeaponBlueprint weapon = profile.Weapons[entry.LauncherIndex];
            if (weapon.Kind != WeaponKind.MissileLauncher)
            {
                continue;
            }

            if (!string.IsNullOrEmpty(entry.WeaponId) && !string.Equals(entry.WeaponId, weapon.Id, StringComparison.Ordinal))
            {
                continue;
            }

            if (!double.IsFinite(entry.Damage) || entry.Damage <= 0.0
                || !double.IsFinite(entry.FlightTimeRemaining)
                || !double.IsFinite(entry.TotalFlightTime)
                || entry.TargetId <= 0)
            {
                continue;
            }

            double remaining = Math.Min(MaxRestoredMissileFlightSeconds, Math.Max(0.0, entry.FlightTimeRemaining));
            double total = Math.Max(remaining, Math.Min(MaxRestoredMissileFlightSeconds, Math.Max(0.0, entry.TotalFlightTime)));
            double bleed = FiniteClamp(entry.ShieldBleedFraction, 0.0, 1.0, 0.0);
            double accuracy = FiniteClamp(entry.BaseAccuracy, 0.0, 1.0, 0.0);
            state.MissileList.Add(new ActiveMissile(
                entry.TargetId,
                entry.LauncherIndex,
                weapon.Id,
                entry.Damage,
                bleed,
                accuracy,
                remaining,
                total));
        }
    }

    private static double SanitizeCharge(double value, double capacity)
        => double.IsFinite(value) ? Math.Min(capacity, Math.Max(0.0, value)) : 0.0;

    private static double FiniteClamp(double value, double min, double max, double fallback)
        => double.IsFinite(value) ? Math.Min(max, Math.Max(min, value)) : fallback;
}
