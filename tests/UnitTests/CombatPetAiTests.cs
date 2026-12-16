using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.Pets;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class CombatPetAiTests
{
    [Fact]
    public void CreateState_InitializesDefaults_AndClampsLevel()
    {
        PetState state = PetAiModel.CreateState(PetCatalog.Get(PetCatalog.DuckyDinoId), level: 99, instanceSeed: 0x2A);
        Assert.Equal(PetCatalog.DuckyDinoId, state.DefinitionKey);
        Assert.Equal(PetProgression.MaxLevel, state.Level);
        Assert.Equal(PetProgression.MaxHealth(PetCatalog.Get(PetCatalog.DuckyDinoId), PetProgression.MaxLevel), state.Health, 9);
        Assert.Equal(PetRules.DefaultAffection, state.Affection, 9);
        Assert.Equal(PetRules.DefaultMood, state.Mood, 9);
        Assert.Equal(PetRules.DefaultHunger, state.Hunger, 9);
        Assert.Equal(PetRules.DefaultFatigue, state.Fatigue, 9);
        Assert.Equal(PetAiMode.Follow, state.Mode);
        Assert.Equal(0, state.Tick);
        Assert.Equal("pet-000000000000002a", state.PetId);
        Assert.Equal("Утёнок-динозавр", state.Name);

        PetState low = PetAiModel.CreateState(PetCatalog.Get(PetCatalog.DuckyDinoId), level: -3, name: "Кряк", position: new Vector3D(1, 2, 3));
        Assert.Equal(1, low.Level);
        Assert.Equal("Кряк", low.Name);
        Assert.Equal(new Vector3D(1, 2, 3), low.Position);

        PetState broken = PetAiModel.CreateState(PetCatalog.Get(PetCatalog.DuckyDinoId), position: new Vector3D(double.NaN, 0, 0));
        Assert.Equal(Vector3D.Zero, broken.Position);
    }

    [Fact]
    public void Follow_MovesTowardOwner_AndStopsWithinDistance()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        double followDistance = PetRules.FollowDistance(PetCatalog.Get(PetCatalog.DuckyDinoId));
        Assert.Equal(1.2, followDistance, 9);

        PetContext context = CombatPetTestKit.Context(ownerX: 10.0);
        for (int i = 0; i < 40; i++)
        {
            PetAiModel.Step(state, context, 0.1);
        }

        double distance = (context.OwnerPosition - state.Position).Length;
        Assert.InRange(distance, 0.0, followDistance + 1e-6);
        Assert.Equal(Vector3D.Zero, state.Velocity);
        Assert.True(state.Position.X > 8.5);
        Assert.Equal(40, state.Tick);
    }

    [Fact]
    public void Follow_TeleportsWhenTooFarBehind()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        PetContext context = CombatPetTestKit.Context(ownerX: 100.0);
        PetStepResult result = PetAiModel.Step(state, context, 0.1);
        Assert.Equal(0, result.Tick);
        Assert.Equal(1, state.Tick);
        Assert.Contains(result.Events, item => item.Type == PetEventType.Teleported);
        double distance = (context.OwnerPosition - state.Position).Length;
        Assert.Equal(PetRules.FollowDistance(PetCatalog.Get(PetCatalog.DuckyDinoId)), distance, 6);
        Assert.Equal(Vector3D.Zero, state.Velocity);
    }

    [Fact]
    public void Follow_AvoidsObstacle_AndNeverPenetrates()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        PetDefinition definition = PetCatalog.Get(PetCatalog.DuckyDinoId);
        double followDistance = PetRules.FollowDistance(definition);
        var obstacle = CombatPetTestKit.Obstacle(1, 4.0, 0.0, 1.0);
        PetContext context = CombatPetTestKit.Context(ownerX: 8.0, obstacles: new[] { obstacle });
        double minDistance = obstacle.Radius + PetRules.BodyRadius;
        double maxLateral = 0.0;
        for (int i = 0; i < 200; i++)
        {
            PetAiModel.Step(state, context, 0.1);
            double dx = state.Position.X - obstacle.Center.X;
            double dz = state.Position.Z - obstacle.Center.Z;
            double obstacleDistance = Math.Sqrt((dx * dx) + (dz * dz));
            Assert.True(obstacleDistance >= minDistance - 1e-6, $"питомец проник в препятствие на шаге {i}: {obstacleDistance}");
            maxLateral = Math.Max(maxLateral, Math.Abs(state.Position.Z));
        }

        double ownerDistance = (context.OwnerPosition - state.Position).Length;
        Assert.InRange(ownerDistance, 0.0, followDistance + 0.05);
        Assert.True(maxLateral > 0.5, $"питомец не обошёл препятствие (Z={maxLateral})");
    }

    [Fact]
    public void Stay_StopsMovement_AndRecoversFatigue()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId, x: 2.0, z: 2.0);
        state.Fatigue = 50.0;
        PetContext first = CombatPetTestKit.Context(ownerX: 10.0, ownerZ: 10.0, command: PetCommand.Stay);
        PetStepResult result = PetAiModel.Step(state, first, 0.1);
        Assert.True(result.CommandResult!.Accepted);
        Assert.Equal(PetAiMode.Stay, state.Mode);
        Assert.Contains(result.Events, item => item.Type == PetEventType.ModeChanged);
        PetContext rest = CombatPetTestKit.Context(ownerX: 10.0, ownerZ: 10.0);
        for (int i = 0; i < 9; i++)
        {
            PetAiModel.Step(state, rest, 0.1);
        }

        Assert.Equal(new Vector3D(2.0, 0.0, 2.0), state.Position);
        Assert.Equal(Vector3D.Zero, state.Velocity);
        Assert.Equal(47.5, state.Fatigue, 6);
        Assert.Equal(10.0 + (PetRules.HungerRatePerSecond * PetRules.StayHungerMultiplier), state.Hunger, 6);
        Assert.Equal(PetAiMode.Stay, state.Mode);
    }

    [Fact]
    public void Return_MovesToOwner_AndSwitchesToFollow()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.CrocoVileId, x: 5.0);
        PetContext start = CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Return);
        PetStepResult first = PetAiModel.Step(state, start, 0.1);
        Assert.True(first.CommandResult!.Accepted);
        Assert.Equal(PetAiMode.Return, state.Mode);
        bool returned = false;
        PetContext rest = CombatPetTestKit.Context(ownerX: 0.0);
        for (int i = 0; i < 40 && !returned; i++)
        {
            PetStepResult step = PetAiModel.Step(state, rest, 0.1);
            returned = step.Events.Any(item => item.Type == PetEventType.Returned);
        }

        Assert.True(returned);
        Assert.Equal(PetAiMode.Follow, state.Mode);
        Assert.True((rest.OwnerPosition - state.Position).Length <= PetRules.FollowDistance(PetCatalog.Get(PetCatalog.CrocoVileId)) + 1e-6);
    }

    [Fact]
    public void Attack_RejectsNoTarget_AndInvalidTarget()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        PetContext empty = CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Attack);
        PetStepResult none = PetAiModel.Step(state, empty, 0.1);
        Assert.False(none.CommandResult!.Accepted);
        Assert.Equal(PetRejectReason.NoTarget, none.CommandResult.Reason);
        Assert.Equal(PetAiMode.Follow, state.Mode);
        Assert.Empty(none.Effects);

        PetContext oneHostile = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Attack,
            targetId: 99,
            hostiles: new[] { CombatPetTestKit.Hostile(1, 1.0) });
        PetStepResult invalid = PetAiModel.Step(state, oneHostile, 0.1);
        Assert.False(invalid.CommandResult!.Accepted);
        Assert.Equal(PetRejectReason.InvalidTarget, invalid.CommandResult.Reason);
        Assert.Contains(invalid.Events, item => item.Type == PetEventType.CommandRejected);

        PetContext autoTarget = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Attack,
            hostiles: new[] { CombatPetTestKit.Hostile(3, 1.0) });
        PetStepResult accepted = PetAiModel.Step(state, autoTarget, 0.1);
        Assert.True(accepted.CommandResult!.Accepted);
        Assert.Equal(PetAiMode.Attack, state.Mode);
        Assert.Equal(3, state.TargetId);
        Assert.Contains(accepted.Effects, effect => effect.Kind == PetEffectKind.Damage && effect.TargetId == 3);
    }

    [Fact]
    public void Attack_DealsDamageWithinRange_WithFormulaAndCooldown()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        state.SpecialCooldownRemaining = 100.0;
        PetContext context = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Attack,
            targetId: 1,
            hostiles: new[] { CombatPetTestKit.Hostile(1, 1.0) });
        PetStepResult result = PetAiModel.Step(state, context, 0.1);
        Assert.True(result.CommandResult!.Accepted);
        double multiplier = 1.0;
        multiplier *= 1.0 + (PetRules.AffectionDamageMaxBonus * (30.0 / 100.0));
        multiplier *= PetRules.MoodDamageMin + ((PetRules.MoodDamageMax - PetRules.MoodDamageMin) * (60.0 / 100.0));
        multiplier *= PetRules.AggressiveDamageMultiplier;
        double expected = 7.0 * multiplier;
        PetEffect damage = Assert.Single(result.Effects);
        Assert.Equal(PetEffectKind.Damage, damage.Kind);
        Assert.Equal(PetEffectTarget.Hostile, damage.Target);
        Assert.Equal(1, damage.TargetId);
        Assert.Equal(expected, damage.Amount, 9);
        Assert.Equal("ducky-dino-peck", damage.AbilityId);
        Assert.Equal(state.PetId, damage.SourcePetId);
        Assert.Equal(0.85 * PetRules.AggressiveCooldownMultiplier, state.BasicCooldownRemaining, 9);
        Assert.Contains(result.Events, item => item.Type == PetEventType.BasicAttack);
    }

    [Fact]
    public void Attack_ChasesTarget_ThenAttacks()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        PetContext context = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Attack,
            targetId: 1,
            hostiles: new[] { CombatPetTestKit.Hostile(1, 5.0) });
        bool attacked = false;
        for (int i = 0; i < 30 && !attacked; i++)
        {
            PetStepResult step = PetAiModel.Step(state, context, 0.1);
            attacked = step.Effects.Any(effect =>
                effect.Kind == PetEffectKind.Damage && effect.AbilityId == "ducky-dino-peck");
        }

        Assert.True(attacked);
        Assert.True(state.Position.X > 3.0);
        Assert.True(state.Position.X <= 5.0);
        Assert.Equal(PetAiMode.Attack, state.Mode);
    }

    [Fact]
    public void Defend_AcquiresNearestThreat_AndAttacks()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId, x: 2.0);
        PetContext context = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Defend,
            hostiles: new[]
            {
                CombatPetTestKit.Hostile(6, 3.0),
                CombatPetTestKit.Hostile(3, 2.0),
            });
        PetStepResult result = PetAiModel.Step(state, context, 0.1);
        Assert.True(result.CommandResult!.Accepted);
        Assert.Equal(PetAiMode.Defend, state.Mode);
        Assert.Equal(3, state.TargetId);
        Assert.Contains(result.Effects, effect => effect.Kind == PetEffectKind.Damage && effect.TargetId == 3);
    }

    [Fact]
    public void Defend_IgnoresThreatsOutsideRadius()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        PetContext context = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Defend,
            hostiles: new[] { CombatPetTestKit.Hostile(5, 50.0) });
        PetStepResult result = PetAiModel.Step(state, context, 0.1);
        Assert.True(result.CommandResult!.Accepted);
        Assert.Equal(PetAiMode.Defend, state.Mode);
        Assert.Equal(0, state.TargetId);
        Assert.Empty(result.Effects);
        Assert.Equal(0.0, state.Position.X, 9);
    }

    [Fact]
    public void BasicAttack_RespectsCooldown_AndRecovers()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        state.SpecialCooldownRemaining = 100.0;
        PetContext context = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Attack,
            targetId: 1,
            hostiles: new[] { CombatPetTestKit.Hostile(1, 1.0) });
        PetStepResult first = PetAiModel.Step(state, context, 0.1);
        Assert.Single(first.Effects);
        PetStepResult second = PetAiModel.Step(state, context, 0.1);
        Assert.Empty(second.Effects);
        Assert.Equal(0.7225 - 0.1, state.BasicCooldownRemaining, 9);

        int attacks = 0;
        for (int i = 0; i < 20; i++)
        {
            PetStepResult step = PetAiModel.Step(state, context, 0.1);
            attacks += step.Effects.Count(effect => effect.Kind == PetEffectKind.Damage);
        }

        Assert.True(attacks >= 2, $"ожидалось не менее двух атак, получено {attacks}");
    }

    [Fact]
    public void DecoyCat_Special_TauntsHostilesInRadiusSortedById()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DecoyCatId);
        PetContext context = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Special,
            hostiles: new[]
            {
                CombatPetTestKit.Hostile(9, 20.0),
                CombatPetTestKit.Hostile(5, 4.0),
                CombatPetTestKit.Hostile(2, 6.0),
            });
        PetStepResult result = PetAiModel.Step(state, context, 0.1);
        Assert.True(result.CommandResult!.Accepted);
        Assert.Equal(2, result.Effects.Count);
        Assert.Equal(new[] { 2, 5 }, result.Effects.Select(effect => effect.TargetId).ToArray());
        foreach (PetEffect effect in result.Effects)
        {
            Assert.Equal(PetEffectKind.Taunt, effect.Kind);
            Assert.Equal(PetEffectTarget.Hostile, effect.Target);
            Assert.Equal(5.0, effect.Duration, 9);
            Assert.Equal("decoy-cat-phantom", effect.AbilityId);
        }

        Assert.True(result.DecoyActive);
        Assert.Equal(5.0, result.DecoyRemaining, 9);
        Assert.Equal(state.Position, result.DecoyPosition);
        Assert.Equal(12.0, state.SpecialCooldownRemaining, 9);
        Assert.Contains(result.Events, item => item.Type == PetEventType.SpecialUsed);
        Assert.Contains(result.Events, item => item.Type == PetEventType.DecoyStarted);
        Assert.Contains(result.Events, item => item.Type == PetEventType.CommandAccepted);
    }

    [Fact]
    public void Special_CooldownRejects_AndThenExpires()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DecoyCatId);
        PetThreat[] hostiles = { CombatPetTestKit.Hostile(1, 4.0) };
        PetContext cast = CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Special, hostiles: hostiles);
        PetStepResult first = PetAiModel.Step(state, cast, 0.1);
        Assert.True(first.CommandResult!.Accepted);
        Assert.Equal(12.0, state.SpecialCooldownRemaining, 9);

        PetStepResult blocked = PetAiModel.Step(state, cast, 0.1);
        Assert.False(blocked.CommandResult!.Accepted);
        Assert.Equal(PetRejectReason.Cooldown, blocked.CommandResult.Reason);
        Assert.Empty(blocked.Effects);

        PetContext idle = CombatPetTestKit.Context(ownerX: 0.0, hostiles: hostiles);
        for (int i = 0; i < 120; i++)
        {
            PetAiModel.Step(state, idle, 0.1);
        }

        Assert.Equal(0.0, state.SpecialCooldownRemaining, 9);
        PetStepResult again = PetAiModel.Step(state, cast, 0.1);
        Assert.True(again.CommandResult!.Accepted);
        Assert.NotEmpty(again.Effects);
    }

    [Fact]
    public void Special_RejectsNoSpecialNoTargetOutOfRangeExhaustedAndLowAffection()
    {
        PetState capybara = CombatPetTestKit.Spawn(PetCatalog.NapCapybaraId);
        PetStepResult noSpecial = PetAiModel.Step(
            capybara,
            CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Special),
            0.1);
        Assert.False(noSpecial.CommandResult!.Accepted);
        Assert.Equal(PetRejectReason.NoSpecial, noSpecial.CommandResult.Reason);

        PetState ducky = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        PetStepResult noTarget = PetAiModel.Step(
            ducky,
            CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Special),
            0.1);
        Assert.Equal(PetRejectReason.NoTarget, noTarget.CommandResult!.Reason);

        PetStepResult outOfRange = PetAiModel.Step(
            ducky,
            CombatPetTestKit.Context(
                ownerX: 0.0,
                command: PetCommand.Special,
                hostiles: new[] { CombatPetTestKit.Hostile(1, 50.0) }),
            0.1);
        Assert.Equal(PetRejectReason.OutOfRange, outOfRange.CommandResult!.Reason);
        Assert.Equal(0.0, ducky.SpecialCooldownRemaining, 9);

        PetState tired = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        tired.Fatigue = 85.0;
        PetStepResult exhausted = PetAiModel.Step(
            tired,
            CombatPetTestKit.Context(
                ownerX: 0.0,
                command: PetCommand.Special,
                hostiles: new[] { CombatPetTestKit.Hostile(1, 1.0) }),
            0.1);
        Assert.Equal(PetRejectReason.Exhausted, exhausted.CommandResult!.Reason);
        Assert.Equal(0.0, tired.SpecialCooldownRemaining, 9);

        PetState lonely = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        lonely.Affection = 10.0;
        PetContext targetNear = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Special,
            hostiles: new[] { CombatPetTestKit.Hostile(1, 1.0) });
        PetStepResult lowAffectionSpecial = PetAiModel.Step(lonely, targetNear, 0.1);
        Assert.Equal(PetRejectReason.LowAffection, lowAffectionSpecial.CommandResult!.Reason);

        PetContext attackNear = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Attack,
            targetId: 1,
            hostiles: new[] { CombatPetTestKit.Hostile(1, 1.0) });
        PetStepResult lowAffectionAttack = PetAiModel.Step(lonely, attackNear, 0.1);
        Assert.Equal(PetRejectReason.LowAffection, lowAffectionAttack.CommandResult!.Reason);

        PetStepResult follow = PetAiModel.Step(
            lonely,
            CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Follow),
            0.1);
        Assert.True(follow.CommandResult!.Accepted);
    }

    [Fact]
    public void Healer_HealsOwnerAndSelf_WithPowerScale()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.SugarSlimeId, level: 3);
        PetStepResult result = PetAiModel.Step(
            state,
            CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Special),
            0.0);
        Assert.True(result.CommandResult!.Accepted);
        Assert.Equal(2, result.Effects.Count);
        PetEffect ownerHeal = result.Effects[0];
        Assert.Equal(PetEffectKind.Heal, ownerHeal.Kind);
        Assert.Equal(PetEffectTarget.Owner, ownerHeal.Target);
        Assert.Equal(CombatPetTestKit.OwnerId, ownerHeal.TargetId);
        Assert.Equal(18.0 * PetProgression.PowerScale(3), ownerHeal.Amount, 9);
        PetEffect selfHeal = result.Effects[1];
        Assert.Equal(PetEffectKind.Heal, selfHeal.Kind);
        Assert.Equal(PetEffectTarget.Self, selfHeal.Target);
        Assert.Equal(0, selfHeal.TargetId);
        Assert.Equal(12.0 * PetProgression.PowerScale(3), selfHeal.Amount, 9);
    }

    [Fact]
    public void CrocoVile_Special_DamagesPrimaryAndFearsAllInRadius()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.CrocoVileId);
        PetContext context = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Special,
            hostiles: new[]
            {
                CombatPetTestKit.Hostile(8, 20.0),
                CombatPetTestKit.Hostile(4, 3.0),
                CombatPetTestKit.Hostile(2, 1.5),
            });
        PetStepResult result = PetAiModel.Step(state, context, 0.0);
        Assert.True(result.CommandResult!.Accepted);
        Assert.Equal(3, result.Effects.Count);

        double multiplier = (1.0 + (PetRules.AffectionDamageMaxBonus * 0.3))
            * (PetRules.MoodDamageMin + ((PetRules.MoodDamageMax - PetRules.MoodDamageMin) * 0.6))
            * PetRules.AggressiveDamageMultiplier;
        PetEffect damage = result.Effects[0];
        Assert.Equal(PetEffectKind.Damage, damage.Kind);
        Assert.Equal(2, damage.TargetId);
        Assert.Equal(20.0 * multiplier, damage.Amount, 9);

        Assert.Equal(PetEffectKind.Fear, result.Effects[1].Kind);
        Assert.Equal(2, result.Effects[1].TargetId);
        Assert.Equal(3.0, result.Effects[1].Duration, 9);
        Assert.Equal(PetEffectKind.Fear, result.Effects[2].Kind);
        Assert.Equal(4, result.Effects[2].TargetId);
        Assert.Equal(3.0, result.Effects[2].Duration, 9);
        Assert.Equal(11.0, state.SpecialCooldownRemaining, 9);
        Assert.False(result.DecoyActive);
    }

    [Fact]
    public void Guardian_ShieldOwner_AutoTriggersInDefend_WhenThreatNear()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.VoidPupId, x: 1.0);
        PetContext context = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Defend,
            hostiles: new[] { CombatPetTestKit.Hostile(5, 2.0) });
        PetStepResult result = PetAiModel.Step(state, context, 0.1);
        Assert.True(result.CommandResult!.Accepted);
        Assert.Contains(result.Effects, effect =>
            effect.Kind == PetEffectKind.Shield
            && effect.Target == PetEffectTarget.Owner
            && effect.TargetId == CombatPetTestKit.OwnerId
            && Math.Abs(effect.Amount - 12.0) < 1e-9
            && Math.Abs(effect.Duration - 5.0) < 1e-9);
        Assert.Contains(result.Effects, effect =>
            effect.Kind == PetEffectKind.Fear
            && effect.Target == PetEffectTarget.Hostile
            && effect.TargetId == 5
            && Math.Abs(effect.Duration - 2.0) < 1e-9);
        Assert.Contains(result.Effects, effect => effect.Kind == PetEffectKind.Damage && effect.TargetId == 5);
        Assert.Equal(10.0, state.SpecialCooldownRemaining, 9);
    }

    [Fact]
    public void Decoy_ExpiresAfterDuration_AndEmitsDecoyEnded()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DecoyCatId);
        PetContext cast = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Special,
            hostiles: new[] { CombatPetTestKit.Hostile(1, 4.0) });
        PetStepResult first = PetAiModel.Step(state, cast, 0.1);
        Assert.True(first.DecoyActive);
        int ended = 0;
        PetStepResult last = first;
        PetContext idle = CombatPetTestKit.Context(ownerX: 0.0, hostiles: new[] { CombatPetTestKit.Hostile(1, 4.0) });
        for (int i = 0; i < 50; i++)
        {
            last = PetAiModel.Step(state, idle, 0.1);
            ended += last.Events.Count(item => item.Type == PetEventType.DecoyEnded);
            if (i < 48)
            {
                Assert.True(state.DecoySecondsRemaining > 0.0);
            }
        }

        Assert.Equal(0.0, state.DecoySecondsRemaining, 9);
        Assert.False(last.DecoyActive);
        Assert.Equal(1, ended);
    }

    [Fact]
    public void Decoy_AutoTriggersInDefend_WhenThreatNear()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DecoyCatId, x: 1.0);
        PetContext context = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Defend,
            hostiles: new[] { CombatPetTestKit.Hostile(4, 4.0) });
        PetStepResult result = PetAiModel.Step(state, context, 0.1);
        Assert.True(result.CommandResult!.Accepted);
        Assert.Contains(result.Effects, effect => effect.Kind == PetEffectKind.Taunt && effect.TargetId == 4);
        Assert.True(result.DecoyActive);
        Assert.Equal(12.0, state.SpecialCooldownRemaining, 9);
        Assert.Equal(4, state.TargetId);
    }

    [Fact]
    public void Flee_TriggersAtLowHealth_RunsToOwner_AndRespectsCooldown()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId, x: 5.0);
        state.Health = 12.0;
        PetContext attack = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Attack,
            targetId: 1,
            hostiles: new[] { CombatPetTestKit.Hostile(1, 5.5) });
        PetStepResult first = PetAiModel.Step(state, attack, 0.1);
        Assert.True(first.CommandResult!.Accepted);
        Assert.Equal(PetAiMode.Flee, first.Mode);
        Assert.Contains(first.Events, item => item.Type == PetEventType.FleeTriggered);
        Assert.Equal(0, state.TargetId);
        Assert.Equal(PetRules.FleeCooldownSeconds, state.FleeCooldownRemaining, 9);
        Assert.True(state.Position.X < 5.0);

        bool ended = false;
        PetContext idle = CombatPetTestKit.Context(ownerX: 0.0);
        for (int i = 0; i < 40 && !ended; i++)
        {
            PetStepResult step = PetAiModel.Step(state, idle, 0.1);
            ended = step.Events.Any(item => item.Type == PetEventType.FleeEnded);
        }

        Assert.True(ended);
        Assert.Equal(PetAiMode.Follow, state.Mode);
        Assert.True((idle.OwnerPosition - state.Position).Length <= 1.2 + 1e-6);
        Assert.True(state.FleeCooldownRemaining > 0.0);

        PetContext attackAgain = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Attack,
            targetId: 1,
            hostiles: new[] { CombatPetTestKit.Hostile(1, 0.5) });
        PetStepResult noFlee = PetAiModel.Step(state, attackAgain, 0.1);
        Assert.True(noFlee.CommandResult!.Accepted);
        Assert.NotEqual(PetAiMode.Flee, state.Mode);
        Assert.DoesNotContain(noFlee.Events, item => item.Type == PetEventType.FleeTriggered);

        state.FleeCooldownRemaining = 0.0;
        PetStepResult fleesAgain = PetAiModel.Step(state, attackAgain, 0.1);
        Assert.Contains(fleesAgain.Events, item => item.Type == PetEventType.FleeTriggered);
        Assert.Equal(PetRules.FleeCooldownSeconds, state.FleeCooldownRemaining, 9);
    }

    [Fact]
    public void Skittish_FleesEarlier_ThanNormalPet()
    {
        PetState cat = CombatPetTestKit.Spawn(PetCatalog.DecoyCatId, x: 5.0);
        cat.Health = 20.0; // 34.5 % — выше базовых 25 %, но ниже порога пугливых 40 %
        PetContext catContext = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Attack,
            targetId: 1,
            hostiles: new[] { CombatPetTestKit.Hostile(1, 4.0) });
        PetStepResult catResult = PetAiModel.Step(cat, catContext, 0.1);
        Assert.Equal(PetAiMode.Flee, catResult.Mode);
        Assert.Contains(catResult.Events, item => item.Type == PetEventType.FleeTriggered);

        PetState ducky = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId, x: 5.0);
        ducky.Health = 18.6; // 30 % — выше базового порога 25 %
        PetContext duckyContext = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Attack,
            targetId: 1,
            hostiles: new[] { CombatPetTestKit.Hostile(1, 4.0) });
        PetStepResult duckyResult = PetAiModel.Step(ducky, duckyContext, 0.1);
        Assert.Equal(PetAiMode.Attack, duckyResult.Mode);
        Assert.DoesNotContain(duckyResult.Events, item => item.Type == PetEventType.FleeTriggered);
    }

    [Fact]
    public void ApplyDamage_ArmorAndDowned_AndHealRevives()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.MossTortoiseId);
        double mitigated = PetAiModel.ApplyDamage(state, 100.0);
        Assert.Equal(55.0, mitigated, 9);
        Assert.Equal(125.0, state.Health, 9);
        Assert.Equal(PetAiMode.Follow, state.Mode);

        double overkill = PetAiModel.ApplyDamage(state, 1000.0);
        Assert.Equal(550.0, overkill, 9);
        Assert.Equal(0.0, state.Health, 9);
        Assert.Equal(PetAiMode.Downed, state.Mode);
        Assert.Equal(Vector3D.Zero, state.Velocity);
        Assert.Equal(0.0, PetAiModel.ApplyDamage(state, 10.0), 9);

        PetStepResult downed = PetAiModel.Step(
            state,
            CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Follow),
            0.1);
        Assert.False(downed.CommandResult!.Accepted);
        Assert.Equal(PetRejectReason.Downed, downed.CommandResult.Reason);
        Assert.Equal(PetAiMode.Downed, downed.Mode);
        Assert.Equal(1, state.Tick);
        Assert.Equal(Vector3D.Zero, state.Velocity);

        double healed = PetAiModel.Heal(state, 10.0);
        Assert.Equal(10.0, healed, 9);
        Assert.Equal(10.0, state.Health, 9);
        Assert.Equal(PetAiMode.Follow, state.Mode);

        double capped = PetAiModel.Heal(state, 10000.0);
        Assert.Equal(170.0, capped, 9);
        Assert.Equal(180.0, state.Health, 9);
    }

    [Fact]
    public void Hunger_GrowsAndFeedReduces_NoFoodRejected()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        PetContext idle = CombatPetTestKit.Context(ownerX: 0.0);
        for (int i = 0; i < 100; i++)
        {
            PetAiModel.Step(state, idle, 0.1);
        }

        Assert.Equal(14.0, state.Hunger, 5);
        double moodBeforeFeed = state.Mood;
        double affectionBeforeFeed = state.Affection;

        PetStepResult noFood = PetAiModel.Step(
            state,
            CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Feed, food: false),
            0.1);
        Assert.False(noFood.CommandResult!.Accepted);
        Assert.Equal(PetRejectReason.NoFood, noFood.CommandResult.Reason);

        PetStepResult fed = PetAiModel.Step(
            state,
            CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Feed, food: true),
            0.1);
        Assert.True(fed.CommandResult!.Accepted);
        Assert.Contains(fed.Events, item => item.Type == PetEventType.Fed);
        Assert.True(state.Hunger < 0.1);
        Assert.True(state.Mood > moodBeforeFeed);
        Assert.True(state.Affection > affectionBeforeFeed + 3.9);
    }

    [Fact]
    public void Gluttonous_HungryFaster()
    {
        PetState slime = CombatPetTestKit.Spawn(PetCatalog.SugarSlimeId);
        PetState ducky = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        PetContext idle = CombatPetTestKit.Context(ownerX: 0.0);
        for (int i = 0; i < 100; i++)
        {
            PetAiModel.Step(slime, idle, 0.1);
            PetAiModel.Step(ducky, idle, 0.1);
        }

        Assert.Equal(16.0, slime.Hunger, 5);
        Assert.Equal(14.0, ducky.Hunger, 5);
        Assert.True(slime.Hunger > ducky.Hunger);
    }

    [Fact]
    public void Fatigue_MovementStaySpeedAndExhaustion()
    {
        PetState moving = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        PetContext farOwner = CombatPetTestKit.Context(ownerX: 6.0);
        for (int i = 0; i < 5; i++)
        {
            PetAiModel.Step(moving, farOwner, 0.1);
        }

        Assert.Equal(0.5, moving.Fatigue, 5);
        Assert.True(moving.Position.X > 2.0);

        PetState resting = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        resting.Fatigue = 50.0;
        PetAiModel.Step(resting, CombatPetTestKit.Context(ownerX: 10.0, command: PetCommand.Stay), 0.1);
        for (int i = 0; i < 9; i++)
        {
            PetAiModel.Step(resting, CombatPetTestKit.Context(ownerX: 10.0), 0.1);
        }

        Assert.Equal(47.5, resting.Fatigue, 5);

        PetState fresh = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        PetState tired = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        tired.Fatigue = 85.0;
        PetAiModel.Step(fresh, CombatPetTestKit.Context(ownerX: 6.0), 0.1);
        PetAiModel.Step(tired, CombatPetTestKit.Context(ownerX: 6.0), 0.1);
        Assert.True(tired.Position.X < fresh.Position.X);
        Assert.Equal(0.4752, fresh.Position.X, 6);
        Assert.Equal(0.4752 * PetRules.FatigueSpeedMultiplier, tired.Position.X, 6);

        PetContext specialContext = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Special,
            hostiles: new[] { CombatPetTestKit.Hostile(1, 1.0) });
        PetStepResult exhausted = PetAiModel.Step(tired, specialContext, 0.1);
        Assert.Equal(PetRejectReason.Exhausted, exhausted.CommandResult!.Reason);
    }

    [Fact]
    public void Mood_DriftsDownWhenStarvingAndTired()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        state.Hunger = 100.0;
        state.Fatigue = 100.0;
        state.Affection = 0.0;
        state.Mood = 60.0;
        PetContext idle = CombatPetTestKit.Context(ownerX: 0.0);
        for (int i = 0; i < 50; i++)
        {
            PetAiModel.Step(state, idle, 0.1);
        }

        Assert.True(state.Mood < 35.0, $"mood={state.Mood}");
        Assert.True(state.Mood < 60.0);
    }

    [Fact]
    public void Play_ChangesNeeds_AndRejectsTiredAndLazy()
    {
        PetState ducky = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        PetStepResult played = PetAiModel.Step(
            ducky,
            CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Play),
            0.0);
        Assert.True(played.CommandResult!.Accepted);
        Assert.Equal(60.0 + (PetRules.PlayMoodBonus * PetRules.PlayfulMoodMultiplier), ducky.Mood, 9);
        Assert.Equal(30.0 + PetRules.PlayAffectionBonus, ducky.Affection, 9);
        Assert.Equal(PetRules.PlayFatigueCost, ducky.Fatigue, 9);
        Assert.Contains(played.Events, item => item.Type == PetEventType.Played);

        PetState lazy = CombatPetTestKit.Spawn(PetCatalog.RustPenguinId);
        lazy.Fatigue = 60.0;
        PetStepResult lazyRefused = PetAiModel.Step(
            lazy,
            CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Play),
            0.0);
        Assert.False(lazyRefused.CommandResult!.Accepted);
        Assert.Equal(PetRejectReason.TooTired, lazyRefused.CommandResult.Reason);

        PetState exhausted = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        exhausted.Fatigue = 90.0;
        PetStepResult tiredRefused = PetAiModel.Step(
            exhausted,
            CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Play),
            0.0);
        Assert.Equal(PetRejectReason.TooTired, tiredRefused.CommandResult!.Reason);

        PetState duckyTired = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        duckyTired.Fatigue = 60.0;
        PetStepResult duckyPlayed = PetAiModel.Step(
            duckyTired,
            CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Play),
            0.0);
        Assert.True(duckyPlayed.CommandResult!.Accepted);
    }

    [Fact]
    public void Traits_Aggressive_Grumpy_Gluttonous_Playful_Jealous_AndLazyFollow()
    {
        PetState croco = CombatPetTestKit.Spawn(PetCatalog.CrocoVileId);
        croco.SpecialCooldownRemaining = 100.0;
        PetContext attack = CombatPetTestKit.Context(
            ownerX: 0.0,
            command: PetCommand.Attack,
            targetId: 1,
            hostiles: new[] { CombatPetTestKit.Hostile(1, 1.0) });
        PetStepResult crocoHit = PetAiModel.Step(croco, attack, 0.0);
        double multiplier = (1.0 + (PetRules.AffectionDamageMaxBonus * 0.3))
            * (PetRules.MoodDamageMin + ((PetRules.MoodDamageMax - PetRules.MoodDamageMin) * 0.6))
            * PetRules.AggressiveDamageMultiplier;
        Assert.Equal(11.0 * multiplier, Assert.Single(crocoHit.Effects).Amount, 9);
        Assert.Equal(1.05 * PetRules.AggressiveCooldownMultiplier, croco.BasicCooldownRemaining, 9);

        PetState ducky = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        PetAiModel.Step(ducky, CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Feed, food: true), 0.0);
        Assert.Equal(60.0 + PetRules.FeedMoodBonus, ducky.Mood, 9);
        Assert.Equal(30.0 + PetRules.FeedAffectionBonus, ducky.Affection, 9);
        Assert.Equal(0.0, ducky.Hunger, 9);

        PetState grumpy = CombatPetTestKit.Spawn(PetCatalog.CrocoVileId);
        PetAiModel.Step(grumpy, CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Feed, food: true), 0.0);
        Assert.Equal(60.0 + (PetRules.FeedMoodBonus * PetRules.GrumpyMoodMultiplier), grumpy.Mood, 9);
        Assert.Equal(30.0 + (PetRules.FeedAffectionBonus * PetRules.GrumpyAffectionMultiplier), grumpy.Affection, 9);

        PetState slime = CombatPetTestKit.Spawn(PetCatalog.SugarSlimeId);
        PetAiModel.Step(slime, CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Feed, food: true), 0.0);
        Assert.Equal(60.0 + (PetRules.FeedMoodBonus * PetRules.GluttonousFeedMoodMultiplier), slime.Mood, 9);
        Assert.Equal(0.0, slime.Hunger, 9);

        PetState playful = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        PetAiModel.Step(playful, CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Play), 0.0);
        Assert.Equal(60.0 + (PetRules.PlayMoodBonus * PetRules.PlayfulMoodMultiplier), playful.Mood, 9);

        PetState grumpyPlay = CombatPetTestKit.Spawn(PetCatalog.CrocoVileId);
        PetAiModel.Step(grumpyPlay, CombatPetTestKit.Context(ownerX: 0.0, command: PetCommand.Play), 0.0);
        Assert.Equal(60.0 + (PetRules.PlayMoodBonus * PetRules.GrumpyMoodMultiplier), grumpyPlay.Mood, 9);

        PetState jealousCalm = CombatPetTestKit.Spawn(PetCatalog.MimicGeckoId);
        PetState jealousMad = CombatPetTestKit.Spawn(PetCatalog.MimicGeckoId);
        PetContext calm = CombatPetTestKit.Context(ownerX: 0.0, otherPets: false);
        PetContext mad = CombatPetTestKit.Context(ownerX: 0.0, otherPets: true);
        for (int i = 0; i < 50; i++)
        {
            PetAiModel.Step(jealousCalm, calm, 0.1);
            PetAiModel.Step(jealousMad, mad, 0.1);
        }

        Assert.True(jealousMad.Mood < jealousCalm.Mood - 5.0);
        Assert.True(jealousCalm.Mood > 65.0);
        Assert.True(jealousMad.Mood < 62.0);

        PetState crab = CombatPetTestKit.Spawn(PetCatalog.CargoCrabId, x: 2.5);
        PetState crocoFollow = CombatPetTestKit.Spawn(PetCatalog.CrocoVileId, x: 2.5);
        PetContext ownerAtZero = CombatPetTestKit.Context(ownerX: 0.0);
        PetAiModel.Step(crab, ownerAtZero, 0.1);
        PetAiModel.Step(crocoFollow, ownerAtZero, 0.1);
        Assert.Equal(2.5, crab.Position.X, 9);
        Assert.True(crocoFollow.Position.X < 2.5);
        Assert.Equal(2.8, PetRules.FollowDistance(PetCatalog.Get(PetCatalog.CargoCrabId)), 9);
        Assert.Equal(2.2, PetRules.FollowDistance(PetCatalog.Get(PetCatalog.CrocoVileId)), 9);
    }

    [Fact]
    public void Step_ClampsDtAndInvalidDt_AndIncrementsTick()
    {
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        PetContext context = CombatPetTestKit.Context(ownerX: 6.0);
        PetStepResult big = PetAiModel.Step(state, context, 10.0);
        Assert.Equal(0, big.Tick);
        Assert.Equal(1, state.Tick);
        Assert.Equal(2.376, state.Position.X, 6);

        PetState negative = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        PetStepResult negativeResult = PetAiModel.Step(negative, context, -5.0);
        Assert.Equal(0, negativeResult.Tick);
        Assert.Equal(1, negative.Tick);
        Assert.Equal(0.0, negative.Position.X, 9);
        Assert.Equal(Vector3D.Zero, negative.Velocity);

        PetState nan = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        PetAiModel.Step(nan, context, double.NaN);
        Assert.Equal(0.0, nan.Position.X, 9);
        Assert.Equal(1, nan.Tick);
    }

    [Fact]
    public void Step_Deterministic_IdenticalRunsProduceIdenticalSignatures()
    {
        PetState first = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId, level: 3, seed: 0xABCDEF);
        PetState second = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId, level: 3, seed: 0xABCDEF);
        for (int i = 0; i < 200; i++)
        {
            double ownerX = 2.0 + Math.Sin(i * 0.05);
            PetThreat[] hostiles =
            {
                CombatPetTestKit.Hostile(1, 4.0 + (i * 0.01), 0.2),
                CombatPetTestKit.Hostile(2, 7.0, i * 0.01),
            };
            PetObstacle[] obstacles = { CombatPetTestKit.Obstacle(10, 3.0, 0.0, 0.6) };
            PetCommand? command = i switch
            {
                0 => PetCommand.Attack,
                35 => PetCommand.Play,
                36 => PetCommand.Feed,
                70 => PetCommand.Defend,
                120 => PetCommand.Special,
                150 => PetCommand.Follow,
                _ => null,
            };
            bool food = i == 36;
            PetContext contextA = CombatPetTestKit.Context(
                ownerX,
                command: command,
                targetId: command == PetCommand.Attack ? 1 : 0,
                food: food,
                hostiles: hostiles,
                obstacles: obstacles);
            PetContext contextB = CombatPetTestKit.Context(
                ownerX,
                command: command,
                targetId: command == PetCommand.Attack ? 1 : 0,
                food: food,
                hostiles: hostiles,
                obstacles: obstacles);
            PetStepResult resultA = PetAiModel.Step(first, contextA, 0.1);
            PetStepResult resultB = PetAiModel.Step(second, contextB, 0.1);
            string signatureA = CombatPetTestKit.Signature(first, resultA);
            string signatureB = CombatPetTestKit.Signature(second, resultB);
            Assert.Equal(signatureA, signatureB);
        }

        Assert.Equal(first.Tick, second.Tick);
        Assert.Equal(200, first.Tick);
    }

    [Fact]
    public void NullArguments_AndUnknownDefinition_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => PetAiModel.CreateState(null!));
        Assert.Throws<ArgumentNullException>(() => PetAiModel.Step(null!, new PetContext(), 0.1));
        PetState state = CombatPetTestKit.Spawn(PetCatalog.DuckyDinoId);
        Assert.Throws<ArgumentNullException>(() => PetAiModel.Step(state, null!, 0.1));
        Assert.Throws<ArgumentNullException>(() => PetAiModel.ApplyDamage(null!, 5.0));
        Assert.Throws<ArgumentNullException>(() => PetAiModel.Heal(null!, 5.0));

        var unknown = new PetState { DefinitionKey = "no-such-pet", Health = 10 };
        Assert.Throws<InvalidOperationException>(() => PetAiModel.Step(unknown, new PetContext(), 0.1));
        Assert.Throws<InvalidOperationException>(() => PetAiModel.ApplyDamage(unknown, 5.0));
        Assert.Throws<InvalidOperationException>(() => PetAiModel.Heal(unknown, 5.0));
    }
}
