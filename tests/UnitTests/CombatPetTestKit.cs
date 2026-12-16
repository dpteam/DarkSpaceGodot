using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Pets;

namespace DarkSpace.Tests.Unit;

internal static class CombatPetTestKit
{
    public const int OwnerId = 7;

    public static PetState Spawn(
        string key,
        double x = 0.0,
        double z = 0.0,
        int level = 1,
        ulong seed = 0,
        string name = "Тест")
        => PetAiModel.CreateState(PetCatalog.Get(key), level, seed, name, new Vector3D(x, 0.0, z));

    public static PetContext Context(
        double ownerX,
        double ownerZ = 0.0,
        PetCommand? command = null,
        int targetId = 0,
        bool food = false,
        bool otherPets = false,
        double ownerHp = 1.0,
        IReadOnlyList<PetThreat>? hostiles = null,
        IReadOnlyList<PetObstacle>? obstacles = null)
        => new()
        {
            OwnerId = OwnerId,
            OwnerPosition = new Vector3D(ownerX, 0.0, ownerZ),
            OwnerHealthFraction = ownerHp,
            Command = command,
            CommandTargetId = targetId,
            FoodAvailable = food,
            OtherPetsNearOwner = otherPets,
            Hostiles = hostiles ?? Array.Empty<PetThreat>(),
            Obstacles = obstacles ?? Array.Empty<PetObstacle>(),
        };

    public static PetThreat Hostile(int id, double x, double z = 0.0, double health = 100.0)
        => new(id, new Vector3D(x, 0.0, z), health);

    public static PetObstacle Obstacle(int id, double x, double z, double radius)
        => new(id, new Vector3D(x, 0.0, z), radius);

    public static string Signature(PetState state, PetStepResult result)
    {
        var builder = new System.Text.StringBuilder();
        builder.Append(result.Tick).Append('|')
            .Append((int)state.Mode).Append('|')
            .Append(state.Position.X.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
            .Append(state.Position.Y.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
            .Append(state.Position.Z.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
            .Append(state.Health.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
            .Append(state.TargetId).Append('|')
            .Append(state.Hunger.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
            .Append(state.Fatigue.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
            .Append(state.Mood.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
            .Append(state.Affection.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
            .Append(state.BasicCooldownRemaining.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
            .Append(state.SpecialCooldownRemaining.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
            .Append(state.DecoySecondsRemaining.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
            .Append(state.FleeCooldownRemaining.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|');
        foreach (PetEffect effect in result.Effects)
        {
            builder.Append((int)effect.Kind).Append(':')
                .Append((int)effect.Target).Append(':')
                .Append(effect.TargetId).Append(':')
                .Append(effect.Amount.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(':')
                .Append(effect.Duration.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(';');
        }

        builder.Append('|');
        foreach (PetEvent item in result.Events)
        {
            builder.Append((int)item.Type).Append(':').Append(item.TargetId).Append(';');
        }

        return builder.ToString();
    }
}
