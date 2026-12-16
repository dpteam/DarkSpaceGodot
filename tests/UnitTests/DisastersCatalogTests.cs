using System;
using System.Collections.Generic;
using DarkSpace.Core.Disasters;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога бедствий «Течи», сидов, конфигурации и запрещённых API.</summary>
public sealed class DisastersCatalogTests
{
    [Fact]
    public void Catalog_HasAtLeastSixTypes_WithUniqueIdsKindsAndRequiredKinds()
    {
        Assert.True(DisasterCatalog.Count >= 6);
        Assert.Equal(DisasterCatalog.Count, DisasterCatalog.All.Count);
        Assert.Equal(Enum.GetValues<DisasterKind>().Length, DisasterCatalog.Count);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var kinds = new HashSet<DisasterKind>();
        for (int i = 0; i < DisasterCatalog.All.Count; i++)
        {
            DisasterDefinition def = DisasterCatalog.All[i];
            Assert.True(ids.Add(def.Id), $"Повторяющийся id: {def.Id}");
            Assert.True(kinds.Add(def.Kind), $"Повторяющийся тип: {def.Kind}");
            Assert.Same(def, DisasterCatalog.Get(def.Kind));
            Assert.Same(def, DisasterCatalog.FindById(def.Id));
            Assert.Same(def, DisasterCatalog.GetById(def.Id));
        }

        Assert.Equal(DisasterKind.ReactorOverheat, DisasterCatalog.GetById(DisasterCatalog.ReactorOverheatId).Kind);
        Assert.Equal(DisasterKind.HullBreach, DisasterCatalog.GetById(DisasterCatalog.HullBreachId).Kind);
        Assert.Equal(DisasterKind.GravityFailure, DisasterCatalog.GetById(DisasterCatalog.GravityFailureId).Kind);
        Assert.Equal(DisasterKind.Fire, DisasterCatalog.GetById(DisasterCatalog.FireId).Kind);
        Assert.Equal(DisasterKind.MeteorBarrage, DisasterCatalog.GetById(DisasterCatalog.MeteorBarrageId).Kind);
        Assert.Equal(DisasterKind.RadiationFlash, DisasterCatalog.GetById(DisasterCatalog.RadiationFlashId).Kind);

        Assert.Null(DisasterCatalog.FindById(null));
        Assert.Null(DisasterCatalog.FindById(string.Empty));
        Assert.Null(DisasterCatalog.FindById("no.such.disaster"));
        Assert.Throws<KeyNotFoundException>(() => DisasterCatalog.GetById("no.such.disaster"));
        Assert.Throws<ArgumentOutOfRangeException>(() => DisasterCatalog.Get((DisasterKind)99));
    }

