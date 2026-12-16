using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.SkyEvents;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Каталог событий неба: целостность описаний, покрытие типов/категорий, соответствие масок
/// биомов и отсутствие запрещённых API в исходниках ядра.
/// </summary>
public sealed class SkyEventsCatalogTests
{
    [Fact]
    public void Catalog_ContainsEveryKindExactlyOnce()
    {
        var seen = new Dictionary<SkyEventKind, string>();
        foreach (SkyEventKind kind in Enum.GetValues<SkyEventKind>())
        {
            foreach (SkyEventDefinition definition in SkyEventCatalog.All)
            {
                if (definition.Kind == kind)
                {
                    Assert.False(seen.ContainsKey(kind), $"Тип {kind} описан дважды.");
                    seen[kind] = definition.Id;
                }
            }
        }

        Assert.Equal(Enum.GetValues<SkyEventKind>().Length, seen.Count);
    }

    [Fact]
    public void Catalog_DefinitionsAreValidAndUnique()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (SkyEventDefinition definition in SkyEventCatalog.All)
        {
            definition.Validate();
            Assert.True(ids.Add(definition.Id), $"Дублирующийся идентификатор: {definition.Id}");
            Assert.NotNull(SkyEventCatalog.ById(definition.Id));
            Assert.True(definition.MaxDuration <= SkyEventDefinition.MaxDurationSeconds);
            Assert.True(definition.Weight is >= 1 and <= 100);
        }

        Assert.Null(SkyEventCatalog.ById("нет-такого"));
        Assert.Null(SkyEventCatalog.ById(null));
        Assert.Null(SkyEventCatalog.ById(string.Empty));
        Assert.Equal(SkyEventCatalog.All.Count, ids.Count);
        Assert.True(SkyEventCatalog.TotalWeight > 0);
    }

    [Fact]
    public void Catalog_CoversAllCategoriesAndConsequences()
    {
        var categories = new HashSet<SkyEventCategory>();
        var consequences = new HashSet<SkyConsequenceKind>();
        var rarities = new HashSet<SkyEventRarity>();
        var sites = SkyEventSite.None;
        foreach (SkyEventDefinition definition in SkyEventCatalog.All)
        {
            categories.Add(definition.Category);
            consequences.Add(definition.Consequence);
            rarities.Add(definition.Rarity);
            sites |= definition.Sites;
        }

        foreach (SkyEventCategory category in Enum.GetValues<SkyEventCategory>())
        {
            Assert.Contains(category, categories);
        }

        // Все типы последствий из ТЗ задействованы хотя бы одним событием.
        foreach (SkyConsequenceKind consequence in Enum.GetValues<SkyConsequenceKind>())
        {
            Assert.Contains(consequence, consequences);
        }

        Assert.Equal(4, rarities.Count);
        Assert.Equal(SkyEventSite.All, sites);
    }

    [Fact]
    public void Catalog_BiomeMaskMatchesPlanetTypes()
    {
        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            SkyBiomeMask mask = SkyEventCatalog.BiomeOf(type);
            Assert.NotEqual(SkyBiomeMask.None, mask);
            Assert.Equal(mask & SkyBiomeMask.All, mask);
        }

        Assert.Equal(SkyBiomeMask.GasGiant, SkyEventCatalog.BiomeOf(PlanetType.GasGiant));
        Assert.Equal(SkyBiomeMask.Toxic, SkyEventCatalog.BiomeOf(PlanetType.Toxic));
        Assert.True(SkyEventCatalog.HasAtmosphere(PlanetType.Toxic));
        Assert.False(SkyEventCatalog.HasAtmosphere(PlanetType.Rocky));
    }

    [Fact]
    public void Definition_Validate_RejectsBrokenValues()
    {
        SkyEventDefinition valid = SkyEventCatalog.All[0];
        valid.Validate();

        Assert.Throws<ArgumentException>(() => (valid with { Id = " " }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (valid with { Weight = 0 }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (valid with { Weight = 101 }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (valid with { MinDuration = 1.0 }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (valid with { MaxDuration = 1.0 }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (valid with { MinAltitudeDeg = -1.0 }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (valid with { MaxAltitudeDeg = 91.0 }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (valid with { AngularSpeedDegPerSec = -1.0 }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (valid with { Brightness = 0.0f }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (valid with { DangerLevel = 4 }).Validate());
        Assert.Throws<ArgumentException>(() => (valid with { Biomes = SkyBiomeMask.None }).Validate());
        Assert.Throws<ArgumentException>(() => (valid with { Sites = SkyEventSite.None }).Validate());
        Assert.Throws<ArgumentException>(() => (valid with { ScannerLine = "  " }).Validate());
    }

    [Fact]
    public void CoreSkyEventSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string directory = Path.Combine(root!, "src", "Core", "SkyEvents");
        string[] files = Directory.GetFiles(directory, "*.cs");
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

    [Fact]
    public void Text_FormatsDirectionsAltitudeAndTime()
    {
        Assert.Equal("ПО КУРСУ", SkyEventText.DirectionLabel(0.0));
        Assert.Equal("СПРАВА", SkyEventText.DirectionLabel(90.0));
        Assert.Equal("ЗА КОРМОЙ", SkyEventText.DirectionLabel(180.0));
        Assert.Equal("СЛЕВА", SkyEventText.DirectionLabel(270.0));
        Assert.Equal("ПО КУРСУ", SkyEventText.DirectionLabel(360.0));
        Assert.Equal("ПО КУРСУ", SkyEventText.DirectionLabel(-5.0));
        Assert.Equal("—", SkyEventText.DirectionLabel(double.NaN));

        Assert.Equal("У ГОРИЗОНТА", SkyEventText.AltitudeLabel(2.0));
        Assert.Equal("НИЗКО", SkyEventText.AltitudeLabel(20.0));
        Assert.Equal("ВЫСОКО", SkyEventText.AltitudeLabel(40.0));
        Assert.Equal("В ЗЕНИТЕ", SkyEventText.AltitudeLabel(80.0));

        Assert.Equal("0 с", SkyEventText.FormatSeconds(-1.0));
        Assert.Equal("12 с", SkyEventText.FormatSeconds(11.2));
        Assert.Equal("2:05", SkyEventText.FormatSeconds(125.0));

        Assert.Equal("ОБЫЧНОЕ", SkyEventText.RarityLabel(SkyEventRarity.Common));
        Assert.Equal("ИСКЛЮЧИТЕЛЬНОЕ", SkyEventText.RarityLabel(SkyEventRarity.Exceptional));
        Assert.Equal("РАДИАЦИЯ", SkyEventText.ConsequenceLabel(SkyConsequenceKind.Radiation));
        Assert.Equal("ПИРАТЫ", SkyEventText.ShipRoleLabel(SkyEventShipRole.Pirate));
    }

    private static string? FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}