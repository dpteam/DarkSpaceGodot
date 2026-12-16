using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.Exotic;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Инварианты каталога экзотических объектов, его полнота и запрещённые API модуля.</summary>
public sealed class ExoticCatalogTests
{
    [Fact]
    public void Catalog_AllDefinitionsAreValidAndUnique()
    {
        Assert.True(ExoticCatalog.Count >= 17);
        Assert.Equal(ExoticCatalog.Count, ExoticCatalog.All.Count);
        Assert.Equal(ExoticCatalog.Count, ExoticCatalog.ById.Count);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (ExoticObjectDefinition definition in ExoticCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(definition.Id));
            Assert.False(string.IsNullOrWhiteSpace(definition.Name));
            Assert.False(string.IsNullOrWhiteSpace(definition.Description));
            Assert.True(ids.Add(definition.Id), $"Дублирующийся id: {definition.Id}");
            Assert.True(Enum.IsDefined(definition.Kind));
            Assert.True(Enum.IsDefined(definition.Rarity));
            Assert.True(Enum.IsDefined(definition.Danger));
            Assert.True(definition.MassSolar > 0.0 && double.IsFinite(definition.MassSolar));
            Assert.True(definition.RadiusAu > 0.0 && double.IsFinite(definition.RadiusAu));
            Assert.True(definition.Visual.GlowScale > 0.0 && double.IsFinite(definition.Visual.GlowScale));
            Assert.InRange(definition.Visual.LensingStrength, 0.0, 1.0);
            Assert.InRange(definition.Visual.DiskTiltDegrees, 0.0, 90.0);
            Assert.True(definition.Parameters.TemperatureKelvin >= 0.0);
            Assert.True(definition.Parameters.LuminositySolar >= 0.0);
            Assert.True(definition.Parameters.AccretionRateSolarPerGameSecond >= 0.0);
            Assert.True(definition.Parameters.SpinPeriodGameSeconds >= 0.0);
            Assert.InRange(definition.Parameters.SpinPhaseAtEpoch, 0.0, 0.999999999999);
            Assert.True(definition.Parameters.BeamHalfAngleRadians >= 0.0);
            Assert.True(definition.Parameters.MagneticAxisTiltRadians >= 0.0);
            Assert.True(definition.Parameters.FlareMultiplier >= 1.0);
            Assert.True(definition.Parameters.AtmosphereTopRadiusFactor >= 1.0);
        }
    }

    [Fact]
    public void Catalog_ContainsEveryRequiredKindAndSpectrum()
    {
        var kinds = ExoticCatalog.All.Select(definition => definition.Kind).Distinct().ToList();
        Assert.Contains(ExoticObjectKind.BlackHole, kinds);
        Assert.Contains(ExoticObjectKind.Pulsar, kinds);
        Assert.Contains(ExoticObjectKind.Magnetar, kinds);
        Assert.Contains(ExoticObjectKind.QuarkStar, kinds);
        Assert.Contains(ExoticObjectKind.GasGiant, kinds);
        Assert.Contains(ExoticObjectKind.ActiveStar, kinds);

        Assert.Equal(4, ExoticCatalog.All.Count(definition => definition.Kind == ExoticObjectKind.BlackHole));
        Assert.Equal(2, ExoticCatalog.All.Count(definition => definition.Kind == ExoticObjectKind.Pulsar));
        Assert.Equal(1, ExoticCatalog.All.Count(definition => definition.Kind == ExoticObjectKind.Magnetar));
        Assert.Equal(1, ExoticCatalog.All.Count(definition => definition.Kind == ExoticObjectKind.QuarkStar));
        Assert.Equal(2, ExoticCatalog.All.Count(definition => definition.Kind == ExoticObjectKind.GasGiant));
        Assert.Equal(7, ExoticCatalog.All.Count(definition => definition.Kind == ExoticObjectKind.ActiveStar));

        string[] starIds =
        {
            ExoticCatalog.StarOId,
            ExoticCatalog.StarBId,
            ExoticCatalog.StarAId,
            ExoticCatalog.StarFId,
            ExoticCatalog.StarGId,
            ExoticCatalog.StarKId,
            ExoticCatalog.StarMId,
        };
        foreach (string id in starIds)
        {
            ExoticObjectDefinition star = ExoticCatalog.Get(id);
            Assert.Equal(ExoticObjectKind.ActiveStar, star.Kind);
            Assert.True(star.Parameters.FlareIntervalGameSeconds > 0.0);
            Assert.True(star.Parameters.FlareMultiplier > 1.0);
            Assert.True(star.Parameters.StellarWindSpeedKmPerSec > 0.0);
        }
    }

    [Fact]
    public void Catalog_LookupGetTryGetFind_BehaveDeterministically()
    {
        ExoticObjectDefinition stellar = ExoticCatalog.Get(ExoticCatalog.BlackHoleStellarId);
        Assert.Same(stellar, ExoticCatalog.All[0]);
        Assert.True(ExoticCatalog.TryGet(ExoticCatalog.PulsarCrabId, out ExoticObjectDefinition? pulsar));
        Assert.NotNull(pulsar);
        Assert.Equal(ExoticCatalog.PulsarCrabId, pulsar!.Id);
        Assert.Same(pulsar, ExoticCatalog.Find(ExoticCatalog.PulsarCrabId));
        Assert.Null(ExoticCatalog.Find("no-such-object"));
        Assert.False(ExoticCatalog.TryGet("no-such-object", out ExoticObjectDefinition? missing));
        Assert.Null(missing);
        Assert.Throws<KeyNotFoundException>(() => ExoticCatalog.Get("no-such-object"));
        Assert.Throws<ArgumentNullException>(() => ExoticCatalog.Get(null!));
        Assert.Throws<ArgumentNullException>(() => ExoticCatalog.Find(null!));
        Assert.Throws<ArgumentNullException>(() => ExoticCatalog.TryGet(null!, out _));
        Assert.Same(ExoticCatalog.All, ExoticCatalog.All);
        Assert.Equal(ExoticCatalog.Count, ExoticCatalog.All.Count);
    }

    [Fact]
    public void Catalog_BlackHoles_UseSchwarzschildRadiusFromMass()
    {
        foreach (ExoticObjectDefinition blackHole in ExoticCatalog.All.Where(definition => definition.Kind == ExoticObjectKind.BlackHole))
        {
            double expectedRadiusAu = ExoticPhysics.SchwarzschildRadiusAu(blackHole.MassSolar);
            V2TestKit.Relative(expectedRadiusAu, blackHole.RadiusAu, 1e-15, blackHole.Id);
            V2TestKit.Relative(expectedRadiusAu, ExoticPhysics.SurfaceRadiusAu(blackHole), 1e-15, blackHole.Id);
            Assert.True(ExoticPhysics.PhotonSphereRadiusAu(blackHole) > blackHole.RadiusAu);
            Assert.True(ExoticPhysics.IscoRadiusAu(blackHole) > ExoticPhysics.PhotonSphereRadiusAu(blackHole));
            Assert.True(ExoticPhysics.ShadowRadiusAu(blackHole) > ExoticPhysics.PhotonSphereRadiusAu(blackHole));
            Assert.Equal(ExoticHazardLevel.Lethal, blackHole.Danger);
            Assert.True(blackHole.Visual.LensingStrength > 0.9);
        }

        ExoticObjectDefinition dormant = ExoticCatalog.Get(ExoticCatalog.BlackHoleDormantId);
        Assert.Equal(0.0, ExoticPhysics.DiskLuminositySolar(dormant));
        Assert.Equal(0.0, ExoticPhysics.RadiationFluxAt(dormant, new Vector3D(1.0, 0.0, 0.0)));
        ExoticObjectDefinition stellar = ExoticCatalog.Get(ExoticCatalog.BlackHoleStellarId);
        Assert.True(ExoticPhysics.DiskLuminositySolar(stellar) > 0.0);
    }

    [Fact]
    public void Catalog_GasGiantsAndStars_MatchScaleModelV2()
    {
        ExoticObjectDefinition jupiter = ExoticCatalog.Get(ExoticCatalog.GasGiantJupiterId);
        V2TestKit.Close(ScaleModelV2.PlanetMassSolar(PlanetType.GasGiant), jupiter.MassSolar, 1e-18);
        V2TestKit.Close(ScaleModelV2.PlanetRadiusAu(PlanetType.GasGiant), jupiter.RadiusAu, 1e-18);
        Assert.True(jupiter.HasAtmosphere);
        Assert.Equal(0.0, jupiter.Visual.LensingStrength);

        ExoticObjectDefinition hot = ExoticCatalog.Get(ExoticCatalog.GasGiantHotId);
        Assert.True(hot.RadiusAu > jupiter.RadiusAu);
        Assert.True(hot.MassSolar > jupiter.MassSolar);
        Assert.True(hot.Parameters.TemperatureKelvin > jupiter.Parameters.TemperatureKelvin);

        (string Id, SpectralClass Class)[] expected =
        {
            (ExoticCatalog.StarOId, SpectralClass.O),
            (ExoticCatalog.StarBId, SpectralClass.B),
            (ExoticCatalog.StarAId, SpectralClass.A),
            (ExoticCatalog.StarFId, SpectralClass.F),
            (ExoticCatalog.StarGId, SpectralClass.G),
            (ExoticCatalog.StarKId, SpectralClass.K),
            (ExoticCatalog.StarMId, SpectralClass.M),
        };
        foreach ((string id, SpectralClass spectralClass) in expected)
        {
            ExoticObjectDefinition star = ExoticCatalog.Get(id);
            (double radius, double mass) = ScaleModelV2.Star(spectralClass);
            V2TestKit.Close(mass, star.MassSolar, 1e-15, id);
            V2TestKit.Close(radius, star.RadiusAu, 1e-18, id);
            Assert.Equal(ExoticObjectKind.ActiveStar, star.Kind);
            ExoticColor expectedColor = ExoticPhysics.BlackbodyColor(star.Parameters.TemperatureKelvin);
            Assert.Equal(expectedColor, star.Visual.PrimaryColor);
        }

        ExoticObjectDefinition hotStar = ExoticCatalog.Get(ExoticCatalog.StarOId);
        ExoticObjectDefinition coolStar = ExoticCatalog.Get(ExoticCatalog.StarMId);
        Assert.True(hotStar.Parameters.LuminositySolar > coolStar.Parameters.LuminositySolar);
        Assert.True(hotStar.Parameters.TemperatureKelvin > coolStar.Parameters.TemperatureKelvin);
        Assert.True(hotStar.MassSolar > coolStar.MassSolar);
    }

    [Fact]
    public void Catalog_CompactRotators_HaveConsistentSpinBeamAndMagneticFields()
    {
        foreach (ExoticObjectDefinition compact in ExoticCatalog.All.Where(definition => definition.Kind
            is ExoticObjectKind.Pulsar or ExoticObjectKind.Magnetar or ExoticObjectKind.QuarkStar))
        {
            Assert.True(compact.IsRotating);
            Assert.True(compact.IsCompactObject);
            Assert.True(compact.Parameters.BeamHalfAngleRadians > 0.0);
            Assert.True(compact.Parameters.BeamLuminosityFactor > 0.0);
            Assert.True(compact.Parameters.MagneticFieldTesla > 0.0);
            Assert.True(compact.RadiusAu < 1e-6, "Компактный остаток должен быть меньше 150 км.");
            double phase = ExoticPhysics.PulsePhase(compact, 0.0);
            Assert.InRange(phase, 0.0, 0.999999999999);
            double acceleration = ExoticPhysics.GravityMagnitudeAt(compact, new Vector3D(compact.RadiusAu, 0.0, 0.0));
            Assert.True(acceleration > 100.0 * ScaleModelV2.StandardGravity, "Поверхностная гравитация компактного остатка должна быть огромной.");
        }

        ExoticObjectDefinition magnetar = ExoticCatalog.Get(ExoticCatalog.MagnetarId);
        ExoticObjectDefinition pulsar = ExoticCatalog.Get(ExoticCatalog.PulsarCrabId);
        Assert.True(magnetar.Parameters.MagneticFieldTesla > pulsar.Parameters.MagneticFieldTesla * 100.0);
        Assert.Equal(ExoticHazardLevel.Lethal, magnetar.Danger);
        Assert.True(magnetar.Visual.LensingStrength > 0.0);
    }

    [Fact]
    public void CoreExoticSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string exoticDir = Path.Combine(root!, "src", "Core", "Exotic");
        string[] files = Directory.GetFiles(exoticDir, "*.cs");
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

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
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