    [Fact]
    public void Catalog_DefinitionsHaveValidParametersAndCrewActions()
    {
        var categories = new HashSet<DisasterCategory>();
        var rarities = new HashSet<DisasterRarity>();
        for (int i = 0; i < DisasterCatalog.All.Count; i++)
        {
            DisasterDefinition def = DisasterCatalog.All[i];
            categories.Add(def.Category);
            rarities.Add(def.Rarity);

            Assert.False(string.IsNullOrWhiteSpace(def.Id));
            Assert.False(string.IsNullOrWhiteSpace(def.Title));
            Assert.False(string.IsNullOrWhiteSpace(def.TelegraphText));
            Assert.False(string.IsNullOrWhiteSpace(def.Description));
            Assert.NotEqual(ShipCompartmentMask.None, def.Compartments);
            Assert.InRange(def.Weight, 1, 100);
            Assert.True(def.MinSeverity <= def.MaxSeverity);
            Assert.InRange(def.TelegraphSeconds, DisasterDefinition.MinTelegraphSeconds, DisasterDefinition.MaxTelegraphSeconds);
            Assert.InRange(def.CooldownSeconds, 0, DisasterDefinition.MaxCooldownSeconds);
            Assert.InRange(def.DurationSeconds, 0.0, DisasterDefinition.MaxDurationSeconds);
            Assert.True(def.WarningThreshold >= 0.0);
            Assert.True(def.CriticalThreshold > def.WarningThreshold);
            Assert.NotEmpty(def.Actions);

            var actions = new HashSet<DisasterActionKind>();
            for (int a = 0; a < def.Actions.Count; a++)
            {
                DisasterActionDefinition action = def.Actions[a];
                Assert.True(actions.Add(action.Action), $"Повторяющееся действие {def.Id}.{action.Action}");
                Assert.False(string.IsNullOrWhiteSpace(action.Code));
                Assert.False(string.IsNullOrWhiteSpace(action.Title));
                Assert.False(string.IsNullOrWhiteSpace(action.Description));
                Assert.Equal(DisasterCatalog.ActionCode(action.Action), action.Code);
            }
        }

        foreach (DisasterCategory category in Enum.GetValues<DisasterCategory>())
        {
            Assert.Contains(category, categories);
        }

        foreach (DisasterRarity rarity in Enum.GetValues<DisasterRarity>())
        {
            Assert.Contains(rarity, rarities);
        }

        Assert.True(HasAction(DisasterCatalog.Get(DisasterKind.ReactorOverheat), DisasterActionKind.DumpHeat));
        Assert.True(HasAction(DisasterCatalog.Get(DisasterKind.ReactorOverheat), DisasterActionKind.ScramReactor));
        Assert.True(HasAction(DisasterCatalog.Get(DisasterKind.HullBreach), DisasterActionKind.WeldBreach));
        Assert.True(HasAction(DisasterCatalog.Get(DisasterKind.HullBreach), DisasterActionKind.EmergencyOxygen));
        Assert.True(HasAction(DisasterCatalog.Get(DisasterKind.HullBreach), DisasterActionKind.SealCompartment));
        Assert.True(HasAction(DisasterCatalog.Get(DisasterKind.GravityFailure), DisasterActionKind.RestartGravity));
        Assert.True(HasAction(DisasterCatalog.Get(DisasterKind.Fire), DisasterActionKind.Extinguish));
        Assert.True(HasAction(DisasterCatalog.Get(DisasterKind.RadiationFlash), DisasterActionKind.Dosimetry));
        Assert.False(HasAction(DisasterCatalog.Get(DisasterKind.GravityFailure), DisasterActionKind.Extinguish));
    }

    private static bool HasAction(DisasterDefinition definition, DisasterActionKind action)
    {
        for (int i = 0; i < definition.Actions.Count; i++)
        {
            if (definition.Actions[i].Action == action)
            {
                return true;
            }
        }

        return false;
    }

    [Fact]
    public void Catalog_MasksNamesCodesAndSeverityScale_AreStable()
    {
        Assert.Equal(ShipCompartmentMask.Reactor, DisasterCatalog.ToMask(ShipCompartmentKind.Reactor));
        Assert.Equal(ShipCompartmentMask.None, DisasterCatalog.ToMask((ShipCompartmentKind)99));
        Assert.Equal(ShipCompartmentMask.Reactor, DisasterCatalog.Get(DisasterKind.ReactorOverheat).Compartments);

        for (int i = 0; i < (int)ShipLayout.CompartmentCount; i++)
        {
            var kind = (ShipCompartmentKind)i;
            Assert.True(ShipLayout.IsValid(kind));
            Assert.NotEqual(ShipCompartmentMask.None, DisasterCatalog.ToMask(kind));
            Assert.False(string.IsNullOrWhiteSpace(DisasterCatalog.CompartmentTitle(kind)));
            Assert.False(string.IsNullOrWhiteSpace(DisasterCatalog.CompartmentCode(kind)));
            Assert.NotEmpty(ShipLayout.GetAdjacent(kind));
        }

        Assert.False(ShipLayout.IsValid((ShipCompartmentKind)99));
        Assert.Empty(ShipLayout.GetAdjacent((ShipCompartmentKind)99));
        Assert.True(ShipLayout.AreAdjacent(ShipCompartmentKind.Reactor, ShipCompartmentKind.Engine));
        Assert.True(ShipLayout.AreAdjacent(ShipCompartmentKind.Hold, ShipCompartmentKind.Reactor));
        Assert.False(ShipLayout.AreAdjacent(ShipCompartmentKind.Bridge, ShipCompartmentKind.Reactor));

        Assert.Equal(0.6, DisasterCatalog.SeverityScale(DisasterSeverity.Minor));
        Assert.Equal(1.0, DisasterCatalog.SeverityScale(DisasterSeverity.Moderate));
        Assert.Equal(1.5, DisasterCatalog.SeverityScale(DisasterSeverity.Severe));
        Assert.Equal(2.2, DisasterCatalog.SeverityScale(DisasterSeverity.Critical));
        Assert.Equal(1.0, DisasterCatalog.SeverityScale((DisasterSeverity)99));

        Assert.Equal("seal-compartment", DisasterCatalog.ActionCode(DisasterActionKind.SealCompartment));
        Assert.Equal("dump-heat", DisasterCatalog.ActionCode(DisasterActionKind.DumpHeat));
        Assert.Equal("weld-breach", DisasterCatalog.ActionCode(DisasterActionKind.WeldBreach));
        Assert.Equal("dosimetry", DisasterCatalog.ActionCode(DisasterActionKind.Dosimetry));
        Assert.Equal("unknown", DisasterCatalog.ActionCode((DisasterActionKind)99));
        Assert.Equal("ok", DisasterCommandResult.ReasonCode(DisasterActionFailReason.None));
        Assert.Equal("no-power", DisasterCommandResult.ReasonCode(DisasterActionFailReason.NoPower));
        Assert.Equal("valve-closed", DisasterCommandResult.ReasonCode(DisasterActionFailReason.ValveClosed));
        Assert.Equal("compartment-destroyed", DisasterCommandResult.ReasonCode(DisasterActionFailReason.CompartmentDestroyed));
        Assert.Equal("Норма", DisasterCatalog.AlarmLevelTitle(DisasterAlarmLevel.Normal));
    }

