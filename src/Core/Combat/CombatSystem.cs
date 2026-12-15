using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Combat;

/// <summary>
/// Детерминированная боевая подсистема корабля Phase 0: энергия, тепло, щиты, корпус, оружие,
/// ракеты, захват цели и ECM.
/// </summary>
/// <remarks>
/// <para>
/// Модуль полностью автономен: не зависит от Godot, <c>WorldSimulation</c>, снимка и сети.
/// Один <see cref="CombatState"/> описывает один корабль. Атакующий шаг возвращает
/// <see cref="DamagePacket"/> в <see cref="CombatStepResult.DamagePackets"/>, который применяется
/// к состоянию защищающегося через <see cref="ApplyDamage"/>.
/// </para>
/// <para>
/// Случайность только детерминированная: на каждом шаге создаётся <see cref="DeterministicRandom"/>
/// из <c>SeedHelper.Combine(context.RngSeed, "combat-step", Tick)</c>. Никаких <c>System.Random</c>,
/// <c>DateTime.Now</c> или скрытого состояния ГСЧ в состоянии корабля нет.
/// </para>
/// </remarks>
public static partial class CombatSystem
{
    private const double Epsilon = 1e-9;

    /// <summary>Создаёт состояние корабля по идентификатору профиля из <see cref="ShipCombatCatalog"/>.</summary>
    /// <param name="profileId">Идентификатор боевого профиля.</param>
    /// <param name="shipId">Идентификатор экземпляра корабля (по умолчанию «ship»).</param>
    /// <exception cref="ArgumentException">Если профиль с таким Id не найден.</exception>
    public static CombatState CreateState(string profileId, string shipId = "ship")
        => CreateState(ShipCombatCatalog.Get(profileId), shipId);

    /// <summary>Создаёт состояние корабля по боевому профилю.</summary>
    /// <param name="profile">Боевой профиль корабля.</param>
    /// <param name="shipId">Идентификатор экземпляра корабля (по умолчанию «ship»).</param>
    /// <exception cref="ArgumentNullException">Если профиль равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Если профиль не проходит проверку.</exception>
    public static CombatState CreateState(ShipCombatProfile profile, string shipId = "ship")
    {
        ArgumentNullException.ThrowIfNull(profile);
        profile.Validate();
        return new CombatState(shipId, profile);
    }

    /// <summary>Уклонение корабля с учётом пипсов ENG (0..<see cref="CombatRules.MaxEvasion"/>).</summary>
    /// <param name="state">Состояние корабля.</param>
    /// <exception cref="ArgumentNullException">Если состояние равно <see langword="null"/>.</exception>
    public static double EvasionOf(CombatState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ShipCombatProfile profile = state.Profile;
        double value = profile.BaseEvasion + (profile.EvasionPerEngPip * state.PowerEngPips);
        return CombatRules.Clamp(value, 0.0, CombatRules.MaxEvasion);
    }

