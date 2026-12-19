using System;
using System.Collections.Generic;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Media;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Медиасети фракций: каналы, соцсети, языки, флагманы и детерминизм генератора.
/// </summary>
public sealed class MediaNetworkTests
{
    [Fact]
    public void Build_CreatesAllFactionChannelsDeterministically()
    {
        var first = new MediaNetworkGenerator(MediaTestKit.WorldSeed).Build();
        var second = new MediaNetworkGenerator(MediaTestKit.WorldSeed).Build();
        int expected = 0;
        for (int i = 0; i < FactionMediaCatalog.All.Count; i++)
        {
            expected += FactionMediaCatalog.All[i].Channels.Count;
        }

        Assert.Equal(expected, first.Count);
        Assert.Equal(expected, second.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first.Outlets[i].Id, second.Outlets[i].Id);
            Assert.Equal(first.Outlets[i].Name, second.Outlets[i].Name);
            Assert.Equal(first.Outlets[i].Language, second.Outlets[i].Language);
            Assert.Equal(first.Outlets[i].OwnerFaction, second.Outlets[i].OwnerFaction);
        }
    }

    [Fact]
    public void EveryFaction_HasFlagshipSocialNetworkAndOwnLanguages()
    {
        MediaNetwork network = new MediaNetworkGenerator(MediaTestKit.WorldSeed).Build();
        for (int i = 0; i < FactionMediaCatalog.All.Count; i++)
        {
            FactionMediaProfile profile = FactionMediaCatalog.All[i];
            MediaOutlet[] outlets = network.ForFaction(profile.Faction);
            Assert.Equal(profile.Channels.Count, outlets.Length);
            var kinds = new HashSet<MediaOutletKind>();
            for (int j = 0; j < outlets.Length; j++)
            {
                Assert.Equal(profile.Faction, outlets[j].OwnerFaction);
                Assert.Contains(outlets[j].Language, profile.Languages);
                Assert.True(kinds.Add(outlets[j].Kind));
            }

            Assert.Contains(MediaOutletKind.SocialNetwork, kinds);
            MediaOutlet? flagship = network.FlagshipOf(profile.Faction);
            Assert.NotNull(flagship);
            Assert.Equal(profile.Flagship, flagship!.Kind);
        }
    }

    [Fact]
    public void Network_IdsAreUniqueAndFindable()
    {
        MediaNetwork network = new MediaNetworkGenerator(MediaTestKit.WorldSeed).Build();
        var ids = new HashSet<ulong>();
        for (int i = 0; i < network.Count; i++)
        {
            MediaOutlet outlet = network.Outlets[i];
            Assert.True(ids.Add(outlet.Id));
            Assert.Same(outlet, network.FindById(outlet.Id));
        }

        Assert.Equal(FactionMediaCatalog.All.Count, network.ForKind(MediaOutletKind.SocialNetwork).Length);
        Assert.Null(network.FindById(0UL));
    }

    [Fact]
    public void DifferentWorldSeed_ChangesNetwork()
    {
        MediaNetwork first = new MediaNetworkGenerator(MediaTestKit.WorldSeed).Build();
        MediaNetwork second = new MediaNetworkGenerator(MediaTestKit.WorldSeed + 1UL).Build();
        bool different = false;
        for (int i = 0; i < Math.Min(first.Count, second.Count); i++)
        {
            if (first.Outlets[i].Id != second.Outlets[i].Id
                || !string.Equals(first.Outlets[i].Name, second.Outlets[i].Name, StringComparison.Ordinal))
            {
                different = true;
                break;
            }
        }

        Assert.True(different);
    }

    [Fact]
    public void Catalog_CoversEveryFactionAndValidates()
    {
        Assert.Equal(Enum.GetValues<FactionId>().Length, FactionMediaCatalog.All.Count);
        for (int i = 0; i < FactionMediaCatalog.All.Count; i++)
        {
            FactionMediaCatalog.All[i].Validate();
            Assert.Same(FactionMediaCatalog.All[i], FactionMediaCatalog.Find(FactionMediaCatalog.All[i].Faction));
        }

        Assert.True(MediaLanguageCatalog.Validate());
    }

    [Fact]
    public void State_AddsWholeNetwork()
    {
        MediaNetwork network = new MediaNetworkGenerator(MediaTestKit.WorldSeed).Build();
        var state = new MediaState(MediaTestKit.WorldSeed);
        int added = state.AddNetwork(network);
        Assert.Equal(network.Count, added);
        Assert.Equal(network.Count, state.Outlets.Count);
        Assert.Equal(0, state.AddNetwork(network));
    }
}