    [Fact]
    public void Seeds_AreDeterministicAndDependOnTuple()
    {
        ulong root = DisasterSeeds.Root(0x51A7UL, 1, 1);
        Assert.Equal(root, DisasterSeeds.Root(0x51A7UL, 1, 1));
        Assert.NotEqual(root, DisasterSeeds.Root(0x51A7UL, 2, 1));
        Assert.NotEqual(root, DisasterSeeds.Root(0x51A7UL, 1, 2));
        Assert.Equal(DisasterSeeds.Root(0x51A7UL, 0, -5), DisasterSeeds.Root(0x51A7UL, 1, 1));

        ulong spawn = DisasterSeeds.Spawn(root, 3, 42);
        Assert.Equal(spawn, DisasterSeeds.Spawn(root, 3, 42));
        Assert.Equal(spawn, DisasterSeeds.For(root, 3, 42, DisasterSeedPurpose.Spawn, 0));
        Assert.NotEqual(spawn, DisasterSeeds.Spawn(root, 4, 42));
        Assert.NotEqual(spawn, DisasterSeeds.Spawn(root, 3, 43));
        Assert.Equal(DisasterSeeds.For(root, -1, -10, DisasterSeedPurpose.Spawn, -5), DisasterSeeds.Spawn(root, 0, 0));
        Assert.NotEqual(
            DisasterSeeds.For(root, 1, 1, DisasterSeedPurpose.MeteorImpact, 1),
            DisasterSeeds.For(root, 1, 1, DisasterSeedPurpose.ChainRoll, 1));
        Assert.NotEqual(DisasterSeeds.Mix(1UL), DisasterSeeds.Mix(2UL));
    }

