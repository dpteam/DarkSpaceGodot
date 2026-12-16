using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Seamless;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты числовых профилей качества, клампов, JSON round-trip и запрещённых API.</summary>
public sealed class SeamlessQualityProfileTests
{
    private const string OutOfRangeJson =
        "{\"SchemaVersion\":1,\"Level\":2,\"LodDetailScale\":100.0,\"DrawDistanceScale\":0.01,"
        + "\"GenerationSpeedMultiplier\":8.0,\"TerrainLodBias\":0.1,\"MaxObjectsPerFrame\":-5,"
        + "\"MaxChunksPerFrame\":999999,\"MaxTrianglesPerFrame\":-1,\"MaxMemoryBytesPerFrame\":-100,"
        + "\"MaxCachedObjects\":999999,\"MaxCachedChunks\":-1,\"MaxCachedTriangles\":-2,"
        + "\"MaxCachedMemoryBytes\":-3,\"MaxConcurrentGenerations\":99}";

    [Fact]
    public void Profiles_PresetsAreNumericMonotonicAndHaveBudgets()
    {
        SeamlessQualityLevel[] levels =
        {
            SeamlessQualityLevel.LowSpec,
            SeamlessQualityLevel.Low,
            SeamlessQualityLevel.Medium,
            SeamlessQualityLevel.High,
            SeamlessQualityLevel.Ultra,
        };
        Assert.Equal(levels.Length, SeamlessQualityProfile.AllPresets.Count);
        SeamlessQualityProfile? previous = null;
        for (int i = 0; i < levels.Length; i++)
        {
            SeamlessQualityProfile profile = SeamlessQualityProfile.ForLevel(levels[i]);
            Assert.Equal(levels[i], profile.Level);
            Assert.Equal(SeamlessQualityProfile.CurrentSchemaVersion, profile.SchemaVersion);
            Assert.Equal(profile, SeamlessQualityProfile.AllPresets[i]);
            Assert.Equal(profile, profile.Clamped());
            SeamlessStreamingBudget budget = profile.ToBudget();
            Assert.Equal(profile.MaxObjectsPerFrame, budget.MaxObjectsPerFrame);
            Assert.Equal(profile.MaxChunksPerFrame, budget.MaxChunksPerFrame);
            Assert.Equal(profile.MaxTrianglesPerFrame, budget.MaxTrianglesPerFrame);
            Assert.Equal(profile.MaxMemoryBytesPerFrame, budget.MaxMemoryBytesPerFrame);
            Assert.Equal(profile.MaxCachedObjects, budget.MaxCachedObjects);
            Assert.Equal(profile.MaxCachedChunks, budget.MaxCachedChunks);
            Assert.Equal(profile.MaxCachedTriangles, budget.MaxCachedTriangles);
            Assert.Equal(profile.MaxCachedMemoryBytes, budget.MaxCachedMemoryBytes);
            Assert.Equal(profile.GenerationSpeedMultiplier, budget.GenerationSpeedMultiplier);
            Assert.Equal(profile.LodDetailScale, budget.LodDetailScale);
            Assert.InRange(profile.MaxConcurrentGenerations, 1, 8);
            Assert.True(profile.LodDetailScale >= SeamlessQualityProfile.MinScale && profile.LodDetailScale <= SeamlessQualityProfile.MaxScale);
            Assert.True(profile.DrawDistanceScale >= SeamlessQualityProfile.MinScale && profile.DrawDistanceScale <= SeamlessQualityProfile.MaxScale);
            Assert.True(profile.TerrainLodBias >= SeamlessQualityProfile.MinScale && profile.TerrainLodBias <= SeamlessQualityProfile.MaxScale);

            if (previous is not null)
            {
                Assert.True(profile.LodDetailScale >= previous.LodDetailScale);
                Assert.True(profile.DrawDistanceScale >= previous.DrawDistanceScale);
                Assert.True(profile.GenerationSpeedMultiplier >= previous.GenerationSpeedMultiplier);
                Assert.True(profile.TerrainLodBias >= previous.TerrainLodBias);
                Assert.True(profile.MaxObjectsPerFrame >= previous.MaxObjectsPerFrame);
                Assert.True(profile.MaxChunksPerFrame >= previous.MaxChunksPerFrame);
                Assert.True(profile.MaxTrianglesPerFrame >= previous.MaxTrianglesPerFrame);
                Assert.True(profile.MaxMemoryBytesPerFrame >= previous.MaxMemoryBytesPerFrame);
                Assert.True(profile.MaxCachedObjects >= previous.MaxCachedObjects);
                Assert.True(profile.MaxCachedChunks >= previous.MaxCachedChunks);
                Assert.True(profile.MaxCachedTriangles >= previous.MaxCachedTriangles);
                Assert.True(profile.MaxCachedMemoryBytes >= previous.MaxCachedMemoryBytes);
                Assert.True(profile.MaxConcurrentGenerations >= previous.MaxConcurrentGenerations);
            }

            previous = profile;
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => SeamlessQualityProfile.ForLevel((SeamlessQualityLevel)99));
    }

