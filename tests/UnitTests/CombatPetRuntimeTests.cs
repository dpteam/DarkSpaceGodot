using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Pets;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class CombatPetRuntimeTests
{
    private static PetContext Context(
        Vector3D owner,
        params PetThreat[] hostiles) => new()
    {
        OwnerId = 1,
        OwnerPosition = owner,
        OwnerHealthFraction = 1.0,
        Hostiles = hostiles,
    };

    private static PetRuntime Runtime(string key = PetCatalog.DuckyDinoId, ulong seed = 7UL, string name = "Бублик")
    {
        PetDefinition definition = PetCatalog.Get(key);
        return PetRuntime.Create(definition, level: 1, instanceSeed: seed, name: name);
    }

    [Fact]
    public void Command_FollowStayDefendReturn_AcceptedAndModeChanges()
    {
        PetRuntime pet = Runtime();
        PetContext context = Context(Vector3D.Zero);

        PetCommandResult follow = pet.Command(PetCommand.Follow, context);
        Assert.True(follow.Accepted);
        Assert.Equal(PetAiMode.Follow, pet.Mode);

        PetCommandResult stay = pet.Command(PetCommand.Stay, context);
        Assert.True(stay.Accepted);
        Assert.Equal(PetAiMode.Stay, pet.Mode);
        Assert.Contains("остаётся", stay.Message, StringComparison.Ordinal);

        PetCommandResult defend = pet.Command(PetCommand.Defend, context);
        Assert.True(defend.Accepted);
        Assert.Equal(PetAiMode.Defend, pet.Mode);

        PetCommandResult returned = pet.Command(PetCommand.Return, context);
        Assert.True(returned.Accepted);
        // Питомец уже рядом с хозяином: возврат завершается сразу и переходит в следование.
        Assert.Equal(PetAiMode.Follow, pet.Mode);
        Assert.Equal(returned, pet.LastCommandResult);
    }

    [Fact]
    public void Command_Attack_RequiresTarget_ThenAcceptsNearestHostile()
    {
        PetRuntime pet = Runtime();
        PetContext empty = Context(Vector3D.Zero);
        PetCommandResult noTarget = pet.Command(PetCommand.Attack, empty);
        Assert.False(noTarget.Accepted);
        Assert.Equal(PetRejectReason.NoTarget, noTarget.Reason);
        Assert.Equal(PetAiMode.Follow, pet.Mode);

        PetContext armed = Context(Vector3D.Zero, new PetThreat(41, new Vector3D(1.2, 0.0, 0.0), 60.0));
        PetCommandResult accepted = pet.Command(PetCommand.Attack, armed);
        Assert.True(accepted.Accepted);
        Assert.Equal(PetAiMode.Attack, pet.Mode);
        Assert.Equal(41, pet.State.TargetId);
        Assert.Contains("атакует", accepted.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Command_FeedAndPlay_ChangeNeeds_AndRespectAvailability()
    {
        PetRuntime pet = Runtime();
        PetContext hungry = Context(Vector3D.Zero);
        PetCommandResult noFood = pet.Command(PetCommand.Feed, hungry);
        Assert.False(noFood.Accepted);
        Assert.Equal(PetRejectReason.NoFood, noFood.Reason);

        var withFood = new PetContext
        {
            OwnerPosition = Vector3D.Zero,
            FoodAvailable = true,
        };
        double hungerBefore = pet.State.Hunger;
        PetCommandResult fed = pet.Command(PetCommand.Feed, withFood);
        Assert.True(fed.Accepted);
        Assert.True(pet.State.Hunger < hungerBefore);

        double moodBefore = pet.State.Mood;
        PetCommandResult played = pet.Command(PetCommand.Play, withFood);
        Assert.True(played.Accepted);
        Assert.True(pet.State.Mood > moodBefore);
        Assert.True(pet.State.Fatigue > 0.0);
    }

    [Fact]
    public void Command_Special_RejectsNoSpecialAndCooldown()
    {
        PetRuntime capybara = Runtime(PetCatalog.NapCapybaraId);
        PetCommandResult noSpecial = capybara.Command(PetCommand.Special, Context(Vector3D.Zero));
        Assert.False(noSpecial.Accepted);
        Assert.Equal(PetRejectReason.NoSpecial, noSpecial.Reason);

        PetRuntime dino = Runtime();
        PetContext armed = Context(Vector3D.Zero, new PetThreat(5, new Vector3D(0.8, 0.0, 0.0), 50.0));
        PetCommandResult first = dino.Command(PetCommand.Special, armed);
        Assert.True(first.Accepted, first.Message);
        Assert.True(dino.SpecialCooldownRemaining > 0.0);
        Assert.False(dino.SpecialReady);
        Assert.InRange(dino.SpecialCooldownFraction, 0.0, 1.0);

        PetCommandResult second = dino.Command(PetCommand.Special, armed);
        Assert.False(second.Accepted);
        Assert.Equal(PetRejectReason.Cooldown, second.Reason);
    }

    [Fact]
    public void Command_DownedAndInvalid_AreRejected()
    {
        PetRuntime pet = Runtime();
        PetDefinition definition = pet.Definition;
        PetAiModel.ApplyDamage(pet.State, PetProgression.MaxHealth(definition, 1) * 10.0);
        Assert.True(pet.IsDowned);
        PetCommandResult downed = pet.Command(PetCommand.Follow, Context(Vector3D.Zero));
        Assert.False(downed.Accepted);
        Assert.Equal(PetRejectReason.Downed, downed.Reason);

        PetRuntime healthy = Runtime();
        PetCommandResult invalid = healthy.Command((PetCommand)99, Context(Vector3D.Zero));
        Assert.False(invalid.Accepted);
        Assert.Equal(PetRejectReason.InvalidCommand, invalid.Reason);
        Assert.Equal(invalid, healthy.LastCommandResult);
    }

    [Fact]
    public void Command_LowAffection_RejectsAttackAndSpecial()
    {
        PetRuntime pet = Runtime();
        pet.State.Affection = 5.0;
        PetContext armed = Context(Vector3D.Zero, new PetThreat(3, new Vector3D(1.0, 0.0, 0.0), 20.0));
        PetCommandResult attack = pet.Command(PetCommand.Attack, armed);
        Assert.False(attack.Accepted);
        Assert.Equal(PetRejectReason.LowAffection, attack.Reason);

        PetCommandResult special = pet.Command(PetCommand.Special, armed);
        Assert.False(special.Accepted);
        Assert.Equal(PetRejectReason.LowAffection, special.Reason);
    }

    [Fact]
    public void Step_IsDeterministic_AndClampsDelta()
    {
        PetRuntime left = Runtime(seed: 99UL);
        PetRuntime right = Runtime(seed: 99UL);
        PetContext context = Context(Vector3D.Zero);

        for (int i = 0; i < 60; i++)
        {
            PetStepResult a = left.Step(context, 1.0 / 30.0);
            PetStepResult b = right.Step(context, 1.0 / 30.0);
            Assert.Equal(a.Tick, b.Tick);
            Assert.Equal(a.Mode, b.Mode);
            Assert.Equal(left.State.Position, right.State.Position);
            Assert.Equal(left.State.Velocity, right.State.Velocity);
            Assert.Equal(left.State.Hunger, right.State.Hunger, 9);
            Assert.Equal(left.State.Mood, right.State.Mood, 9);
        }

        Vector3D before = left.State.Position;
        double hungerBefore = left.State.Hunger;
        left.Step(context, double.NaN);
        right.Step(context, 1.0 / 30.0);
        Assert.Equal(before, left.State.Position);
        Assert.Equal(hungerBefore, left.State.Hunger, 9);
        Assert.True(right.State.Hunger > left.State.Hunger);
    }

    [Fact]
    public void SaveRestore_RoundTripsState_AndKeepsDeterminism()
    {
        PetRuntime pet = Runtime(seed: 1234567UL, name: "  Бублик  ");
        PetContext context = Context(new Vector3D(0.4, 0.0, -0.2), new PetThreat(9, new Vector3D(4.0, 0.0, 0.0), 90.0));
        pet.Command(PetCommand.Defend, context);
        for (int i = 0; i < 40; i++)
        {
            pet.Step(context, 1.0 / 30.0);
        }

        pet.State.Hunger = 33.5;
        pet.State.Mood = 71.25;
        pet.State.Position = new Vector3D(1.5, 0.0, -2.25);

        string json = pet.ToJson();
        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"definitionKey\": \"ducky-dino\"", json, StringComparison.Ordinal);
        Assert.Contains("\"name\": \"Бублик\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"DefinitionKey\"", json, StringComparison.Ordinal);

        Assert.True(PetRuntime.TryFromJson(json, out PetRuntime? restored));
        Assert.NotNull(restored);
        Assert.Equal(pet.State.Tick, restored!.State.Tick);
        Assert.Equal(pet.State.Mode, restored.State.Mode);
        Assert.Equal(pet.State.Position, restored.State.Position);
        Assert.Equal(pet.State.Velocity, restored.State.Velocity);
        Assert.Equal(pet.State.Health, restored.State.Health, 9);
        Assert.Equal(pet.State.Hunger, restored.State.Hunger, 9);
        Assert.Equal(pet.State.Mood, restored.State.Mood, 9);
        Assert.Equal(pet.State.Affection, restored.State.Affection, 9);
        Assert.Equal(pet.State.SpecialCooldownRemaining, restored.State.SpecialCooldownRemaining, 9);
        Assert.Equal(json, restored.ToJson());
        Assert.Equal(json, PetRuntime.FromJson(json).ToJson());

        PetRuntime clone = PetRuntime.FromJson(json);
        clone.Step(context, 1.0 / 30.0);
        pet.Step(context, 1.0 / 30.0);
        Assert.Equal(pet.State.Position, clone.State.Position);
        Assert.Equal(pet.State.Tick, clone.State.Tick);
    }

    [Fact]
    public void SaveRestore_RejectsBrokenData_AndClampsGarbage()
    {
        Assert.False(PetRuntime.TryFromJson(null, out _));
        Assert.False(PetRuntime.TryFromJson("", out _));
        Assert.False(PetRuntime.TryFromJson("   ", out _));
        Assert.False(PetRuntime.TryFromJson("not json", out _));
        Assert.False(PetRuntime.TryFromJson("{", out _));
        Assert.False(PetRuntime.TryFromJson("null", out _));
        Assert.False(PetRuntime.TryFromJson("[]", out _));
        Assert.False(PetRuntime.TryFromJson("42", out _));
        Assert.False(PetRuntime.TryFromJson("{\"schemaVersion\":0}", out _));
        Assert.False(PetRuntime.TryFromJson("{\"schemaVersion\":99}", out _));
        Assert.False(PetRuntime.TryFromJson("{\"schemaVersion\":\"abc\"}", out _));
        Assert.False(PetRuntime.TryFromJson("{\"schemaVersion\":1,\"definitionKey\":\"nope\"}", out _));
        Assert.Throws<ArgumentNullException>(() => PetRuntime.FromJson(null));
        Assert.Throws<System.IO.InvalidDataException>(() => PetRuntime.FromJson("not json"));

        const string json = """
        {
          "schemaVersion": "1",
          "definitionKey": " DUCKY-DINO ",
          "instanceSeed": "12",
          "name": "  Бублик  ",
          "tick": -5,
          "level": 999,
          "health": -10,
          "mode": "bogus",
          "targetId": -3,
          "position": {"x": "1.5", "y": null, "z": 2},
          "basicCooldown": -1,
          "specialCooldown": 99999,
          "hunger": 999,
          "fatigue": "abc",
          "mood": -5,
          "affection": 500
        }
        """;
        Assert.True(PetRuntime.TryFromJson(json, out PetRuntime? parsed));
        Assert.NotNull(parsed);
        Assert.Equal(PetCatalog.DuckyDinoId, parsed!.DefinitionKey);
        Assert.Equal(12UL, parsed.InstanceSeed);
        Assert.Equal("Бублик", parsed.Name);
        Assert.Equal(0L, parsed.State.Tick);
        Assert.Equal(PetProgression.MaxLevel, parsed.Level);
        Assert.Equal(0.0, parsed.State.Health, 9);
        Assert.Equal(PetAiMode.Downed, parsed.Mode);
        Assert.Equal(0, parsed.State.TargetId);
        Assert.Equal(new Vector3D(1.5, 0.0, 2.0), parsed.State.Position);
        Assert.Equal(0.0, parsed.State.BasicCooldownRemaining, 9);
        Assert.Equal(3600.0, parsed.State.SpecialCooldownRemaining, 9);
        Assert.Equal(100.0, parsed.State.Hunger, 9);
        Assert.Equal(PetRules.DefaultFatigue, parsed.State.Fatigue, 9);
        Assert.Equal(0.0, parsed.State.Mood, 9);
        Assert.Equal(100.0, parsed.State.Affection, 9);
    }

    [Fact]
    public void Names_AreDeterministic_AndClamped()
    {
        PetDefinition definition = PetCatalog.Get(PetCatalog.DuckyDinoId);
        Assert.Equal(PetNaming.DeriveName(definition, 55UL), PetNaming.DeriveName(definition, 55UL));
        Assert.Equal(definition.Title, PetNaming.DeriveName(definition, 0UL));
        Assert.Equal(PetNaming.DeriveName(definition, 55UL), PetRuntime.Create(definition, 1, 55UL).Name);
        Assert.Equal("Бублик", PetNaming.ResolveName(definition, 55UL, "  Бублик  "));
        Assert.Equal(PetNaming.MaxNameLength, PetNaming.ResolveName(definition, 55UL, new string('я', 100)).Length);
        Assert.Equal("счастлив", PetNaming.MoodLabel(85));
        Assert.Equal("доволен", PetNaming.MoodLabel(60));
        Assert.Equal("спокоен", PetNaming.MoodLabel(40));
        Assert.Equal("уныл", PetNaming.MoodLabel(25));
        Assert.Equal("подавлен", PetNaming.MoodLabel(5));
        Assert.Equal("доволен", PetNaming.MoodLabel(double.NaN));
    }

    [Fact]
    public void VisualPlan_IsDeterministic_ValidAndSeedVaried()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            foreach (PetDefinition definition in PetCatalog.Definitions)
            {
                PetVisualPlan plan = PetVisualPlan.For(definition, 424242UL);
                Assert.Equal(plan.Signature, PetVisualPlan.For(definition, 424242UL).Signature);
                Assert.InRange(plan.Scale, 0.94, 1.06);
                Assert.False(string.IsNullOrWhiteSpace(plan.DefinitionKey));
                Assert.NotEmpty(plan.Sockets);
                Assert.NotEmpty(plan.Parts);
                Assert.Equal("root", plan.Sockets[0].Name);
                Assert.True(PetAppearance.IsHexColor(plan.PrimaryHex));
                Assert.True(PetAppearance.IsHexColor(plan.SecondaryHex));
                Assert.True(PetAppearance.IsHexColor(plan.AccentHex));

                var socketNames = new HashSet<string>(StringComparer.Ordinal);
                foreach (PetVisualSocket socket in plan.Sockets)
                {
                    Assert.True(socketNames.Add(socket.Name), "Дубликат узла: " + socket.Name);
                    Assert.True(double.IsFinite(socket.X));
                    Assert.True(double.IsFinite(socket.Y));
                    Assert.True(double.IsFinite(socket.Z));
                }

                var partNames = new HashSet<string>(StringComparer.Ordinal);
                foreach (PetVisualPart part in plan.Parts)
                {
                    Assert.True(partNames.Add(part.Name), "Дубликат части: " + part.Name);
                    Assert.Contains(part.Socket, socketNames);
                    Assert.True(PetAppearance.IsHexColor(part.ColorHex), part.Name + ": " + part.ColorHex);
                    Assert.True(part.SizeX > 0.0 && part.SizeY > 0.0 && part.SizeZ > 0.0, part.Name);
                    Assert.True(double.IsFinite(part.X) && double.IsFinite(part.Y) && double.IsFinite(part.Z));
                    Assert.True(double.IsFinite(part.YawDegrees));
                }

                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                Assert.Equal(plan.Signature, PetVisualPlan.For(definition, 424242UL).Signature);
                CultureInfo.CurrentCulture = previous;
            }

            PetDefinition dino = PetCatalog.Get(PetCatalog.DuckyDinoId);
            var signatures = new HashSet<string>(StringComparer.Ordinal);
            for (ulong seed = 1UL; seed <= 6UL; seed++)
            {
                signatures.Add(PetVisualPlan.For(dino, seed).Signature);
            }

            Assert.True(signatures.Count > 1, "Сид экземпляра должен влиять на план внешности.");
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Nursery_SelectionAndRosterOrder_AreDeterministic()
    {
        var collection = new PetCollectionState();
        string[] keys =
        {
            PetCatalog.DuckyDinoId,
            PetCatalog.DecoyCatId,
            PetCatalog.CargoCrabId,
            PetCatalog.EchoOwlId,
            PetCatalog.MossTortoiseId,
            PetCatalog.VoidPupId,
            PetCatalog.RustPenguinId,
            PetCatalog.SugarSlimeId,
            PetCatalog.NapCapybaraId,
        };

        for (int i = 0; i < keys.Length; i++)
        {
            collection.Acquire(new PetAcquisitionOffer(keys[i], "Питомец " + i.ToString(CultureInfo.InvariantCulture), (ulong)(i + 1)));
        }

        Assert.True(collection.IsFull);
        Assert.True(collection.TrySetActive(4UL));

        PetNurseryModel model = PetNurseryModel.For(collection);
        Assert.Equal(PetCollectionState.MaxRosterCount, model.Count);
        Assert.True(model.Rows[0].IsActive);
        Assert.Equal(4UL, model.Rows[0].InstanceSeed);
        Assert.Equal(0, model.SelectedIndex);
        Assert.NotNull(model.Selected);

        Assert.True(model.SelectNext());
        Assert.Equal(1, model.SelectedIndex);
        Assert.False(model.Select(-1));
        Assert.False(model.Select(PetCollectionState.MaxRosterCount));
        Assert.False(model.SelectSeed(9999UL));
        Assert.True(model.SelectActive());
        Assert.Equal(0, model.SelectedIndex);
        Assert.True(model.SelectPrevious());
        Assert.Equal(model.Count - 1, model.SelectedIndex);

        Assert.Equal(6, model.EnsureVisible(0, 3));
        Assert.Equal(6, model.EnsureVisible(6, 3));
        Assert.Equal(6, model.EnsureVisible(99, 3));
        Assert.True(model.SelectActive());
        Assert.Equal(0, model.EnsureVisible(-5, 3));
        Assert.Equal(0, model.EnsureVisible(0, 3));

        Assert.Equal(0.0, PetNurseryModel.LevelProgress(model.Rows[0]), 9);
        Assert.Contains("опыт", PetNurseryModel.ExperienceLabel(model.Rows[0]), StringComparison.Ordinal);
        Assert.Contains("HP", PetNurseryModel.StatsLabel(PetCatalog.Get(keys[0]), 1), StringComparison.Ordinal);
        Assert.Contains("атака", PetNurseryModel.RangeLabel(PetCatalog.Get(keys[0])), StringComparison.Ordinal);
        Assert.Equal("без черт", PetNurseryModel.TraitsLabel(Array.Empty<string>()));
        Assert.Contains("нет особой", PetNurseryModel.AbilityLabel(PetCatalog.Get(PetCatalog.NapCapybaraId)), StringComparison.Ordinal);
        Assert.Equal("финальная форма", PetNurseryModel.EvolutionLabel(PetCatalog.Get(PetCatalog.NapCapybaraId), 1));
        Assert.Contains("голод", PetNurseryModel.NeedLabel("голод", 42.4), StringComparison.Ordinal);
    }

    [Fact]
    public void Nursery_EmptyCollection_IsSafe()
    {
        var collection = new PetCollectionState();
        PetNurseryModel model = PetNurseryModel.For(collection);
        Assert.Equal(0, model.Count);
        Assert.Null(model.Selected);
        Assert.False(model.SelectNext());
        Assert.False(model.SelectPrevious());
        Assert.False(model.MoveSelection(5));
        Assert.False(model.Select(0));
        Assert.False(model.SelectSeed(1UL));
        Assert.False(model.SelectActive());
        Assert.Equal(0, model.EnsureVisible(5, 4));
    }

    [Fact]
    public void Runtime_ForActiveCollection_UsesSavedNeeds()
    {
        var collection = new PetCollectionState();
        collection.Acquire(new PetAcquisitionOffer(PetCatalog.EmberFerretId, "Фыр", 31UL));
        Assert.Equal(31UL, collection.ActiveInstanceSeed);
        OwnedPet owned = collection.Find(31UL)!;
        owned.Affection = 55.5;
        owned.Hunger = 12.25;
        owned.Mood = 82.0;

        PetRuntime? runtime = PetRuntime.ForActive(collection);
        Assert.NotNull(runtime);
        Assert.Equal("Фыр", runtime!.Name);
        Assert.Equal(55.5, runtime.State.Affection, 9);
        Assert.Equal(12.25, runtime.State.Hunger, 9);
        Assert.Equal(82.0, runtime.State.Mood, 9);

        runtime.State.Mood = 44.0;
        runtime.State.Hunger = 60.0;
        Assert.True(runtime.SyncTo(collection));
        Assert.Equal(44.0, owned.Mood, 9);
        Assert.Equal(60.0, owned.Hunger, 9);
        Assert.Null(PetRuntime.ForActive(new PetCollectionState()));
    }
}