using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Pets;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class CombatPetPersistenceTests
{
    [Fact]
    public void Json_RoundTrip_PreservesCollectionAndIsStable()
    {
        var collection = new PetCollectionState();
        collection.Acquire(new PetAcquisitionOffer(PetCatalog.DuckyDinoId, "Кряк", 0x1122334455667788UL));
        collection.Acquire(new PetAcquisitionOffer(PetCatalog.DecoyCatId, "Тень", 42UL));
        collection.Acquire(new PetAcquisitionOffer(PetCatalog.CargoCrabId, "Краб", 9007199254740993UL));
        collection.AddExperience(0x1122334455667788UL, 350);
        collection.TrySetActive(42UL);

        OwnedPet first = collection.Find(0x1122334455667788UL)!;
        first.Affection = 42.5;
        first.Hunger = 12.25;
        first.Mood = 66.0;

        string json = collection.ToJson();
        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"catalogVersion\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"activeInstanceSeed\": 42", json, StringComparison.Ordinal);
        Assert.Contains("\"pets\":", json, StringComparison.Ordinal);
        Assert.Contains("\"definitionKey\": \"ducky-dino\"", json, StringComparison.Ordinal);
        Assert.Contains("\"name\": \"Кряк\"", json, StringComparison.Ordinal);
        Assert.Contains("\"level\": 3", json, StringComparison.Ordinal);
        Assert.Contains("\"experience\": 350", json, StringComparison.Ordinal);
        Assert.Contains("\"affection\": 42.5", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"DefinitionKey\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"ActiveInstanceSeed\"", json, StringComparison.Ordinal);

        PetCollectionState restored = PetCollectionState.FromJson(json);
        Assert.Equal(3, restored.Count);
        Assert.Equal(42UL, restored.ActiveInstanceSeed);
        Assert.Equal(1, restored.ActivePet!.Level);
        Assert.Equal(3, restored.Find(0x1122334455667788UL)!.Level);
        Assert.Equal(json, restored.ToJson());
        Assert.Equal(json, PetCollectionState.FromJson(restored.ToJson()).ToJson());

        Assert.True(PetCollectionState.TryFromJson(json, out PetCollectionState? maybe));
        Assert.NotNull(maybe);
        Assert.Equal(restored.ToJson(), maybe!.ToJson());
        Assert.Equal(0x1122334455667788UL, restored.Find(0x1122334455667788UL)!.InstanceSeed);
        Assert.Equal(9007199254740993UL, restored.Pets[2].InstanceSeed);
        Assert.Equal(42.5, restored.Pets[0].Affection, 9);
        Assert.Equal(12.25, restored.Pets[0].Hunger, 9);
        Assert.Equal(66.0, restored.Pets[0].Mood, 9);
    }

    [Fact]
    public void Json_IsCultureInvariant()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo previousUi = CultureInfo.CurrentUICulture;
        try
        {
            var collection = new PetCollectionState();
            collection.Acquire(new PetAcquisitionOffer(PetCatalog.StaticMothId, "Шмель", 777UL));
            collection.Find(777UL)!.Affection = 12.5;
            collection.Find(777UL)!.Hunger = 0.25;

            string baseline = null!;
            foreach (string cultureName in new[] { "en-US", "ru-RU", "de-DE", "fr-FR" })
            {
                var culture = new CultureInfo(cultureName);
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;
                string json = collection.ToJson();
                if (baseline is null)
                {
                    baseline = json;
                }
                else
                {
                    Assert.Equal(baseline, json);
                }

                Assert.Contains("12.5", json, StringComparison.Ordinal);
                Assert.Contains("0.25", json, StringComparison.Ordinal);
                PetCollectionState parsed = PetCollectionState.FromJson(json);
                Assert.Equal(12.5, parsed.Find(777UL)!.Affection, 9);
                Assert.Equal(0.25, parsed.Find(777UL)!.Hunger, 9);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
            CultureInfo.CurrentUICulture = previousUi;
        }
    }

    [Fact]
    public void Json_BrokenOrUnsupportedData_RejectsGracefully()
    {
        Assert.False(PetCollectionState.TryFromJson(null, out PetCollectionState? state));
        Assert.Equal(0, state!.Count);
        Assert.False(PetCollectionState.TryFromJson("", out _));
        Assert.False(PetCollectionState.TryFromJson("   ", out _));
        Assert.False(PetCollectionState.TryFromJson("not json", out _));
        Assert.False(PetCollectionState.TryFromJson("{", out _));
        Assert.False(PetCollectionState.TryFromJson("null", out _));
        Assert.False(PetCollectionState.TryFromJson("[]", out _));
        Assert.False(PetCollectionState.TryFromJson("42", out _));
        Assert.False(PetCollectionState.TryFromJson("{\"schemaVersion\":0,\"pets\":[]}", out _));
        Assert.False(PetCollectionState.TryFromJson("{\"schemaVersion\":99,\"pets\":[]}", out _));
        Assert.False(PetCollectionState.TryFromJson("{\"schemaVersion\":\"abc\",\"pets\":[]}", out _));
        Assert.False(PetCollectionState.TryFromJson("{\"schemaVersion\":null,\"pets\":[]}", out _));

        Assert.Throws<ArgumentNullException>(() => PetCollectionState.FromJson(null));
        Assert.Throws<InvalidDataException>(() => PetCollectionState.FromJson(""));
        Assert.Throws<InvalidDataException>(() => PetCollectionState.FromJson("not json"));
        Assert.Throws<InvalidDataException>(() => PetCollectionState.FromJson("{\"schemaVersion\":99,\"pets\":[]}"));
    }

    [Fact]
    public void Json_MissingFieldsAndStringVersion_AreAccepted()
    {
        Assert.True(PetCollectionState.TryFromJson("{}", out PetCollectionState? empty));
        Assert.NotNull(empty);
        Assert.Equal(0, empty!.Count);
        Assert.Equal(0UL, empty.ActiveInstanceSeed);

        const string json = "{\"schemaVersion\":\"1\",\"activeInstanceSeed\":\"12\",\"pets\":[{\"instanceSeed\":\"12\",\"definitionKey\":\" DECOY-CAT \",\"name\":\"  Тень  \",\"experience\":\"250\",\"affection\":\"44.5\",\"hunger\":7,\"mood\":88}]}";
        Assert.True(PetCollectionState.TryFromJson(json, out PetCollectionState? parsed));
        Assert.NotNull(parsed);
        Assert.Equal(1, parsed!.Count);
        Assert.Equal(12UL, parsed.ActiveInstanceSeed);
        OwnedPet pet = parsed.Pets[0];
        Assert.Equal(PetCatalog.DecoyCatId, pet.DefinitionKey);
        Assert.Equal("Тень", pet.Name);
        Assert.Equal(2, pet.Level);
        Assert.Equal(250, pet.Experience);
        Assert.Equal(44.5, pet.Affection, 9);
        Assert.Equal(88.0, pet.Mood, 9);
    }

    [Fact]
    public void Json_GarbageEntries_AreSkippedAndValuesClamped()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "activeInstanceSeed": 999999,
          "pets": [
            {"instanceSeed": 0, "definitionKey": "ducky-dino"},
            {"instanceSeed": 10, "definitionKey": "no-such-pet"},
            "garbage",
            {"instanceSeed": 11, "definitionKey": "ducky-dino", "name": "  Имя  ", "experience": -5, "affection": 500, "hunger": -3, "mood": 250},
            {"instanceSeed": 11, "definitionKey": "decoy-cat", "name": "Дубль"},
            {"instanceSeed": "12", "definitionKey": "decoy-cat", "name": "   ", "experience": 999999, "affection": "abc", "hunger": 50.5, "mood": null},
            {"instanceSeed": 13, "definitionKey": "volkov", "name": "Волк"},
            {"instanceSeed": 14, "definitionKey": "nap-capybara", "name": "", "experience": 300, "affection": -0.0, "hunger": 0, "mood": 0}
          ]
        }
        """;
        Assert.True(PetCollectionState.TryFromJson(json, out PetCollectionState? parsed));
        Assert.NotNull(parsed);
        Assert.Equal(3, parsed!.Count);
        Assert.Equal(0UL, parsed.ActiveInstanceSeed);

        OwnedPet first = parsed.Pets[0];
        Assert.Equal(11UL, first.InstanceSeed);
        Assert.Equal("Имя", first.Name);
        Assert.Equal(0, first.Experience);
        Assert.Equal(1, first.Level);
        Assert.Equal(100.0, first.Affection, 9);
        Assert.Equal(0.0, first.Hunger, 9);
        Assert.Equal(100.0, first.Mood, 9);

        OwnedPet second = parsed.Pets[1];
        Assert.Equal(12UL, second.InstanceSeed);
        Assert.Equal(PetCatalog.DecoyCatId, second.DefinitionKey);
        Assert.Equal("Кот-приманка", second.Name);
        Assert.Equal(PetProgression.MaxExperience, second.Experience);
        Assert.Equal(PetProgression.MaxLevel, second.Level);
        Assert.Equal(PetRules.DefaultAffection, second.Affection, 9);
        Assert.Equal(50.5, second.Hunger, 9);
        Assert.Equal(PetRules.DefaultMood, second.Mood, 9);

        OwnedPet third = parsed.Pets[2];
        Assert.Equal(14UL, third.InstanceSeed);
        Assert.Equal("Сонная капибара", third.Name);
        Assert.Equal(3, third.Level);
        Assert.Equal(0.0, third.Affection, 9);
    }

    [Fact]
    public void Json_EnforcesRosterLimit_AndNormalizeDropsDuplicates()
    {
        var builder = new System.Text.StringBuilder();
        builder.Append("{\"schemaVersion\":1,\"pets\":[");
        for (int i = 1; i <= 15; i++)
        {
            if (i > 1)
            {
                builder.Append(',');
            }

            builder.Append("{\"instanceSeed\":").Append(i).Append(",\"definitionKey\":\"ducky-dino\",\"name\":\"Питомец ").Append(i).Append("\"}");
        }

        builder.Append("]}");
        Assert.True(PetCollectionState.TryFromJson(builder.ToString(), out PetCollectionState? parsed));
        Assert.NotNull(parsed);
        Assert.Equal(PetCollectionState.MaxRosterCount, parsed!.Count);
        Assert.True(parsed.IsFull);
        Assert.Equal(9UL, parsed.Pets[8].InstanceSeed);
        Assert.Null(parsed.Find(10UL));
    }

    [Fact]
    public void Normalize_ClampsValues_AndClearsMissingActive()
    {
        var collection = new PetCollectionState
        {
            SchemaVersion = 5,
        };
        collection.Acquire(new PetAcquisitionOffer(PetCatalog.DuckyDinoId, new string('Я', 100), 1UL));
        collection.Acquire(new PetAcquisitionOffer(PetCatalog.DecoyCatId, "Тень", 2UL));
        collection.TrySetActive(2UL);
        OwnedPet pet = collection.Find(1UL)!;
        pet.Experience = int.MaxValue;
        pet.Affection = double.NaN;
        pet.Hunger = double.PositiveInfinity;
        pet.Mood = -12.0;
        pet.DefinitionKey = "  DECOY-CAT  ";
        collection.Find(2UL)!.DefinitionKey = "broken-key";

        collection.Normalize();
        Assert.Equal(PetCollectionState.CurrentSchemaVersion, collection.SchemaVersion);
        Assert.Equal(1, collection.Count);
        Assert.Equal(0UL, collection.ActiveInstanceSeed);
        Assert.Equal(PetCatalog.DecoyCatId, collection.Pets[0].DefinitionKey);
        Assert.Equal(48, collection.Pets[0].Name.Length);
        Assert.Equal(PetProgression.MaxLevel, collection.Pets[0].Level);
        Assert.Equal(PetRules.DefaultAffection, collection.Pets[0].Affection, 9);
        Assert.Equal(PetRules.DefaultHunger, collection.Pets[0].Hunger, 9);
        Assert.Equal(0.0, collection.Pets[0].Mood, 9);
    }

    [Fact]
    public void Clone_IsDeepCopy_AndIndependent()
    {
        var collection = new PetCollectionState();
        collection.Acquire(new PetAcquisitionOffer(PetCatalog.DuckyDinoId, "Кряк", 5UL));
        collection.Find(5UL)!.Mood = 33.0;
        PetCollectionState clone = collection.Clone();
        clone.Find(5UL)!.Mood = 99.0;
        clone.AddExperience(5UL, 600);
        Assert.Equal(33.0, collection.Find(5UL)!.Mood, 9);
        Assert.Equal(1, collection.Find(5UL)!.Level);
        Assert.Equal(4, clone.Find(5UL)!.Level);
        Assert.Equal(1, clone.Count);
    }

    [Fact]
    public void CorePetSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string dir = Path.Combine(root!, "src", "Core", "Pets");
        string[] files = Directory.GetFiles(dir, "*.cs", SearchOption.TopDirectoryOnly);
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Environment.TickCount",
        };

        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static string? FindRepoRoot()
    {
        string? directory = AppContext.BaseDirectory;
        for (int i = 0; i < 10 && !string.IsNullOrEmpty(directory); i++)
        {
            if (File.Exists(Path.Combine(directory, "DarkSpace.sln")))
            {
                return directory;
            }

            directory = Path.GetDirectoryName(directory);
        }

        return null;
    }
}