    /// <summary>
    /// Выполняет один детерминированный боевой шаг: применяет команду, обновляет энергию, тепло,
    /// захват, лучи, ракеты, щиты и таймеры.
    /// </summary>
    /// <param name="state">Состояние корабля (изменяется на месте).</param>
    /// <param name="command">Команда шага или <see langword="null"/> для пассивного тика.</param>
    /// <param name="dt">Длительность шага, секунды (≥ 0, конечная).</param>
    /// <param name="context">Геометрия и модификаторы среды; сид задаёт детерминированный поток бросков.</param>
    /// <returns>Результат шага: команда, события и пакеты урона для целей.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="dt"/> отрицателен или не конечен.</exception>
    public static CombatStepResult Step(CombatState state, CombatCommand? command, double dt, CombatContext context)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!double.IsFinite(dt) || dt < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(dt), dt, "Шаг времени должен быть конечным и неотрицательным.");
        }

        ShipCombatProfile profile = state.Profile;
        long tick = state.Tick;
        var events = new List<CombatEvent>();
        var packets = new List<DamagePacket>();
        CombatCommandResult? commandResult = null;

        if (state.Destroyed)
        {
            if (command is not null)
            {
                commandResult = CombatCommandResult.Reject(
                    CombatRejectReason.ShipDestroyed,
                    CombatMessages.Reject(CombatRejectReason.ShipDestroyed));
            }

            state.Tick = tick + 1;
            return new CombatStepResult
            {
                Tick = tick,
                CommandResult = commandResult,
                Events = events,
                DamagePackets = packets,
            };
        }

        var rng = new DeterministicRandom(SeedHelper.Combine(context.RngSeed, "combat-step", unchecked((ulong)tick)));
        bool triggeredOverheat = false;

        if (command is not null)
        {
            commandResult = ExecuteCommand(
                state,
                profile,
                command,
                dt,
                context,
                rng,
                events,
                packets,
                ref triggeredOverheat);
        }

        double engineLoad = CombatRules.Clamp(context.EngineLoad, 0.0, 1.0);
        double ambientCooling = CombatRules.Clamp(context.AmbientCoolingMultiplier, 0.0, 4.0);

        // 1. Двигатель: расход ENG и нагрев.
        if (dt > 0.0 && engineLoad > 0.0 && profile.EngineDrainPerSecond > 0.0)
        {
            state.EngCharge = Math.Max(0.0, state.EngCharge - (profile.EngineDrainPerSecond * engineLoad * dt));
        }

        AddHeat(state, profile, profile.EngineHeatPerSecond * (0.5 + engineLoad) * dt, events, ref triggeredOverheat);

        // 2. Регенерация шин энергии по пипсам.
        if (dt > 0.0)
        {
            state.WepCharge = ClampCharge(
                state.WepCharge + (profile.WepRechargePerSecond * CombatRules.PipScale(state.PowerWepPips) * dt),
                profile.WepCapacity);
            state.SysCharge = ClampCharge(
                state.SysCharge + (profile.SysRechargePerSecond * CombatRules.PipScale(state.PowerSysPips) * dt),
                profile.SysCapacity);
            state.EngCharge = ClampCharge(
                state.EngCharge + (profile.EngRechargePerSecond * CombatRules.PipScale(state.PowerEngPips) * dt),
                profile.EngCapacity);
        }

        // 3. Захват цели.
        UpdateLock(state, profile, dt, context, events);

        // 4. Активные лучи.
        UpdateBeams(state, profile, dt, context, rng, events, packets, ref triggeredOverheat);

        // 5. Ракеты в полёте.
        UpdateMissiles(state, profile, dt, context, rng, events, packets);

        // 6. Регенерация щитов.
        UpdateShields(state, profile, dt, events, ref triggeredOverheat);

        // 7. Охлаждение и выход из перегрева.
        if (dt > 0.0)
        {
            state.Heat = Math.Max(0.0, state.Heat - (profile.CoolingPerSecond * ambientCooling * dt));
        }

        if (state.Overheated && !triggeredOverheat && dt > 0.0)
        {
            state.OverheatLockoutRemaining = Math.Max(0.0, state.OverheatLockoutRemaining - dt);
            if (state.OverheatLockoutRemaining <= Epsilon && state.Heat < profile.OverheatThreshold - Epsilon)
            {
                state.Overheated = false;
                state.OverheatLockoutRemaining = 0.0;
                events.Add(new CombatEvent(
                    CombatEventType.OverheatEnded,
                    "Реактор остыл: блокировка оружия снята.",
                    Amount: state.Heat));
            }
        }
        else if (!state.Overheated)
        {
            state.OverheatLockoutRemaining = 0.0;
        }

        // 8. Таймеры ECM.
        if (dt > 0.0)
        {
            if (state.EcmActiveRemaining > 0.0)
            {
                state.EcmActiveRemaining = Math.Max(0.0, state.EcmActiveRemaining - dt);
                if (state.EcmActiveRemaining <= Epsilon)
                {
                    state.EcmActiveRemaining = 0.0;
                    events.Add(new CombatEvent(
                        CombatEventType.EcmDeactivated,
                        "ECM/контрмеры выключены: заряд выработан."));
                }
            }

            if (state.EcmCooldownRemaining > 0.0)
            {
                state.EcmCooldownRemaining = Math.Max(0.0, state.EcmCooldownRemaining - dt);
            }

            for (int i = 0; i < profile.Weapons.Count; i++)
            {
                WeaponSlotState slot = state.WeaponList[i];
                if (slot.CooldownRemaining > 0.0)
                {
                    slot.CooldownRemaining = Math.Max(0.0, slot.CooldownRemaining - dt);
                }
            }
        }

        NormalizeState(state, profile);
        state.Tick = tick + 1;

        return new CombatStepResult
        {
            Tick = tick,
            CommandResult = commandResult,
            Events = events,
            DamagePackets = packets,
        };
    }

    /// <summary>
    /// Применяет пакет урона к состоянию корабля: щит сектора, пробой, переполнение, броня и корпус.
    /// </summary>
    /// <param name="state">Состояние защищающегося корабля (изменяется на месте).</param>
    /// <param name="packet">Пакет урона.</param>
    /// <returns>Детализация поглощения/урона и события попадания.</returns>
    /// <exception cref="ArgumentNullException">Если состояние или пакет равны <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если урон отрицателен или не конечен.</exception>
    public static DamageResult ApplyDamage(CombatState state, DamagePacket packet)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(packet);
        if (!double.IsFinite(packet.Amount) || packet.Amount < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(packet), packet.Amount, "Урон должен быть конечным и неотрицательным.");
        }

        ShipCombatProfile profile = state.Profile;
        ShieldArc arc = ShieldGeometry.NormalizeArc(packet.Arc, profile.ShieldArcCount);
        int arcIndex = ShieldGeometry.ArcIndex(arc);

        if (state.Destroyed)
        {
            return new DamageResult(
                arc,
                0.0,
                0.0,
                0.0,
                0.0,
                state.ShieldArcArray[arcIndex],
                0.0,
                false,
                true,
                Array.Empty<CombatEvent>());
        }

        if (packet.Amount <= 0.0)
        {
            return new DamageResult(
                arc,
                0.0,
                0.0,
                0.0,
                0.0,
                state.ShieldArcArray[arcIndex],
                state.HullHp,
                false,
                false,
                Array.Empty<CombatEvent>());
        }

        var events = new List<CombatEvent>();
        double amount = packet.Amount;
        double bleedFraction = CombatRules.Clamp(packet.ShieldBleedFraction, 0.0, 1.0);
        double bleed = amount * bleedFraction;
        double shieldPart = amount - bleed;
        double currentShield = state.ShieldArcArray[arcIndex];
        double absorbed = Math.Min(currentShield, shieldPart);
        double afterShield = Math.Max(0.0, currentShield - absorbed);
        state.ShieldArcArray[arcIndex] = afterShield;
        double overflow = shieldPart - absorbed;
        bool shieldDepleted = currentShield > Epsilon && afterShield <= Epsilon;

        double hullRaw = bleed + overflow;
        double armor = CombatRules.Clamp(profile.ArmorMitigation, 0.0, 0.9);
        double hullDamage = hullRaw * (1.0 - armor);
        state.HullHp = Math.Max(0.0, state.HullHp - hullDamage);
        state.ShieldRegenDelayRemaining = profile.ShieldRegenDelaySeconds;

        if (absorbed > 0.0)
        {
            events.Add(new CombatEvent(
                CombatEventType.ShieldHit,
                FormattableString.Invariant($"Щит ({CombatMessages.ArcName(arc)}): поглощено {absorbed:0.##}."),
                packet.WeaponIndex,
                packet.TargetId,
                arc,
                absorbed,
                Remaining: afterShield));
        }

        if (shieldDepleted)
        {
            events.Add(new CombatEvent(
                CombatEventType.ShieldDepleted,
                FormattableString.Invariant($"Щит ({CombatMessages.ArcName(arc)}) пробит!"),
                packet.WeaponIndex,
                packet.TargetId,
                arc,
                Remaining: 0.0));
        }

        if (hullDamage > 0.0)
        {
            events.Add(new CombatEvent(
                CombatEventType.HullHit,
                FormattableString.Invariant($"Корпус: −{hullDamage:0.##} (осталось {state.HullHp:0.##})."),
                packet.WeaponIndex,
                packet.TargetId,
                arc,
                hullDamage,
                Remaining: state.HullHp));
        }

        if (state.HullHp <= 0.0)
        {
            state.HullHp = 0.0;
            DestroyState(state);
            events.Add(new CombatEvent(
                CombatEventType.ShipDestroyed,
                FormattableString.Invariant($"Корабль «{state.ShipId}» уничтожен."),
                packet.WeaponIndex,
                packet.TargetId,
                arc,
                Remaining: 0.0));
        }

        return new DamageResult(
            arc,
            absorbed,
            overflow,
            bleed,
            hullDamage,
            afterShield,
            state.HullHp,
            shieldDepleted,
            state.Destroyed,
            events);
    }

    private static CombatCommandResult ExecuteCommand(
        CombatState state,
        ShipCombatProfile profile,
        CombatCommand command,
        double dt,
        CombatContext context,
        DeterministicRandom rng,
        List<CombatEvent> events,
        List<DamagePacket> packets,
        ref bool triggeredOverheat)
    {
        switch (command.Kind)
        {
            case CombatCommandKind.SetPowerDistribution:
                return ExecuteSetPower(state, profile, command, events);

            case CombatCommandKind.Aim:
                return ExecuteAim(state, command, events);

            case CombatCommandKind.FireWeapon:
                return ExecuteFireWeapon(state, profile, command, dt, context, rng, events, packets, ref triggeredOverheat);

            case CombatCommandKind.LaunchMissile:
                return ExecuteLaunchMissile(state, profile, command, dt, context, rng, events, packets, ref triggeredOverheat);

            case CombatCommandKind.ToggleEcm:
                return ExecuteToggleEcm(state, profile, events);

            default:
                return CombatCommandResult.Reject(
                    CombatRejectReason.InvalidCommand,
                    CombatMessages.Reject(CombatRejectReason.InvalidCommand));
        }
    }

    private static CombatCommandResult ExecuteSetPower(
        CombatState state,
        ShipCombatProfile profile,
        CombatCommand command,
        List<CombatEvent> events)
    {
        if (!profile.IsValidDistribution(command.EngPips, command.SysPips, command.WepPips))
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.InvalidPowerDistribution,
                CombatMessages.Reject(CombatRejectReason.InvalidPowerDistribution));
        }

        state.PowerEngPips = command.EngPips;
        state.PowerSysPips = command.SysPips;
        state.PowerWepPips = command.WepPips;
        events.Add(new CombatEvent(
            CombatEventType.PowerDistributionChanged,
            FormattableString.Invariant(
                $"Энергия: ENG {command.EngPips} / SYS {command.SysPips} / WEP {command.WepPips}."),
            Amount: command.WepPips));
        return CombatCommandResult.Ok();
    }

    private static CombatCommandResult ExecuteAim(CombatState state, CombatCommand command, List<CombatEvent> events)
    {
        if (command.TargetId < 0)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.InvalidTarget,
                CombatMessages.Reject(CombatRejectReason.InvalidTarget));
        }

        if (command.TargetId == state.TargetId)
        {
            return CombatCommandResult.Ok();
        }

        for (int i = 0; i < state.WeaponList.Count; i++)
        {
            WeaponSlotState slot = state.WeaponList[i];
            if (slot.BeamActive)
            {
                WeaponBlueprint weapon = state.Profile.Weapons[i];
                slot.BeamActive = false;
                slot.CooldownRemaining = Math.Max(slot.CooldownRemaining, weapon.CooldownSeconds);
                events.Add(new CombatEvent(
                    CombatEventType.BeamStopped,
                    FormattableString.Invariant($"{weapon.Name}: луч выключен (смена цели)."),
                    i,
                    state.TargetId,
                    Remaining: slot.CooldownRemaining));
            }
        }

        state.TargetId = command.TargetId;
        state.LockTargetId = command.TargetId;
        state.LockProgress = 0.0;
        state.Locked = false;
        events.Add(new CombatEvent(
            CombatEventType.Aimed,
            command.TargetId == 0 ? "Цель снята." : FormattableString.Invariant($"Цель выбрана: #{command.TargetId}."),
            TargetId: command.TargetId));
        return CombatCommandResult.Ok();
    }

    private static CombatCommandResult ExecuteFireWeapon(
        CombatState state,
        ShipCombatProfile profile,
        CombatCommand command,
        double dt,
        CombatContext context,
        DeterministicRandom rng,
        List<CombatEvent> events,
        List<DamagePacket> packets,
        ref bool triggeredOverheat)
    {
        int weaponIndex = command.WeaponIndex;
        if (weaponIndex < 0 || weaponIndex >= profile.Weapons.Count)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.InvalidWeaponIndex,
                CombatMessages.Reject(CombatRejectReason.InvalidWeaponIndex));
        }

        WeaponBlueprint weapon = profile.Weapons[weaponIndex];
        WeaponSlotState slot = state.WeaponList[weaponIndex];
        if (weapon.Kind == WeaponKind.MissileLauncher)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.WrongWeaponType,
                FormattableString.Invariant($"«{weapon.Name}» запускается командой LaunchMissile."));
        }

        if (weapon.Kind == WeaponKind.BeamLaser)
        {
            if (slot.BeamActive)
            {
                slot.BeamActive = false;
                slot.CooldownRemaining = Math.Max(slot.CooldownRemaining, weapon.CooldownSeconds);
                events.Add(new CombatEvent(
                    CombatEventType.BeamStopped,
                    FormattableString.Invariant($"{weapon.Name}: луч выключен."),
                    weaponIndex,
                    state.TargetId,
                    Remaining: slot.CooldownRemaining));
                return CombatCommandResult.Ok();
            }
        }

        if (state.Overheated)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.Overheated,
                CombatMessages.Reject(CombatRejectReason.Overheated));
        }

        if (slot.CooldownRemaining > Epsilon)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.Cooldown,
                CombatMessages.Reject(CombatRejectReason.Cooldown));
        }

        if (state.TargetId == 0)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.NoTarget,
                CombatMessages.Reject(CombatRejectReason.NoTarget));
        }

        double distance = context.Self.DistanceTo(context.Target);
        double angle = context.Self.AngleDegreesTo(context.Target);
        CombatCommandResult? geometryFailure = ValidateFireGeometry(weapon, distance, angle);
        if (geometryFailure is { } failure)
        {
            return failure;
        }

        if (weapon.Kind == WeaponKind.BeamLaser)
        {
            double energyCost = weapon.EnergyCost * dt;
            if (state.WepCharge + Epsilon < energyCost)
            {
                return CombatCommandResult.Reject(
                    CombatRejectReason.NoEnergy,
                    CombatMessages.Reject(CombatRejectReason.NoEnergy));
            }

            slot.BeamActive = true;
            events.Add(new CombatEvent(
                CombatEventType.BeamStarted,
                FormattableString.Invariant($"{weapon.Name}: луч включён."),
                weaponIndex,
                state.TargetId,
                Remaining: state.WepCharge));
            return CombatCommandResult.Ok();
        }

        if (slot.HasFiniteAmmo && slot.AmmoRemaining <= 0)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.NoAmmo,
                CombatMessages.Reject(CombatRejectReason.NoAmmo));
        }

        if (state.WepCharge + Epsilon < weapon.EnergyCost)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.NoEnergy,
                CombatMessages.Reject(CombatRejectReason.NoEnergy));
        }

        state.WepCharge = Math.Max(0.0, state.WepCharge - weapon.EnergyCost);
        if (slot.HasFiniteAmmo)
        {
            slot.AmmoRemaining--;
        }

        slot.CooldownRemaining = weapon.CooldownSeconds;
        double hitChance = ResolveDirectHitChance(weapon, distance, angle, context);
        double rangeFactor = weapon.RangeFactor(distance);
        bool hit = rng.NextDouble() < hitChance;

        events.Add(new CombatEvent(
            CombatEventType.WeaponFired,
            FormattableString.Invariant($"{weapon.Name}: выстрел."),
            weaponIndex,
            state.TargetId,
            Amount: weapon.EnergyCost,
            HitChance: hitChance));

        if (hit)
        {
            double damage = weapon.Damage * rangeFactor;
            ShieldArc arc = ShieldGeometry.ResolveArc(context.Target, context.Self.Position, profile.ShieldArcCount);
            packets.Add(new DamagePacket(
                state.TargetId,
                arc,
                damage,
                DamageKind.Thermal,
                weapon.ShieldBleedFraction,
                weaponIndex,
                state.ShipId));
            events.Add(new CombatEvent(
                CombatEventType.WeaponHit,
                FormattableString.Invariant($"{weapon.Name}: попадание {damage:0.##}."),
                weaponIndex,
                state.TargetId,
                arc,
                damage,
                hitChance,
                damage));
        }
        else
        {
            events.Add(new CombatEvent(
                CombatEventType.WeaponMissed,
                FormattableString.Invariant($"{weapon.Name}: промах."),
                weaponIndex,
                state.TargetId,
                HitChance: hitChance));
        }

        AddHeat(state, profile, weapon.HeatPerUse, events, ref triggeredOverheat);
        return CombatCommandResult.Ok();
    }

    private static CombatCommandResult ExecuteLaunchMissile(
        CombatState state,
        ShipCombatProfile profile,
        CombatCommand command,
        double dt,
        CombatContext context,
        DeterministicRandom rng,
        List<CombatEvent> events,
        List<DamagePacket> packets,
        ref bool triggeredOverheat)
    {
        int launcherIndex = command.WeaponIndex;
        if (launcherIndex < 0)
        {
            launcherIndex = -1;
            for (int i = 0; i < profile.Weapons.Count; i++)
            {
                if (profile.Weapons[i].Kind == WeaponKind.MissileLauncher)
                {
                    launcherIndex = i;
                    break;
                }
            }

            if (launcherIndex < 0)
            {
                return CombatCommandResult.Reject(
                    CombatRejectReason.InvalidWeaponIndex,
                    "На корабле нет ракетных установок.");
            }
        }

        if (launcherIndex >= profile.Weapons.Count)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.InvalidWeaponIndex,
                CombatMessages.Reject(CombatRejectReason.InvalidWeaponIndex));
        }

        WeaponBlueprint weapon = profile.Weapons[launcherIndex];
        if (weapon.Kind != WeaponKind.MissileLauncher)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.WrongWeaponType,
                CombatMessages.Reject(CombatRejectReason.WrongWeaponType));
        }

        WeaponSlotState slot = state.WeaponList[launcherIndex];
        if (state.Overheated)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.Overheated,
                CombatMessages.Reject(CombatRejectReason.Overheated));
        }

        if (slot.CooldownRemaining > Epsilon)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.Cooldown,
                CombatMessages.Reject(CombatRejectReason.Cooldown));
        }

        if (state.TargetId == 0)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.NoTarget,
                CombatMessages.Reject(CombatRejectReason.NoTarget));
        }

        if (!state.Locked || state.LockTargetId != state.TargetId)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.NoLock,
                CombatMessages.Reject(CombatRejectReason.NoLock));
        }

        if (context.TargetEcmActive)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.TargetJammed,
                CombatMessages.Reject(CombatRejectReason.TargetJammed));
        }

        double distance = context.Self.DistanceTo(context.Target);
        double angle = context.Self.AngleDegreesTo(context.Target);
        CombatCommandResult? geometryFailure = ValidateFireGeometry(weapon, distance, angle);
        if (geometryFailure is { } failure)
        {
            return failure;
        }

        if (slot.HasFiniteAmmo && slot.AmmoRemaining <= 0)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.NoAmmo,
                CombatMessages.Reject(CombatRejectReason.NoAmmo));
        }

        if (state.WepCharge + Epsilon < weapon.EnergyCost)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.NoEnergy,
                CombatMessages.Reject(CombatRejectReason.NoEnergy));
        }

        state.WepCharge = Math.Max(0.0, state.WepCharge - weapon.EnergyCost);
        if (slot.HasFiniteAmmo)
        {
            slot.AmmoRemaining--;
        }

        slot.CooldownRemaining = weapon.CooldownSeconds;
        double flightTime = Math.Max(weapon.MissileMinFlightSeconds, distance / weapon.MissileSpeed);
        state.MissileList.Add(new ActiveMissile(
            state.TargetId,
            launcherIndex,
            weapon.Id,
            weapon.Damage,
            weapon.ShieldBleedFraction,
            weapon.BaseAccuracy,
            flightTime,
            flightTime));

        events.Add(new CombatEvent(
            CombatEventType.MissileLaunched,
            FormattableString.Invariant($"{weapon.Name}: пуск, подлёт {flightTime:0.##} с."),
            launcherIndex,
            state.TargetId,
            Amount: weapon.Damage,
            Remaining: flightTime));
        AddHeat(state, profile, weapon.HeatPerUse, events, ref triggeredOverheat);
        return CombatCommandResult.Ok();
    }

    private static CombatCommandResult ExecuteToggleEcm(
        CombatState state,
        ShipCombatProfile profile,
        List<CombatEvent> events)
    {
        if (state.EcmActiveRemaining > 0.0)
        {
            state.EcmActiveRemaining = 0.0;
            events.Add(new CombatEvent(
                CombatEventType.EcmDeactivated,
                "ECM/контрмеры выключены вручную."));
            return CombatCommandResult.Ok();
        }

        if (state.EcmCooldownRemaining > Epsilon)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.EcmCooldown,
                CombatMessages.Reject(CombatRejectReason.EcmCooldown));
        }

        if (state.EcmChargesRemaining <= 0)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.NoEcmCharges,
                CombatMessages.Reject(CombatRejectReason.NoEcmCharges));
        }

        state.EcmChargesRemaining--;
        state.EcmActiveRemaining = profile.EcmDurationSeconds;
        state.EcmCooldownRemaining = profile.EcmCooldownSeconds;
        events.Add(new CombatEvent(
            CombatEventType.EcmActivated,
            "ECM/контрмеры активны: захват и точность противника подавлены.",
            Amount: state.EcmChargesRemaining,
            Remaining: state.EcmActiveRemaining));
        return CombatCommandResult.Ok();
    }

    private static void UpdateLock(
        CombatState state,
        ShipCombatProfile profile,
        double dt,
        CombatContext context,
        List<CombatEvent> events)
    {
        if (state.TargetId == 0)
        {
            if (state.Locked)
            {
                state.Locked = false;
                events.Add(new CombatEvent(
                    CombatEventType.LockLost,
                    "Захват потерян: цели нет.",
                    TargetId: 0));
            }

            state.LockTargetId = 0;
            state.LockProgress = 0.0;
            return;
        }

        if (state.LockTargetId != state.TargetId)
        {
            state.LockTargetId = state.TargetId;
            state.LockProgress = 0.0;
            state.Locked = false;
        }

        if (context.TargetEcmActive)
        {
            if (state.Locked)
            {
                state.Locked = false;
                events.Add(new CombatEvent(
                    CombatEventType.LockLost,
                    "Захват сорван ECM цели.",
                    TargetId: state.TargetId));
            }

            state.LockProgress = Math.Max(0.0, state.LockProgress - (profile.LockDecayPerSecond * dt));
            return;
        }

        double distance = context.Self.DistanceTo(context.Target);
        double angle = context.Self.AngleDegreesTo(context.Target);
        bool inCone = distance <= profile.LockMaxRange + Epsilon && angle <= profile.LockConeDegrees + Epsilon;
        if (!inCone)
        {
            if (state.Locked)
            {
                state.Locked = false;
                events.Add(new CombatEvent(
                    CombatEventType.LockLost,
                    "Захват потерян: цель вне конуса/дальности.",
                    TargetId: state.TargetId));
            }

            state.LockProgress = Math.Max(0.0, state.LockProgress - (profile.LockDecayPerSecond * dt));
            return;
        }

        state.LockProgress = Math.Min(1.0, state.LockProgress + (profile.LockRatePerSecond * dt));
        if (!state.Locked && state.LockProgress >= 1.0 - Epsilon)
        {
            state.LockProgress = 1.0;
            state.Locked = true;
            state.LockTargetId = state.TargetId;
            events.Add(new CombatEvent(
                CombatEventType.LockAcquired,
                FormattableString.Invariant($"Захват цели #{state.TargetId} получен."),
                TargetId: state.TargetId,
                Remaining: 1.0));
        }
    }

    private static void UpdateBeams(
        CombatState state,
        ShipCombatProfile profile,
        double dt,
        CombatContext context,
        DeterministicRandom rng,
        List<CombatEvent> events,
        List<DamagePacket> packets,
        ref bool triggeredOverheat)
    {
        if (dt <= 0.0)
        {
            return;
        }

        for (int i = 0; i < profile.Weapons.Count; i++)
        {
            WeaponSlotState slot = state.WeaponList[i];
            if (!slot.BeamActive)
            {
                continue;
            }

            WeaponBlueprint weapon = profile.Weapons[i];
            if (state.TargetId == 0)
            {
                StopBeam(state, slot, weapon, "цель потеряна", events);
                continue;
            }

            double distance = context.Self.DistanceTo(context.Target);
            double angle = context.Self.AngleDegreesTo(context.Target);
            if (angle > weapon.FiringArcDegrees + Epsilon)
            {
                StopBeam(state, slot, weapon, "цель вне сектора", events);
                continue;
            }

            if (distance < weapon.MinRange - Epsilon)
            {
                StopBeam(state, slot, weapon, "цель слишком близко", events);
                continue;
            }

            if (distance > weapon.MaxRange + Epsilon)
            {
                StopBeam(state, slot, weapon, "цель вне дальности", events);
                continue;
            }

            double energyCost = weapon.EnergyCost * dt;
            if (state.WepCharge + Epsilon < energyCost)
            {
                StopBeam(state, slot, weapon, "не хватает энергии WEP", events);
                continue;
            }

            state.WepCharge = Math.Max(0.0, state.WepCharge - energyCost);
            double hitChance = ResolveDirectHitChance(weapon, distance, angle, context);
            double rangeFactor = weapon.RangeFactor(distance);
            bool hit = rng.NextDouble() < hitChance;
            if (hit)
            {
                double damage = weapon.Damage * rangeFactor * dt;
                if (damage > 0.0)
                {
                    ShieldArc arc = ShieldGeometry.ResolveArc(context.Target, context.Self.Position, profile.ShieldArcCount);
                    packets.Add(new DamagePacket(
                        state.TargetId,
                        arc,
                        damage,
                        DamageKind.Thermal,
                        weapon.ShieldBleedFraction,
                        i,
                        state.ShipId));
                    events.Add(new CombatEvent(
                        CombatEventType.WeaponHit,
                        FormattableString.Invariant($"{weapon.Name}: луч {damage:0.##}."),
                        i,
                        state.TargetId,
                        arc,
                        damage,
                        hitChance,
                        damage));
                }
            }
            else
            {
                events.Add(new CombatEvent(
                    CombatEventType.WeaponMissed,
                    FormattableString.Invariant($"{weapon.Name}: луч прошёл мимо."),
                    i,
                    state.TargetId,
                    HitChance: hitChance));
            }

            AddHeat(state, profile, weapon.HeatPerUse * dt, events, ref triggeredOverheat);
        }
    }

    private static void UpdateMissiles(
        CombatState state,
        ShipCombatProfile profile,
        double dt,
        CombatContext context,
        DeterministicRandom rng,
        List<CombatEvent> events,
        List<DamagePacket> packets)
    {
        if (state.MissileList.Count == 0)
        {
            return;
        }

        List<ActiveMissile> remaining = new(state.MissileList.Count);
        foreach (ActiveMissile missile in state.MissileList)
        {
            missile.FlightTimeRemaining -= dt;
            if (missile.FlightTimeRemaining > Epsilon)
            {
                remaining.Add(missile);
                continue;
            }

            string weaponName = missile.LauncherIndex >= 0 && missile.LauncherIndex < profile.Weapons.Count
                ? profile.Weapons[missile.LauncherIndex].Name
                : missile.WeaponId;
            double hitChance = ResolveMissileHitChance(missile.BaseAccuracy, context);
            bool hit = rng.NextDouble() < hitChance;
            if (hit)
            {
                ShieldArc arc = ShieldGeometry.ResolveArc(context.Target, context.Self.Position, profile.ShieldArcCount);
                packets.Add(new DamagePacket(
                    missile.TargetId,
                    arc,
                    missile.Damage,
                    DamageKind.Explosive,
                    missile.ShieldBleedFraction,
                    missile.LauncherIndex,
                    state.ShipId));
                events.Add(new CombatEvent(
                    CombatEventType.MissileHit,
                    FormattableString.Invariant($"{weaponName}: попадание {missile.Damage:0.##}."),
                    missile.LauncherIndex,
                    missile.TargetId,
                    arc,
                    missile.Damage,
                    hitChance,
                    missile.Damage));
            }
            else
            {
                events.Add(new CombatEvent(
                    CombatEventType.MissileEvaded,
                    FormattableString.Invariant($"{weaponName}: ракета сорвана или уклонена."),
                    missile.LauncherIndex,
                    missile.TargetId,
                    HitChance: hitChance));
            }
        }

        state.MissileList.Clear();
        state.MissileList.AddRange(remaining);
    }

    private static void UpdateShields(
        CombatState state,
        ShipCombatProfile profile,
        double dt,
        List<CombatEvent> events,
        ref bool triggeredOverheat)
    {
        if (dt <= 0.0)
        {
            return;
        }

        if (state.ShieldRegenDelayRemaining > Epsilon)
        {
            state.ShieldRegenDelayRemaining = Math.Max(0.0, state.ShieldRegenDelayRemaining - dt);
            return;
        }

        if (profile.ShieldRegenPerSecond <= 0.0)
        {
            return;
        }

        for (int i = 0; i < profile.ShieldArcCount; i++)
        {
            double max = profile.ShieldCapacityPerArc;
            double current = state.ShieldArcArray[i];
            if (max <= 0.0 || current >= max - Epsilon)
            {
                continue;
            }

            double desired = Math.Min(max - current, profile.ShieldRegenPerSecond * dt);
            if (desired <= 0.0)
            {
                continue;
            }

            double affordable = desired;
            if (profile.ShieldRegenEnergyPerPoint > 0.0)
            {
                affordable = Math.Min(desired, state.SysCharge / profile.ShieldRegenEnergyPerPoint);
            }

            if (affordable <= 1e-12)
            {
                continue;
            }

            if (profile.ShieldRegenEnergyPerPoint > 0.0)
            {
                state.SysCharge = Math.Max(0.0, state.SysCharge - (affordable * profile.ShieldRegenEnergyPerPoint));
            }

            double after = Math.Min(max, current + affordable);
            double added = after - current;
            state.ShieldArcArray[i] = after;
            ShieldArc arc = ShieldGeometry.ArcFromIndex(i);
            if (added > 0.0 && profile.ShieldRegenHeatPerPoint > 0.0)
            {
                AddHeat(state, profile, added * profile.ShieldRegenHeatPerPoint, events, ref triggeredOverheat);
            }

            if (current < max - Epsilon && after >= max - Epsilon)
            {
                events.Add(new CombatEvent(
                    CombatEventType.ShieldRestored,
                    FormattableString.Invariant($"Щит ({CombatMessages.ArcName(arc)}) восстановлен."),
                    Arc: arc,
                    Amount: after,
                    Remaining: after));
            }
        }
    }

    private static void AddHeat(
        CombatState state,
        ShipCombatProfile profile,
        double amount,
        List<CombatEvent> events,
        ref bool triggeredOverheat)
    {
        if (!double.IsFinite(amount) || amount <= 0.0)
        {
            return;
        }

        state.Heat = Math.Min(profile.MaxHeat, Math.Max(0.0, state.Heat + amount));
        if (state.Overheated || state.Heat < profile.OverheatThreshold)
        {
            return;
        }

        state.Overheated = true;
        state.OverheatLockoutRemaining = profile.OverheatLockoutSeconds;
        triggeredOverheat = true;
        for (int i = 0; i < profile.Weapons.Count; i++)
        {
            WeaponSlotState slot = state.WeaponList[i];
            if (slot.BeamActive)
            {
                WeaponBlueprint weapon = profile.Weapons[i];
                slot.BeamActive = false;
                slot.CooldownRemaining = Math.Max(slot.CooldownRemaining, weapon.CooldownSeconds);
                events.Add(new CombatEvent(
                    CombatEventType.BeamStopped,
                    FormattableString.Invariant($"{weapon.Name}: луч прерван перегревом."),
                    i,
                    state.TargetId,
                    Remaining: slot.CooldownRemaining));
            }
        }

        events.Add(new CombatEvent(
            CombatEventType.Overheated,
            FormattableString.Invariant($"Перегрев! Оружие заблокировано на {profile.OverheatLockoutSeconds:0.##} с."),
            Amount: state.Heat,
            Remaining: state.OverheatLockoutRemaining));
    }

    private static void StopBeam(
        CombatState state,
        WeaponSlotState slot,
        WeaponBlueprint weapon,
        string reason,
        List<CombatEvent> events)
    {
        slot.BeamActive = false;
        slot.CooldownRemaining = Math.Max(slot.CooldownRemaining, weapon.CooldownSeconds);
        events.Add(new CombatEvent(
            CombatEventType.BeamStopped,
            FormattableString.Invariant($"{weapon.Name}: луч выключен ({reason})."),
            slot.Index,
            state.TargetId,
            Remaining: slot.CooldownRemaining));
    }

    private static CombatCommandResult? ValidateFireGeometry(WeaponBlueprint weapon, double distance, double angle)
    {
        if (angle > weapon.FiringArcDegrees + Epsilon)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.OutsideFiringArc,
                CombatMessages.Reject(CombatRejectReason.OutsideFiringArc));
        }

        if (distance < weapon.MinRange - Epsilon)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.TooClose,
                CombatMessages.Reject(CombatRejectReason.TooClose));
        }

        if (distance > weapon.MaxRange + Epsilon)
        {
            return CombatCommandResult.Reject(
                CombatRejectReason.OutOfRange,
                CombatMessages.Reject(CombatRejectReason.OutOfRange));
        }

        return null;
    }

    private static double ResolveDirectHitChance(
        WeaponBlueprint weapon,
        double distance,
        double angle,
        CombatContext context)
    {
        double rangeFactor = weapon.RangeFactor(distance);
        double angleRatio = CombatRules.Clamp(angle / weapon.FiringArcDegrees, 0.0, 1.0);
        double aimFactor = 1.0 - (CombatRules.AimPenalty * angleRatio);
        double evasion = CombatRules.Clamp(context.TargetEvasion, 0.0, CombatRules.MaxEvasion);
        double ecmFactor = context.TargetEcmActive ? CombatRules.EcmAccuracyMultiplier : 1.0;
        double chance = weapon.BaseAccuracy * rangeFactor * aimFactor * (1.0 - evasion) * ecmFactor;
        return CombatRules.Clamp(chance, 0.0, 1.0);
    }

    private static double ResolveMissileHitChance(double baseAccuracy, CombatContext context)
    {
        double evasion = CombatRules.Clamp(context.TargetEvasion, 0.0, CombatRules.MaxEvasion);
        if (context.TargetEcmActive)
        {
            evasion = Math.Min(CombatRules.MaxEvasion, evasion + CombatRules.EcmMissileEvasionBonus);
        }

        double chance = baseAccuracy * (1.0 - evasion);
        return CombatRules.Clamp(chance, 0.0, 1.0);
    }

    private static double ClampCharge(double value, double capacity)
        => double.IsFinite(value) ? Math.Min(capacity, Math.Max(0.0, value)) : 0.0;

    private static void DestroyState(CombatState state)
    {
        state.Locked = false;
        state.LockTargetId = 0;
        state.LockProgress = 0.0;
        state.TargetId = 0;
        state.EcmActiveRemaining = 0.0;
        state.Overheated = false;
        state.OverheatLockoutRemaining = 0.0;
        foreach (WeaponSlotState slot in state.WeaponList)
        {
            slot.BeamActive = false;
        }

        state.MissileList.Clear();
    }

    private static void NormalizeState(CombatState state, ShipCombatProfile profile)
    {
        if (!double.IsFinite(state.HullHp))
        {
            state.HullHp = profile.MaxHull;
        }

        state.HullHp = Math.Min(profile.MaxHull, Math.Max(0.0, state.HullHp));
        state.Heat = double.IsFinite(state.Heat) ? Math.Min(profile.MaxHeat, Math.Max(0.0, state.Heat)) : 0.0;
        state.WepCharge = ClampCharge(state.WepCharge, profile.WepCapacity);
        state.SysCharge = ClampCharge(state.SysCharge, profile.SysCapacity);
        state.EngCharge = ClampCharge(state.EngCharge, profile.EngCapacity);
        state.NormalizeShieldArcCount();
        state.ShieldRegenDelayRemaining = double.IsFinite(state.ShieldRegenDelayRemaining)
            ? Math.Max(0.0, state.ShieldRegenDelayRemaining)
            : 0.0;
        state.LockProgress = double.IsFinite(state.LockProgress)
            ? Math.Min(1.0, Math.Max(0.0, state.LockProgress))
            : 0.0;
        state.OverheatLockoutRemaining = double.IsFinite(state.OverheatLockoutRemaining)
            ? Math.Max(0.0, state.OverheatLockoutRemaining)
            : 0.0;
        state.EcmActiveRemaining = double.IsFinite(state.EcmActiveRemaining)
            ? Math.Max(0.0, state.EcmActiveRemaining)
            : 0.0;
        state.EcmCooldownRemaining = double.IsFinite(state.EcmCooldownRemaining)
            ? Math.Max(0.0, state.EcmCooldownRemaining)
            : 0.0;
        state.EcmChargesRemaining = Math.Max(0, Math.Min(profile.EcmChargesMax, state.EcmChargesRemaining));

        for (int i = 0; i < profile.Weapons.Count; i++)
        {
            WeaponBlueprint weapon = profile.Weapons[i];
            WeaponSlotState slot = state.WeaponList[i];
            slot.CooldownRemaining = double.IsFinite(slot.CooldownRemaining)
                ? Math.Min(weapon.CooldownSeconds, Math.Max(0.0, slot.CooldownRemaining))
                : 0.0;
            if (weapon.AmmoMax < 0)
            {
                slot.AmmoRemaining = -1;
            }
            else
            {
                slot.AmmoRemaining = Math.Min(weapon.AmmoMax, Math.Max(0, slot.AmmoRemaining));
            }
        }

        if (state.Destroyed)
        {
            DestroyState(state);
        }
    }
}