    [Fact]
    public void Profiles_JsonRoundTrip_IsExactAndDeterministic()
    {
        foreach (SeamlessQualityProfile profile in SeamlessQualityProfile.AllPresets)
        {
            string json = profile.ToJson();
            Assert.False(string.IsNullOrWhiteSpace(json));
            Assert.Contains("\"SchemaVersion\":1", json, StringComparison.Ordinal);
            Assert.DoesNotContain("\n", json, StringComparison.Ordinal);
            SeamlessQualityProfile parsed = SeamlessQualityProfile.FromJson(json);
            Assert.Equal(profile, parsed);
            Assert.Equal(json, parsed.ToJson());
            Assert.True(SeamlessQualityProfile.TryFromJson(json, out SeamlessQualityProfile? tryParsed));
            Assert.Equal(profile, tryParsed);
        }
    }

    [Fact]
    public void Profiles_ClampOutOfRangeValues()
    {
        var raw = new SeamlessQualityProfile
        {
            SchemaVersion = 7,
            Level = (SeamlessQualityLevel)99,
            LodDetailScale = 999.0,
            DrawDistanceScale = -1.0,
            GenerationSpeedMultiplier = double.NaN,
            TerrainLodBias = 0.0,
            MaxObjectsPerFrame = -10,
            MaxChunksPerFrame = 9_999_999,
            MaxTrianglesPerFrame = -1,
            MaxMemoryBytesPerFrame = -5,
            MaxCachedObjects = 9_999_999,
            MaxCachedChunks = -3,
            MaxCachedTriangles = -4,
            MaxCachedMemoryBytes = -5,
            MaxConcurrentGenerations = 100,
        };
        SeamlessQualityProfile clamped = raw.Clamped();
        Assert.Equal(SeamlessQualityProfile.CurrentSchemaVersion, clamped.SchemaVersion);
        Assert.Equal(SeamlessQualityLevel.LowSpec, clamped.Level);
        Assert.Equal(SeamlessQualityProfile.MaxScale, clamped.LodDetailScale);
        Assert.Equal(SeamlessQualityProfile.MinScale, clamped.DrawDistanceScale);
        Assert.Equal(1.0, clamped.GenerationSpeedMultiplier);
        Assert.Equal(SeamlessQualityProfile.MinScale, clamped.TerrainLodBias);
        Assert.Equal(0, clamped.MaxObjectsPerFrame);
        Assert.Equal(SeamlessStreamingBudget.MaxChunksPerFrameCap, clamped.MaxChunksPerFrame);
        Assert.Equal(0, clamped.MaxTrianglesPerFrame);
        Assert.Equal(0, clamped.MaxMemoryBytesPerFrame);
        Assert.Equal(SeamlessStreamingBudget.MaxCachedObjectsCap, clamped.MaxCachedObjects);
        Assert.Equal(0, clamped.MaxCachedChunks);
        Assert.Equal(0, clamped.MaxCachedTriangles);
        Assert.Equal(0, clamped.MaxCachedMemoryBytes);
        Assert.Equal(SeamlessQualityProfile.MaxConcurrentGenerationsCap, clamped.MaxConcurrentGenerations);
        Assert.Equal(clamped, clamped.Clamped());

        SeamlessQualityProfile fromJson = SeamlessQualityProfile.FromJson(OutOfRangeJson);
        Assert.Equal(SeamlessQualityLevel.Medium, fromJson.Level);
        Assert.Equal(SeamlessQualityProfile.MaxScale, fromJson.LodDetailScale);
        Assert.Equal(SeamlessQualityProfile.MinScale, fromJson.DrawDistanceScale);
        Assert.Equal(SeamlessStreamingBudget.MaxSpeedMultiplier, fromJson.GenerationSpeedMultiplier);
        Assert.Equal(SeamlessQualityProfile.MinScale, fromJson.TerrainLodBias);
        Assert.Equal(0, fromJson.MaxObjectsPerFrame);
        Assert.Equal(SeamlessStreamingBudget.MaxChunksPerFrameCap, fromJson.MaxChunksPerFrame);
        Assert.Equal(0, fromJson.MaxTrianglesPerFrame);
        Assert.Equal(0, fromJson.MaxMemoryBytesPerFrame);
        Assert.Equal(SeamlessStreamingBudget.MaxCachedObjectsCap, fromJson.MaxCachedObjects);
        Assert.Equal(0, fromJson.MaxCachedChunks);
        Assert.Equal(0, fromJson.MaxCachedTriangles);
        Assert.Equal(0, fromJson.MaxCachedMemoryBytes);
        Assert.Equal(SeamlessQualityProfile.MaxConcurrentGenerationsCap, fromJson.MaxConcurrentGenerations);
    }

