using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Alchemy;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON-схемы, состояния алхимии, битых данных и запрещённых API.</summary>
public sealed class AlchemyJsonTests
{
    private const ulong World = AlchemyTestKit.WorldSeed;

    [Fact]
    public void Resource_RoundTrip_PreservesFields()
    {
        for (ulong seed = 0; seed < 16; seed++)
        {
            ProceduralResource resource = ProceduralResourceGenerator.Generate(World, seed);
            string json = AlchemyJson.ResourceToJson(resource);
            ProceduralResource restored = AlchemyJson.ResourceFromJson(json);
            Assert.Equal(AlchemyTestKit.FormatResource(resource), AlchemyTestKit.FormatResource(restored));
            Assert.True(AlchemyJson.TryResourceFromJson(json, out ProceduralResource? tryRestored));
            Assert.NotNull(tryRestored);
            Assert.Equal(resource.Slug, tryRestored!.Slug);
        }
    }

    [Fact]
    public void Resource_JsonUsesCamelCaseAndStringEnums()
    {
        var options = new AlchemyGenerationOptions
        {
            ForcedSchool = AlchemySchool.Synthesis,
            ForcedRarity = AlchemyRarity.Common,
            ElementCount = 2,
        };
        ProceduralResource resource = ProceduralResourceGenerator.Generate(World, 3, options);
        string json = AlchemyJson.ResourceToJson(resource);
        Assert.Contains("\"slug\":", json, StringComparison.Ordinal);
        Assert.Contains("\"unitValue\":", json, StringComparison.Ordinal);
        Assert.Contains("\"densityKgPerM3\":", json, StringComparison.Ordinal);
        Assert.Contains("\"school\":\"synthesis\"", json, StringComparison.Ordinal);
        Assert.Contains("\"rarity\":\"common\"", json, StringComparison.Ordinal);
        Assert.Contains("\"origin\":\"planet\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"School\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("NaN", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Resource_JsonIsCultureInvariant()
    {
        ProceduralResource resource = ProceduralResourceGenerator.Generate(World, 9);
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            string german = AlchemyJson.ResourceToJson(resource);
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            string russian = AlchemyJson.ResourceToJson(resource);
            CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
            string french = AlchemyJson.ResourceToJson(resource);
            Assert.Equal(german, russian);
            Assert.Equal(german, french);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Snapshot_RoundTrip_PreservesFields()
    {
        ProceduralResource resource = ProceduralResourceGenerator.Generate(World, 21);
        AlchemyResourceSnapshot snapshot = resource.ToSnapshot();
        string json = AlchemyJson.SnapshotToJson(snapshot);
        AlchemyResourceSnapshot restored = AlchemyJson.SnapshotFromJson(json);
        Assert.Equal(AlchemyTestKit.FormatResource(snapshot.ToResource()), AlchemyTestKit.FormatResource(restored.ToResource()));
        Assert.True(AlchemyJson.TrySnapshotFromJson(json, out AlchemyResourceSnapshot? tryRestored));
        Assert.Equal(snapshot.Slug, tryRestored!.Slug);
        Assert.False(AlchemyJson.TrySnapshotFromJson("nope", out _));
    }

    [Fact]
    public void State_RoundTrip_PreservesResourcesStacksAndRecipes()
    {
        var state = AlchemyState.CreateEmpty();
        var resources = new List<ProceduralResource>();
        for (ulong seed = 0; seed < 4; seed++)
        {
            ProceduralResource resource = ProceduralResourceGenerator.Generate(World, seed);
            resources.Add(resource);
            Assert.True(state.TryAddResource(resource, (int)seed + 1, out AlchemyErrorCode error), error.ToString());
            Assert.Equal(AlchemyErrorCode.None, error);
        }

        Assert.True(state.TryLearnRecipe("recipe-synthesize-ice"));
        Assert.True(state.TryLearnRecipe("recipe-purify-halo"));

        string json = AlchemyJson.StateToJson(state);
        AlchemyState restored = AlchemyJson.StateFromJson(json);
        Assert.Equal(state.Resources.Count, restored.Resources.Count);
        for (int i = 0; i < state.Resources.Count; i++)
        {
            ProceduralResource original = state.Resources[i];
            ProceduralResource? match = restored.FindResource(original.Slug);
            Assert.NotNull(match);
            Assert.Equal(AlchemyTestKit.FormatResource(original), AlchemyTestKit.FormatResource(match!));
            Assert.Equal(state.CountOf(original.Slug), restored.CountOf(original.Slug));
        }

        Assert.Equal(state.KnownRecipes.Count, restored.KnownRecipes.Count);
        Assert.True(restored.KnowsRecipe("recipe-synthesize-ice"));
        Assert.True(restored.KnowsRecipe("recipe-purify-halo"));
        Assert.True(AlchemyJson.TryStateFromJson(json, out AlchemyState? tryRestored));
        Assert.NotNull(tryRestored);
    }

    [Fact]
    public void State_JsonIsSortedAndDeterministic()
    {
        var state = AlchemyState.CreateEmpty();
        for (ulong seed = 5; seed > 0; seed--)
        {
            ProceduralResource resource = ProceduralResourceGenerator.Generate(World, seed);
            state.TryAddResource(resource, 2, out _);
        }

        state.TryLearnRecipe("recipe-resonance-time");
        state.TryLearnRecipe("recipe-decompose-wood");
        string first = AlchemyJson.StateToJson(state);
        string second = AlchemyJson.StateToJson(state);
        Assert.Equal(first, second);

        AlchemyState restored = AlchemyJson.StateFromJson(first);
        string third = AlchemyJson.StateToJson(restored);
        Assert.Equal(first, third);

        for (int i = 1; i < restored.Resources.Count; i++)
        {
            Assert.True(
                string.CompareOrdinal(restored.Resources[i - 1].Slug, restored.Resources[i].Slug) < 0,
                "Ресурсы в сохранении должны быть отсортированы по slug.");
        }
    }

    [Fact]
    public void Json_NullArgumentsThrowArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() => AlchemyJson.ResourceFromJson(null!));
        Assert.Throws<ArgumentNullException>(() => AlchemyJson.ResourceToJson(null!));
        Assert.Throws<ArgumentNullException>(() => AlchemyJson.SnapshotToJson(null!));
        Assert.Throws<ArgumentNullException>(() => AlchemyJson.StateToJson(null!));
        Assert.Throws<ArgumentNullException>(() => AlchemyJson.StateFromJson(null!));
        Assert.Throws<ArgumentNullException>(() => AlchemyJson.ResourceFromSave(null!));
        AlchemyException stateError = Assert.Throws<AlchemyException>(() => AlchemyState.FromSaveState(null));
        Assert.Equal(AlchemyErrorCode.InvalidSaveData, stateError.Code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("not-json")]
    [InlineData("{")]
    [InlineData("\"resource\"")]
    public void Resource_MalformedJson_IsRejected(string json)
    {
        Assert.Throws<InvalidDataException>(() => AlchemyJson.ResourceFromJson(json));
        Assert.False(AlchemyJson.TryResourceFromJson(json, out _));
    }

    [Fact]
    public void Resource_InvalidFieldsAreRejected()
    {
        ProceduralResource resource = ProceduralResourceGenerator.Generate(World, 11);
        AlchemyResourceSave valid = AlchemyJson.ResourceToSave(resource);
        var broken = new List<AlchemyResourceSave>();
        broken.Add(Mutate(valid, save => save.Id = "zzzzzzzzzzzzzzzz"));
        broken.Add(Mutate(valid, save => save.Id = "abcd"));
        broken.Add(Mutate(valid, save => save.Seed = null));
        broken.Add(Mutate(valid, save => save.Seed = "00000000000000xz"));
        broken.Add(Mutate(valid, save => save.Name = ""));
        broken.Add(Mutate(valid, save => save.Name = " Аб"));
        broken.Add(Mutate(valid, save => save.Name = "Аб"));
        broken.Add(Mutate(valid, save => save.Elements = null));
        broken.Add(Mutate(valid, save => save.Elements = []));
        broken.Add(Mutate(valid, save => save.Elements = [save.Elements![0]]));
        broken.Add(Mutate(valid, save => save.Elements = ["plasma", "fire"]));
        broken.Add(Mutate(valid, save => save.Elements = [save.Elements![0], save.Elements![0]]));
        broken.Add(Mutate(valid, save => save.ResultElement = "plasma"));
        broken.Add(Mutate(valid, save => save.ResultElement = WrongResult(valid)));
        broken.Add(Mutate(valid, save => save.Slug = "alchemy-fire-water-0000000000000000"));
        broken.Add(Mutate(valid, save => save.Slug = "ALCHEMY-x"));
        broken.Add(Mutate(valid, save => save.Tags = 0));
        broken.Add(Mutate(valid, save => save.Tags = -1));
        broken.Add(Mutate(valid, save => save.Tags = 99_999));
        broken.Add(Mutate(valid, save => save.Effects = null));
        broken.Add(Mutate(valid, save => save.Effects = []));
        broken.Add(Mutate(valid, save => save.Effects = duplicateEffects(valid)));
        broken.Add(Mutate(valid, save => save.Effects![0].Magnitude01 = 1.5));
        broken.Add(Mutate(valid, save => save.Effects![0].Text = ""));
        broken.Add(Mutate(valid, save => save.Effects![0].Kind = AlchemyEffectKind.None));
        broken.Add(Mutate(valid, save => save.UnitValue = 0.0));
        broken.Add(Mutate(valid, save => save.UnitValue = -5.0));
        broken.Add(Mutate(valid, save => save.UnitValue = 2_000_000.0));
        broken.Add(Mutate(valid, save => save.DensityKgPerM3 = 0.0));
        broken.Add(Mutate(valid, save => save.Stability01 = 1.5));
        broken.Add(Mutate(valid, save => save.Potency01 = -0.5));
        broken.Add(Mutate(valid, save => save.Purity01 = 1.5));
        broken.Add(Mutate(valid, save => save.UnitWeightKg = 0.0));
        broken.Add(Mutate(valid, save => save.StackLimit = 0));
        broken.Add(Mutate(valid, save => save.StackLimit = 100_000));
        broken.Add(Mutate(valid, save => save.HexColor = "red"));
        broken.Add(Mutate(valid, save => save.HexColor = "#GGGGGG"));
        broken.Add(Mutate(valid, save => save.CompatibleItemId = 999_999));
        broken.Add(Mutate(valid, save => save.CompatibleItemId = -5));
        broken.Add(Mutate(valid, save => save.OriginDetail = ""));
        broken.Add(Mutate(valid, save => save.Description = null));

        foreach (AlchemyResourceSave save in broken)
        {
            string json = AlchemyTestKit.SerializeSave(save);
            Assert.Throws<InvalidDataException>(() => AlchemyJson.ResourceFromJson(json));
            Assert.False(AlchemyJson.TryResourceFromJson(json, out _));
        }
    }

    [Fact]
    public void Resource_UnknownEnumNamesAreRejected()
    {
        ProceduralResource resource = ProceduralResourceGenerator.Generate(World, 12);
        string json = AlchemyJson.ResourceToJson(resource);
        string[] broken =
        [
            SetJsonProperty(json, "school", "\"nonsense\""),
            SetJsonProperty(json, "rarity", "\"nonsense\""),
            SetJsonProperty(json, "form", "\"nonsense\""),
            SetJsonProperty(json, "origin", "\"nonsense\""),
            SetJsonProperty(json, "inventoryKind", "\"nonsense\""),
            SetJsonProperty(json, "unitValue", "\"NaN\""),
            SetJsonProperty(json, "purity01", "\"Infinity\""),
            SetJsonProperty(json, "biome", "\"nonsense\""),
            SetJsonProperty(json, "kind", "\"nonsense\""),
            SetJsonProperty(json, "tags", "42.5"),
        ];
        foreach (string candidate in broken)
        {
            Assert.Throws<InvalidDataException>(() => AlchemyJson.ResourceFromJson(candidate));
            Assert.False(AlchemyJson.TryResourceFromJson(candidate, out _));
        }
    }

    [Fact]
    public void State_InvalidDataIsRejected()
    {
        var state = AlchemyState.CreateEmpty();
        ProceduralResource resource = ProceduralResourceGenerator.Generate(World, 4);
        state.TryAddResource(resource, 3, out _);
        state.TryLearnRecipe("recipe-synthesize-ice");
        AlchemySaveState valid = state.ToSaveState();

        var broken = new List<AlchemySaveState>
        {
            MutateState(valid, save => save.SchemaVersion = 2),
            MutateState(valid, save => save.ContentVersion = 99),
            MutateState(valid, save => save.RulesetVersion = 99),
            MutateState(valid, save => save.Resources = null),
            MutateState(valid, save => save.Stacks = null),
            MutateState(valid, save => save.KnownRecipes = null),
            MutateState(valid, save => save.Stacks = [new AlchemyStackSave { Slug = "unknown", Count = 1 }]),
            MutateState(valid, save => save.Stacks![0].Count = 0),
            MutateState(valid, save => save.Stacks![0].Count = -3),
            MutateState(valid, save => save.Stacks![0].Count = 100_000),
            MutateState(valid, save => save.KnownRecipes = ["nope"]),
            MutateState(valid, save => save.KnownRecipes = [""]),
        };

        broken.Add(DuplicateResourceState(valid));
        broken.Add(DuplicateStackState(valid));

        foreach (AlchemySaveState save in broken)
        {
            string json = AlchemyTestKit.SerializeState(save);
            Assert.Throws<InvalidDataException>(() => AlchemyJson.StateFromJson(json));
            Assert.False(AlchemyJson.TryStateFromJson(json, out _));
        }
    }

    [Fact]
    public void State_FromSaveState_BadVersionsThrowTypedError()
    {
        var save = new AlchemySaveState
        {
            SchemaVersion = 1,
            ContentVersion = 1,
            RulesetVersion = 1,
            Resources = [],
            Stacks = [],
            KnownRecipes = [],
        };
        AlchemyState state = AlchemyState.FromSaveState(save);
        Assert.Empty(state.Resources);

        AlchemyException versionError = Assert.Throws<AlchemyException>(() =>
            AlchemyState.FromSaveState(new AlchemySaveState
            {
                SchemaVersion = 2,
                ContentVersion = 1,
                RulesetVersion = 1,
                Resources = [],
                Stacks = [],
                KnownRecipes = [],
            }));
        Assert.Equal(AlchemyErrorCode.InvalidSaveData, versionError.Code);
    }

    [Fact]
    public void State_AddConsumeLearnAndLimit()
    {
        var state = AlchemyState.CreateEmpty();
        ProceduralResource resource = ProceduralResourceGenerator.Generate(World, 6);
        Assert.False(state.TryAddResource(null, 1, out AlchemyErrorCode nullError));
        Assert.Equal(AlchemyErrorCode.InvalidInput, nullError);
        Assert.False(state.TryAddResource(resource, 0, out AlchemyErrorCode amountError));
        Assert.Equal(AlchemyErrorCode.InvalidAmount, amountError);
        Assert.True(state.TryAddResource(resource, 5, out _));
        Assert.Equal(5, state.CountOf(resource.Slug));
        Assert.True(state.TryAddResource(resource, 3, out _));
        Assert.Equal(8, state.CountOf(resource.Slug));

        var conflicting = resource with { Id = resource.Id + 1 };
        Assert.False(state.TryAddResource(conflicting, 1, out AlchemyErrorCode duplicate));
        Assert.Equal(AlchemyErrorCode.DuplicateResource, duplicate);

        Assert.True(state.TryConsume(resource.Slug, 3));
        Assert.Equal(5, state.CountOf(resource.Slug));
        Assert.False(state.TryConsume(resource.Slug, 10));
        Assert.False(state.TryConsume("unknown", 1));
        Assert.True(state.TryConsume(resource.Slug, 5));
        Assert.Equal(0, state.CountOf(resource.Slug));
        Assert.Empty(state.Stacks);

        Assert.False(state.TryLearnRecipe("nope"));
        Assert.False(state.TryLearnRecipe(null));
        Assert.True(state.TryLearnRecipe("recipe-synthesize-ice"));
        Assert.True(state.TryLearnRecipe("recipe-synthesize-ice"));
        Assert.Single(state.KnownRecipes);

        state.Clear();
        Assert.Empty(state.Resources);
        Assert.Empty(state.Stacks);
        Assert.Empty(state.KnownRecipes);
    }

    [Fact]
    public void State_ResourceLimitIsEnforced()
    {
        var state = AlchemyState.CreateEmpty();
        for (int i = 0; i < AlchemyLimits.MaxStateResources; i++)
        {
            var resource = new ProceduralResource { Id = (ulong)i + 1, Slug = $"synthetic-{i}" };
            Assert.True(state.TryAddResource(resource, 1, out _));
        }

        var overflow = new ProceduralResource { Id = 999_999, Slug = "synthetic-overflow" };
        Assert.False(state.TryAddResource(overflow, 1, out AlchemyErrorCode error));
        Assert.Equal(AlchemyErrorCode.ResourceLimit, error);
    }

    [Fact]
    public void CoreAlchemySources_DoNotUseForbiddenApis()
    {
        string? root = AlchemyTestKit.FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string alchemyDir = Path.Combine(root!, "src", "Core", "Alchemy");
        string[] files = Directory.GetFiles(alchemyDir, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "DateTime",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "Guid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
            "CultureInfo.CurrentCulture",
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

    private static AlchemyResourceSave Mutate(AlchemyResourceSave source, Action<AlchemyResourceSave> mutate)
    {
        AlchemyResourceSave copy = Clone(source);
        mutate(copy);
        return copy;
    }

    private static AlchemySaveState MutateState(AlchemySaveState source, Action<AlchemySaveState> mutate)
    {
        AlchemySaveState copy = CloneState(source);
        mutate(copy);
        return copy;
    }

    private static AlchemySaveState DuplicateResourceState(AlchemySaveState source)
    {
        AlchemySaveState copy = CloneState(source);
        copy.Resources!.Add(Clone(copy.Resources[0]));
        return copy;
    }

    private static AlchemySaveState DuplicateStackState(AlchemySaveState source)
    {
        AlchemySaveState copy = CloneState(source);
        copy.Stacks!.Add(new AlchemyStackSave { Slug = copy.Stacks[0].Slug, Count = 1 });
        return copy;
    }

    private static string WrongResult(AlchemyResourceSave valid)
    {
        foreach (string id in new[] { "fire", "water", "void", "time", "light" })
        {
            if (!string.Equals(id, valid.ResultElement, StringComparison.Ordinal))
            {
                return id;
            }
        }

        return "earth";
    }

    private static List<AlchemyEffectSave> duplicateEffects(AlchemyResourceSave valid)
    {
        var effects = new List<AlchemyEffectSave>();
        AlchemyEffectSave original = CloneEffect(valid.Effects![0]);
        effects.Add(original);
        effects.Add(CloneEffect(original));
        return effects;
    }

    private static AlchemyEffectSave CloneEffect(AlchemyEffectSave source)
        => new() { Kind = source.Kind, Magnitude01 = source.Magnitude01, Text = source.Text };

    private static AlchemyResourceSave Clone(AlchemyResourceSave source)
    {
        var copy = new AlchemyResourceSave
        {
            Id = source.Id,
            Seed = source.Seed,
            Name = source.Name,
            Slug = source.Slug,
            ResultElement = source.ResultElement,
            School = source.School,
            Rarity = source.Rarity,
            Form = source.Form,
            Tags = source.Tags,
            UnitValue = source.UnitValue,
            DensityKgPerM3 = source.DensityKgPerM3,
            Stability01 = source.Stability01,
            Potency01 = source.Potency01,
            Purity01 = source.Purity01,
            HexColor = source.HexColor,
            Origin = source.Origin,
            Biome = source.Biome,
            OriginDetail = source.OriginDetail,
            CompatibleItemId = source.CompatibleItemId,
            InventoryKind = source.InventoryKind,
            UnitWeightKg = source.UnitWeightKg,
            StackLimit = source.StackLimit,
            Description = source.Description,
            Elements = source.Elements is null ? null : [.. source.Elements],
            Effects = source.Effects is null
                ? null
                : source.Effects.ConvertAll(CloneEffect),
        };
        return copy;
    }

    private static AlchemySaveState CloneState(AlchemySaveState source)
    {
        var copy = new AlchemySaveState
        {
            SchemaVersion = source.SchemaVersion,
            ContentVersion = source.ContentVersion,
            RulesetVersion = source.RulesetVersion,
            Resources = source.Resources is null ? null : source.Resources.ConvertAll(Clone),
            KnownRecipes = source.KnownRecipes is null ? null : [.. source.KnownRecipes],
            Stacks = source.Stacks is null
                ? null
                : source.Stacks.ConvertAll(static stack => new AlchemyStackSave { Slug = stack.Slug, Count = stack.Count }),
        };
        return copy;
    }

    private static string SetJsonProperty(string json, string propertyName, string rawValue)
    {
        string token = "\"" + propertyName + "\":";
        int start = json.IndexOf(token, StringComparison.Ordinal);
        Assert.True(start >= 0, $"Свойство {propertyName} не найдено в JSON.");
        int valueStart = start + token.Length;
        int end = valueStart;
        while (end < json.Length && json[end] != ',' && json[end] != '}')
        {
            end++;
        }

        return string.Concat(json.AsSpan(0, valueStart), rawValue, json.AsSpan(end));
    }
}