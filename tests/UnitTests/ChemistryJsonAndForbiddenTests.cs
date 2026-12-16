using System;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Chemistry;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class ChemistryJsonAndForbiddenTests
{
    [Fact]
    public void ChemicalState_RoundTripPreservesCellsMaterialsPhasesAndEnvironment()
    {
        ChemicalState state = ChemicalState.Create(2, 2, 320.0, 50.0);
        state.SetCellEnvironment(0, 0, 320.0, 50.0, 0.5, 0.25);
        Assert.True(ChemicalSimulation.AddSubstance(state, 0, 0, "H2O", 1.5));
        Assert.True(ChemicalSimulation.AddSubstance(state, 0, 0, "O2", 0.25));
        state.SetCellEnvironment(1, 1, 400.0, 100.0, 0.0, 0.0);
        Assert.True(ChemicalSimulation.AddSubstance(state, 1, 1, "TNT", 2.0));

        string json = ChemistryJson.StateToJson(state);
        Assert.Contains("\"schemaVersion\":1", json, StringComparison.Ordinal);
        Assert.Contains("\"substanceId\":\"H2O\"", json, StringComparison.Ordinal);
        Assert.Contains("\"temperatureK\":320", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"SchemaVersion\"", json, StringComparison.Ordinal);

        ChemicalState restored = ChemistryJson.StateFromJson(json);
        Assert.Equal(2, restored.Width);
        Assert.Equal(2, restored.Height);
        Assert.Equal(320.0, restored.CellAt(0, 0).TemperatureK, 9);
        Assert.Equal(50.0, restored.CellAt(0, 0).VolumeLiters, 9);
        Assert.Equal(0.5, restored.CellAt(0, 0).LightLevel01, 9);
        Assert.Equal(0.25, restored.CellAt(0, 0).RadiationLevelSvPerHour, 9);
        Assert.Equal(1.5, restored.TotalAmountMol("H2O"), 9);
        Assert.Equal(0.25, restored.TotalAmountMol("O2"), 9);
        Assert.Equal(2.0, restored.TotalAmountMol("TNT"), 9);
        Assert.Equal(MaterialPhase.Liquid, restored.CellAt(0, 0).Contents.Find(c => c.SubstanceId == "H2O")!.Phase);
        Assert.Equal(MaterialPhase.Gas, restored.CellAt(0, 0).Contents.Find(c => c.SubstanceId == "O2")!.Phase);

        string json2 = ChemistryJson.StateToJson(restored);
        ChemicalState restored2 = ChemistryJson.StateFromJson(json2);
        string json3 = ChemistryJson.StateToJson(restored2);
        Assert.Equal(json, json2);
        Assert.Equal(json2, json3);
        Assert.True(ChemistryJson.TryStateFromJson(json, out ChemicalState? maybe));
        Assert.NotNull(maybe);
    }

    [Fact]
    public void ChemicalState_JsonIsCultureInvariant()
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUi = CultureInfo.CurrentUICulture;
        try
        {
            ChemicalState state = ChemicalState.Create(1, 1, 298.15, 24.465);
            ChemicalSimulation.AddSubstance(state, 0, 0, "H2O", 1.25);
            string baseline = null!;
            foreach (string cultureName in new[] { "en-US", "ru-RU", "de-DE", "fr-FR" })
            {
                CultureInfo culture = new(cultureName);
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;
                string json = ChemistryJson.StateToJson(state);
                if (baseline is null)
                {
                    baseline = json;
                }
                else
                {
                    Assert.Equal(baseline, json);
                }

                Assert.Contains("298.15", json, StringComparison.Ordinal);
                Assert.Contains("1.25", json, StringComparison.Ordinal);
                ChemicalState parsed = ChemistryJson.StateFromJson(json);
                Assert.Equal(1.25, parsed.TotalAmountMol("H2O"), 9);
            }

            var exposure = new RadiationExposureState
            {
                AccumulatedDoseSv = 1.25,
                ContaminationBq = 12345.5,
                LastDoseRateSvPerHour = 0.000125,
            };
            string expBaseline = null!;
            foreach (string cultureName in new[] { "en-US", "ru-RU", "de-DE" })
            {
                CultureInfo culture = new(cultureName);
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;
                string json = ChemistryJson.ExposureToJson(exposure);
                if (expBaseline is null)
                {
                    expBaseline = json;
                }
                else
                {
                    Assert.Equal(expBaseline, json);
                }

                Assert.Contains("1.25", json, StringComparison.Ordinal);
                Assert.Contains("0.000125", json, StringComparison.Ordinal);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUi;
        }
    }

    [Fact]
    public void ChemicalState_JsonRejectsBrokenData()
    {
        Assert.Throws<ArgumentNullException>(() => ChemistryJson.StateFromJson(null!));
        Assert.Throws<InvalidDataException>(() => ChemistryJson.StateFromJson(""));
        Assert.Throws<InvalidDataException>(() => ChemistryJson.StateFromJson("   "));
        Assert.Throws<InvalidDataException>(() => ChemistryJson.StateFromJson("{"));
        Assert.Throws<InvalidDataException>(() => ChemistryJson.StateFromJson("null"));
        Assert.Throws<InvalidDataException>(() => ChemistryJson.StateFromJson("[]"));
        Assert.False(ChemistryJson.TryStateFromJson(null, out _));
        Assert.False(ChemistryJson.TryStateFromJson("{", out _));

        const string valid = """
            {"schemaVersion":1,"width":1,"height":1,"cells":[{"temperatureK":298.15,"volumeLiters":24.465,"lightLevel01":0,"radiationLevelSvPerHour":0,"contents":[{"substanceId":"H2O","amountMol":1,"phase":1,"temperatureK":298.15}]}]}
            """;
        ChemicalState parsed = ChemistryJson.StateFromJson(valid);
        Assert.Equal(1.0, parsed.TotalAmountMol("H2O"), 9);

        string[] broken =
        {
            valid.Replace("\"schemaVersion\":1", "\"schemaVersion\":2", StringComparison.Ordinal),
            valid.Replace("\"width\":1", "\"width\":0", StringComparison.Ordinal),
            valid.Replace("\"width\":1", "\"width\":17", StringComparison.Ordinal),
            valid.Replace("\"height\":1", "\"height\":33", StringComparison.Ordinal),
            valid.Replace("\"cells\":[{\"temperatureK\":298.15", "\"cells\":[{\"temperatureK\":0", StringComparison.Ordinal),
            valid.Replace("\"temperatureK\":298.15", "\"temperatureK\":99999", StringComparison.Ordinal),
            valid.Replace("\"volumeLiters\":24.465", "\"volumeLiters\":0", StringComparison.Ordinal),
            valid.Replace("\"lightLevel01\":0", "\"lightLevel01\":1.5", StringComparison.Ordinal),
            valid.Replace("\"radiationLevelSvPerHour\":0", "\"radiationLevelSvPerHour\":-1", StringComparison.Ordinal),
            valid.Replace("\"substanceId\":\"H2O\"", "\"substanceId\":\"Unobtainium\"", StringComparison.Ordinal),
            valid.Replace("\"amountMol\":1", "\"amountMol\":0", StringComparison.Ordinal),
            valid.Replace("\"amountMol\":1", "\"amountMol\":-2", StringComparison.Ordinal),
            valid.Replace("\"phase\":1", "\"phase\":99", StringComparison.Ordinal),
            valid.Replace("\"amountMol\":1,\"phase\":1,\"temperatureK\":298.15", "\"amountMol\":1,\"phase\":1,\"temperatureK\":300", StringComparison.Ordinal),
            valid.Replace("\"temperatureK\":298.15,\"volumeLiters\"", "\"temperatureK\":\"NaN\",\"volumeLiters\"", StringComparison.Ordinal),
            """{"schemaVersion":1,"width":1,"height":1,"cells":[]}""",
            """{"schemaVersion":1,"width":1,"height":1,"cells":[null]}""",
            """{"schemaVersion":1,"width":1,"height":1,"cells":[{"temperatureK":298.15,"volumeLiters":24.465,"lightLevel01":0,"radiationLevelSvPerHour":0,"contents":null}]}""",
            """{"schemaVersion":1,"width":1,"height":1,"cells":[{"temperatureK":298.15,"volumeLiters":24.465,"lightLevel01":0,"radiationLevelSvPerHour":0,"contents":[{"substanceId":"H2O","amountMol":1,"phase":1,"temperatureK":298.15},{"substanceId":"H2O","amountMol":2,"phase":1,"temperatureK":298.15}]}]}""",
            """{"schemaVersion":1,"width":1,"height":1,"cells":[{"temperatureK":298.15,"volumeLiters":24.465,"lightLevel01":0,"radiationLevelSvPerHour":0,"contents":[null]}]}""",
            """{"schemaVersion":1,"width":1,"height":1,"cells":[{"temperatureK":298.15,"volumeLiters":24.465,"lightLevel01":0,"radiationLevelSvPerHour":0,"contents":[{"substanceId":"","amountMol":1,"phase":1,"temperatureK":298.15}]}]}""",
        };

        foreach (string json in broken)
        {
            Assert.Throws<InvalidDataException>(() => ChemistryJson.StateFromJson(json));
            Assert.False(ChemistryJson.TryStateFromJson(json, out _));
        }
    }

    [Fact]
    public void ExposureAndSource_JsonRoundTripAndValidation()
    {
        var exposure = new RadiationExposureState
        {
            AccumulatedDoseSv = 2.5,
            ContaminationBq = 75000.0,
            LastDoseRateSvPerHour = 0.0015,
        };
        string expJson = ChemistryJson.ExposureToJson(exposure);
        Assert.Contains("\"schemaVersion\":1", expJson, StringComparison.Ordinal);
        RadiationExposureState restored = ChemistryJson.ExposureFromJson(expJson);
        Assert.Equal(2.5, restored.AccumulatedDoseSv, 9);
        Assert.Equal(75000.0, restored.ContaminationBq, 9);
        Assert.Equal(0.0015, restored.LastDoseRateSvPerHour, 12);
        Assert.Equal(expJson, ChemistryJson.ExposureToJson(restored));
        Assert.True(ChemistryJson.TryExposureFromJson(expJson, out RadiationExposureState? maybe));
        Assert.NotNull(maybe);

        exposure.AccumulatedDoseSv = double.NaN;
        exposure.ContaminationBq = -5.0;
        exposure.LastDoseRateSvPerHour = double.PositiveInfinity;
        string clampedJson = ChemistryJson.ExposureToJson(exposure);
        RadiationExposureState clamped = ChemistryJson.ExposureFromJson(clampedJson);
        Assert.Equal(0.0, clamped.AccumulatedDoseSv);
        Assert.Equal(0.0, clamped.ContaminationBq);
        Assert.Equal(0.0, clamped.LastDoseRateSvPerHour);

        Assert.Throws<ArgumentNullException>(() => ChemistryJson.ExposureFromJson(null!));
        Assert.Throws<InvalidDataException>(() => ChemistryJson.ExposureFromJson(""));
        Assert.Throws<InvalidDataException>(() => ChemistryJson.ExposureFromJson("null"));
        Assert.Throws<InvalidDataException>(() => ChemistryJson.ExposureFromJson("{"));
        Assert.False(ChemistryJson.TryExposureFromJson("{}", out _));
        Assert.Throws<InvalidDataException>(() => ChemistryJson.ExposureFromJson(expJson.Replace("\"schemaVersion\":1", "\"schemaVersion\":9", StringComparison.Ordinal)));
        string[] brokenExposure =
        {
            """{"schemaVersion":1,"accumulatedDoseSv":-1,"contaminationBq":0,"lastDoseRateSvPerHour":0}""",
            """{"schemaVersion":1,"accumulatedDoseSv":100000,"contaminationBq":0,"lastDoseRateSvPerHour":0}""",
            """{"schemaVersion":1,"accumulatedDoseSv":1,"contaminationBq":-1,"lastDoseRateSvPerHour":0}""",
            """{"schemaVersion":1,"accumulatedDoseSv":1,"contaminationBq":0,"lastDoseRateSvPerHour":-1}""",
            """{"schemaVersion":1,"accumulatedDoseSv":"NaN","contaminationBq":0,"lastDoseRateSvPerHour":0}""",
        };
        foreach (string json in brokenExposure)
        {
            Assert.Throws<InvalidDataException>(() => ChemistryJson.ExposureFromJson(json));
            Assert.False(ChemistryJson.TryExposureFromJson(json, out _));
        }

        RadiationSource co60 = RadiationSource.FromIsotope("Co-60", 1.0e9, "co-60-1", "crate-7");
        string sourceJson = ChemistryJson.SourceToJson(co60);
        Assert.Contains("\"schemaVersion\":1", sourceJson, StringComparison.Ordinal);
        RadiationSource restoredSource = ChemistryJson.SourceFromJson(sourceJson);
        Assert.Equal(co60.Id, restoredSource.Id);
        Assert.Equal(co60.Kind, restoredSource.Kind);
        Assert.Equal(co60.ActivityBq, restoredSource.ActivityBq, 6);
        Assert.Equal(co60.DoseRateAtOneMeterSvPerHour, restoredSource.DoseRateAtOneMeterSvPerHour, 12);
        Assert.Equal(co60.IsotopeOrMaterialId, restoredSource.IsotopeOrMaterialId);
        Assert.Equal(co60.ObjectId, restoredSource.ObjectId);
        Assert.Equal(co60.HalfLifeSeconds, restoredSource.HalfLifeSeconds, 3);
        Assert.Equal(sourceJson, ChemistryJson.SourceToJson(restoredSource));
        Assert.True(ChemistryJson.TrySourceFromJson(sourceJson, out RadiationSource? maybeSource));
        Assert.NotNull(maybeSource);

        RadiationSource material = RadiationSource.FromMaterial("ore", 5000.0, RadiationKind.Beta, 0.0002, "ore-1");
        string materialJson = ChemistryJson.SourceToJson(material);
        Assert.Contains("\"halfLifeSeconds\":null", materialJson, StringComparison.Ordinal);
        RadiationSource restoredMaterial = ChemistryJson.SourceFromJson(materialJson);
        Assert.True(double.IsPositiveInfinity(restoredMaterial.HalfLifeSeconds));
        Assert.Equal(RadiationKind.Beta, restoredMaterial.Kind);

        Assert.Throws<ArgumentNullException>(() => ChemistryJson.SourceFromJson(null!));
        Assert.Throws<InvalidDataException>(() => ChemistryJson.SourceFromJson(""));
        Assert.Throws<InvalidDataException>(() => ChemistryJson.SourceFromJson("null"));
        Assert.Throws<InvalidDataException>(() => ChemistryJson.SourceFromJson("{"));
        Assert.False(ChemistryJson.TrySourceFromJson("{}", out _));
        string[] brokenSources =
        {
            SetJsonProperty(sourceJson, "schemaVersion", "2"),
            SetJsonProperty(sourceJson, "id", "\"\""),
            SetJsonProperty(sourceJson, "kind", "999"),
            SetJsonProperty(sourceJson, "activityBq", "-1"),
            SetJsonProperty(sourceJson, "doseRateAtOneMeterSvPerHour", "-1"),
            SetJsonProperty(sourceJson, "halfLifeSeconds", "-10"),
            """{"schemaVersion":1,"id":"x","kind":4,"activityBq":"NaN","doseRateAtOneMeterSvPerHour":0}""",
        };
        foreach (string json in brokenSources)
        {
            Assert.Throws<InvalidDataException>(() => ChemistryJson.SourceFromJson(json));
            Assert.False(ChemistryJson.TrySourceFromJson(json, out _));
        }
    }

    [Fact]
    public void CoreChemistrySources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string chemistryDir = Path.Combine(root!, "src", "Core", "Chemistry");
        string[] files = Directory.GetFiles(chemistryDir, "*.cs");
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

        return json.Substring(0, valueStart) + rawValue + json.Substring(end);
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