    [Fact]
    public void Profiles_BrokenJson_IsRejectedWithInvalidData()
    {
        string[] broken =
        {
            null!,
            string.Empty,
            "   ",
            "not json",
            "{}",
            "null",
            "[]",
            OutOfRangeJson.Replace("\"SchemaVersion\":1", "\"SchemaVersion\":2", StringComparison.Ordinal),
            OutOfRangeJson.Replace("\"SchemaVersion\":1", "\"SchemaVersion\":0", StringComparison.Ordinal),
            OutOfRangeJson.Replace("\"Level\":2", "\"Level\":99", StringComparison.Ordinal),
            OutOfRangeJson.Replace("\"Level\":2", "\"Level\":-1", StringComparison.Ordinal),
            OutOfRangeJson.Replace(",\"MaxConcurrentGenerations\":99", string.Empty, StringComparison.Ordinal),
            OutOfRangeJson.Replace("\"MaxObjectsPerFrame\":-5", "\"MaxObjectsPerFrame\":\"много\"", StringComparison.Ordinal),
            OutOfRangeJson.Replace("\"LodDetailScale\":100.0", "\"LodDetailScale\":1e999", StringComparison.Ordinal),
            OutOfRangeJson.Replace("\"SchemaVersion\":1", "\"SchemaVersion\":\"abc\"", StringComparison.Ordinal),
            "{\"SchemaVersion\":1}",
        };

        for (int i = 0; i < broken.Length; i++)
        {
            string json = broken[i];
            Assert.Throws<InvalidDataException>(() => SeamlessQualityProfile.FromJson(json));
            Assert.False(SeamlessQualityProfile.TryFromJson(json, out SeamlessQualityProfile? profile));
            Assert.Null(profile);
        }

        // Лишние поля игнорируются (совместимость вперёд), а валидные поля остаются.
        string withExtra = OutOfRangeJson.Replace("\"SchemaVersion\":1", "\"FutureField\":\"ignored\",\"SchemaVersion\":1", StringComparison.Ordinal);
        SeamlessQualityProfile parsed = SeamlessQualityProfile.FromJson(withExtra);
        Assert.Equal(SeamlessQualityLevel.Medium, parsed.Level);
    }

    [Fact]
    public void CoreSeamlessSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string seamlessDir = Path.Combine(root!, "src", "Core", "Seamless");
        string[] files = Directory.GetFiles(seamlessDir, "*.cs");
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
            "Guid.NewGuid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Thread.Sleep",
            ".Wait()",
            ".Result",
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
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DarkSpace.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }
}