    [Fact]
    public void Config_NormalizeClampsInvalidValues()
    {
        var config = new DisasterConfig
        {
            ContentVersion = -3,
            RulesetVersion = 0,
            MaxActiveDisasters = 999,
            MinGapBetweenDisastersSeconds = double.NaN,
            RarityWeightCommon = -10,
            RarityWeightUncommon = 0,
            RarityWeightRare = 999999,
            SeverityWeightCritical = -1,
            TemperatureAmbient = double.NaN,
            TemperatureAlarmWarning = 10,
            TemperatureAlarmCritical = 5,
            ReactorHeatAlarmWarning = -50,
            HeatDumpAmount = -5,
            MeteorBreachChancePermille = 5000,
            MeteorImpactIntervalSeconds = 0,
            RadiationShieldingFactor = 9,
            FireOxygenDrainPerSecond = double.PositiveInfinity,
        }.Normalize();

        Assert.Equal(1, config.ContentVersion);
        Assert.Equal(1, config.RulesetVersion);
        Assert.Equal(DisasterConfig.MaxActiveDisastersLimit, config.MaxActiveDisasters);
        Assert.Equal(45.0, config.MinGapBetweenDisastersSeconds);
        Assert.Equal(1, config.RarityWeightCommon);
        Assert.Equal(1, config.RarityWeightUncommon);
        Assert.Equal(DisasterConfig.MaxWeight, config.RarityWeightRare);
        Assert.Equal(1, config.SeverityWeightCritical);
        Assert.Equal(20.0, config.TemperatureAmbient);
        Assert.True(config.TemperatureAlarmWarning >= config.TemperatureAlarmCaution);
        Assert.True(config.TemperatureAlarmCritical >= config.TemperatureAlarmWarning);
        Assert.True(config.ReactorHeatAlarmCritical >= config.ReactorHeatAlarmWarning);
        Assert.Equal(1.0, config.HeatDumpAmount);
        Assert.Equal(1000, config.MeteorBreachChancePermille);
        Assert.Equal(0.25, config.MeteorImpactIntervalSeconds);
        Assert.Equal(1.0, config.RadiationShieldingFactor);
        Assert.Equal(0.05, config.FireOxygenDrainPerSecond);
        Assert.Equal(1, config.GetRarityWeight(DisasterRarity.Common));
        Assert.Equal(1, config.GetRarityWeight((DisasterRarity)99));
        Assert.Equal(500, config.GetSeverityWeight((DisasterSeverity)99));

        DisasterConfig defaults = new DisasterConfig().Normalize();
        Assert.Equal(2, defaults.MaxActiveDisasters);
        Assert.Equal(1, defaults.ContentVersion);
        Assert.Equal(1, defaults.RulesetVersion);
    }

    [Fact]
    public void Context_AndCommandFactories_NormalizeAndBuild()
    {
        DisasterContext ctx = DisasterContext.Create(7UL, -3, 5.0);
        Assert.Equal(7UL, ctx.WorldSeed);
        Assert.Equal(0, ctx.RunIndex);
        Assert.Equal(1.0, ctx.EngineLoad);
        Assert.Equal(0.0, DisasterContext.Create(7UL, 1, double.NaN).EngineLoad);

        DisasterContext normalized = new DisasterContext
        {
            WorldSeed = 1UL,
            RunIndex = -5,
            EngineLoad = double.PositiveInfinity,
        }.Normalize();
        Assert.Equal(0, normalized.RunIndex);
        Assert.Equal(0.0, normalized.EngineLoad);

        Assert.Equal(DisasterActionKind.SealCompartment, CrewCommand.Seal(ShipCompartmentKind.Hold).Action);
        Assert.Equal(DisasterActionKind.DumpHeat, CrewCommand.DumpHeat().Action);
        Assert.Equal(DisasterActionKind.ScramReactor, CrewCommand.Scram().Action);
        Assert.Equal(DisasterActionKind.RestartReactor, CrewCommand.RestartReactor().Action);
        Assert.Equal(DisasterActionKind.Extinguish, CrewCommand.Extinguish(ShipCompartmentKind.Hold).Action);
        Assert.Equal(DisasterActionKind.EmergencyOxygen, CrewCommand.EmergencyOxygen(ShipCompartmentKind.Hold).Action);
        Assert.Equal(DisasterActionKind.WeldBreach, CrewCommand.WeldBreach(ShipCompartmentKind.Hold).Action);
        Assert.Equal(DisasterActionKind.RepairCompartment, CrewCommand.Repair(ShipCompartmentKind.Hold).Action);
        Assert.Equal(DisasterActionKind.Dosimetry, CrewCommand.Dosimetry(ShipCompartmentKind.Hold).Action);
        Assert.Equal(DisasterActionKind.RestartGravity, CrewCommand.RestartGravity().Action);
    }

    [Fact]
    public void CoreDisasterSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string dir = System.IO.Path.Combine(root!, "src", "Core", "Disasters");
        string[] files = System.IO.Directory.GetFiles(dir, "*.cs");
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
        };
        foreach (string file in files)
        {
            string text = System.IO.File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static string? FindRepoRoot()
    {
        var dir = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
