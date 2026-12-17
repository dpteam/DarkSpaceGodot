using System;
using System.Collections.Generic;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Media;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Каталог и генератор инопланетных изданий: архетипы, детерминизм, язык и диапазоны.</summary>
public sealed class MediaOutletTests
{
    [Fact]
    public void Catalog_CoversAllArchetypesAndHasAtLeastTwelve()
    {
        MediaOutletCatalog.ValidateCatalog();
        Assert.True(MediaOutletCatalog.Count >= 12, "Каталог должен содержать минимум 12 архетипов.");
        Assert.Equal(16, MediaOutletCatalog.Count);
    }

    [Fact]
    public void Catalog_ContainsRequiredArchetypes()
    {
        MediaOutletKind[] required =
        {
            MediaOutletKind.NewsAgency,
            MediaOutletKind.Tabloid,
            MediaOutletKind.StateBroadcaster,
            MediaOutletKind.PirateRadio,
            MediaOutletKind.ScienceJournal,
            MediaOutletKind.SocialNetwork,
            MediaOutletKind.ReligiousChannel,
        };
        foreach (MediaOutletKind kind in required)
        {
            MediaOutletDefinition? definition = MediaOutletCatalog.Find(kind);
            Assert.NotNull(definition);
            Assert.NotEmpty(definition!.NameWords);
            Assert.NotEmpty(definition.Mottos);
            Assert.False(string.IsNullOrWhiteSpace(definition.LogoPrefix));
            Assert.True(definition.MinReputation <= definition.MaxReputation);
            Assert.True(definition.MinTrust <= definition.MaxTrust);
            Assert.True(definition.MinSensationalism <= definition.MaxSensationalism);
            Assert.True(definition.MinIntervalSeconds <= definition.MaxIntervalSeconds);
            Assert.True(definition.MinImportance <= definition.MaxImportance);
            Assert.InRange(definition.SilencePermille, 0, 1000);
        }
    }

    [Fact]
    public void Generate_IsDeterministic()
    {
        MediaOutlet first = MediaTestKit.OutletGenerator.Generate(MediaTestKit.OwnerSeed, 3, FactionId.EmpireOfDawn);
        MediaOutlet second = MediaTestKit.OutletGenerator.Generate(MediaTestKit.OwnerSeed, 3, FactionId.EmpireOfDawn);
        Assert.Equal(first, second);
        Assert.Equal(first.Id, second.Id);
        Assert.Equal(first.Name, second.Name);
        Assert.Equal(first.Region, second.Region);
    }

    [Fact]
    public void Generate_DependsOnOwnerAndIndex()
    {
        MediaOutlet first = MediaTestKit.OutletGenerator.Generate(MediaTestKit.OwnerSeed, 0, FactionId.VoidSyndicate);
        MediaOutlet otherOwner = MediaTestKit.OutletGenerator.Generate(MediaTestKit.OwnerSeed + 1, 0, FactionId.VoidSyndicate);
        MediaOutlet otherIndex = MediaTestKit.OutletGenerator.Generate(MediaTestKit.OwnerSeed, 1, FactionId.VoidSyndicate);
        Assert.NotEqual(first.Id, otherOwner.Id);
        Assert.NotEqual(first.Id, otherIndex.Id);
    }

    [Fact]
    public void Generate_HonorsForcedKind()
    {
        MediaOutlet outlet = MediaTestKit.Outlet(MediaOutletKind.PirateRadio);
        Assert.Equal(MediaOutletKind.PirateRadio, outlet.Kind);
        Assert.Equal(MediaBias.Opposition, outlet.Bias);
        Assert.Equal(MediaTone.Pirate, outlet.Tone);
    }

    [Fact]
    public void Generate_LanguageMatchesFactionPool()
    {
        var pools = new Dictionary<FactionId, MediaLanguage[]>
        {
            [FactionId.OrderOfKeepers] = new[] { MediaLanguage.KeeperCant, MediaLanguage.MachineBinary, MediaLanguage.Imperial },
            [FactionId.VoidSyndicate] = new[] { MediaLanguage.SyndicateCode, MediaLanguage.TradePidgin, MediaLanguage.MachineBinary },
            [FactionId.EmpireOfDawn] = new[] { MediaLanguage.Imperial, MediaLanguage.MachineBinary, MediaLanguage.ArchitectLiturgical },
            [FactionId.GreatArchitectCult] = new[] { MediaLanguage.ArchitectLiturgical, MediaLanguage.AlienChoir, MediaLanguage.Imperial },
            [FactionId.FreeTradersGuild] = new[] { MediaLanguage.TradePidgin, MediaLanguage.SyndicateCode, MediaLanguage.Imperial },
            [FactionId.RustRaiders] = new[] { MediaLanguage.ClanPidgin, MediaLanguage.SyndicateCode, MediaLanguage.AlienChoir },
        };
        foreach (KeyValuePair<FactionId, MediaLanguage[]> pair in pools)
        {
            for (int index = 0; index < 6; index++)
            {
                MediaOutlet outlet = MediaTestKit.OutletGenerator.Generate(MediaTestKit.OwnerSeed, index, pair.Key);
                Assert.Contains(outlet.Language, pair.Value);
            }
        }
    }

    [Fact]
    public void Generate_StatsAndCadenceAreWithinBounds()
    {
        for (int index = 0; index < 20; index++)
        {
            MediaOutlet outlet = MediaTestKit.OutletGenerator.Generate(MediaTestKit.OwnerSeed, index, FactionId.VoidSyndicate);
            Assert.InRange(outlet.Reputation, 0, 100);
            Assert.InRange(outlet.Trust, 0, 100);
            Assert.InRange(outlet.Sensationalism, 0, 100);
            Assert.InRange(outlet.MinimumImportance, 0, 1000);
            Assert.InRange(outlet.PublicationIntervalSeconds, MediaOutlet.MinIntervalSeconds, MediaOutlet.MaxIntervalSeconds);
            Assert.NotNull(outlet.Region);
            Assert.False(string.IsNullOrWhiteSpace(outlet.Name));
            Assert.False(string.IsNullOrWhiteSpace(outlet.Logo));
            Assert.False(string.IsNullOrWhiteSpace(outlet.Motto));
        }
    }

    [Fact]
    public void GenerateSet_IsDeterministicAndUnique()
    {
        IReadOnlyList<MediaOutlet> first = MediaTestKit.OutletGenerator.GenerateSet(
            MediaTestKit.OwnerSeed,
            8,
            FactionId.FreeTradersGuild);
        IReadOnlyList<MediaOutlet> second = MediaTestKit.OutletGenerator.GenerateSet(
            MediaTestKit.OwnerSeed,
            8,
            FactionId.FreeTradersGuild);
        Assert.Equal(8, first.Count);
        Assert.Equal(8, second.Count);
        var ids = new HashSet<ulong>();
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i], second[i]);
            Assert.True(ids.Add(first[i].Id), "Идентификаторы изданий должны быть уникальны.");
        }
    }

    }