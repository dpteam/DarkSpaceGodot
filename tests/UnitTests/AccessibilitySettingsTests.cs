using System;
using DarkSpace.Core.Accessibility;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class AccessibilitySettingsTests
{
    [Fact]
    public void Defaults_MatchPhase1Contract()
    {
        var profile = new AccessibilityProfile();

        Assert.Equal(AccessibilityProfile.CurrentSchemaVersion, profile.SchemaVersion);
        Assert.Equal(1, profile.SchemaVersion);
        Assert.Equal(ColorVisionMode.None, profile.ColorVision);
        Assert.Equal(1.0f, profile.TextScale);
        Assert.True(profile.SubtitlesEnabled);
        Assert.Equal(SubtitleSize.Medium, profile.SubtitleSize);
        Assert.Equal(SubtitleBackground.Dim, profile.SubtitleBackground);
        Assert.Equal(1.0f, profile.SubtitleContrast);
        Assert.False(profile.ReduceScreenShake);
        Assert.False(profile.ReduceFlash);
        Assert.False(profile.ReduceMotion);
        Assert.Equal(PromptStyle.Hold, profile.PromptStyle);
        Assert.True(profile.AutoplayEnabled);
        Assert.True(profile.AudioCuesEnabled);
        Assert.Equal(InputSensitivityPreset.Normal, profile.InputSensitivity);

        Assert.Equal(1.0f, profile.SubtitleScale);
        Assert.Equal(AccessibilityCatalog.DimBackgroundAlpha, profile.SubtitleBackgroundAlpha);
        Assert.Equal(1.0f, profile.InputSensitivityMultiplier);
    }

    [Fact]
    public void Normalize_ClampsRangesAndFixesUnknownValues()
    {
        var profile = new AccessibilityProfile
        {
            SchemaVersion = -4,
            ColorVision = (ColorVisionMode)99,
            TextScale = 9f,
            SubtitleSize = (SubtitleSize)42,
            SubtitleBackground = (SubtitleBackground)(-3),
            SubtitleContrast = 9f,
            PromptStyle = (PromptStyle)7,
            InputSensitivity = (InputSensitivityPreset)9,
        };

        profile.Normalize();

        Assert.Equal(AccessibilityProfile.CurrentSchemaVersion, profile.SchemaVersion);
        Assert.Equal(ColorVisionMode.None, profile.ColorVision);
        Assert.Equal(AccessibilityProfile.MaxTextScale, profile.TextScale);
        Assert.Equal(SubtitleSize.Medium, profile.SubtitleSize);
        Assert.Equal(SubtitleBackground.Dim, profile.SubtitleBackground);
        Assert.Equal(AccessibilityProfile.MaxSubtitleContrast, profile.SubtitleContrast);
        Assert.Equal(PromptStyle.Hold, profile.PromptStyle);
        Assert.Equal(InputSensitivityPreset.Normal, profile.InputSensitivity);
    }

    [Fact]
    public void Normalize_ClampsLowAndReplacesNonFiniteWithDefaults()
    {
        var low = new AccessibilityProfile { TextScale = 0.1f, SubtitleContrast = 0.1f };
        low.Normalize();
        Assert.Equal(AccessibilityProfile.MinTextScale, low.TextScale);
        Assert.Equal(AccessibilityProfile.MinSubtitleContrast, low.SubtitleContrast);

        var broken = new AccessibilityProfile
        {
            TextScale = float.NaN,
            SubtitleContrast = float.PositiveInfinity,
            SchemaVersion = 77,
        };
        broken.Normalize();
        Assert.Equal(AccessibilityProfile.DefaultTextScale, broken.TextScale);
        Assert.Equal(AccessibilityProfile.DefaultSubtitleContrast, broken.SubtitleContrast);
        Assert.Equal(AccessibilityProfile.CurrentSchemaVersion, broken.SchemaVersion);

        var negativeInfinity = new AccessibilityProfile
        {
            TextScale = float.NegativeInfinity,
            SubtitleContrast = float.NaN,
        };
        negativeInfinity.Normalize();
        Assert.Equal(1.0f, negativeInfinity.TextScale);
        Assert.Equal(1.0f, negativeInfinity.SubtitleContrast);
    }

    [Fact]
    public void StepTextScale_StaysOnGridAndClampsAtBounds()
    {
        var profile = new AccessibilityProfile();
        for (int i = 0; i < 10; i++)
        {
            profile.StepTextScale(1);
        }

        Assert.Equal(1.5f, profile.TextScale, 3);

        for (int i = 0; i < 40; i++)
        {
            profile.StepTextScale(1);
        }

        Assert.Equal(AccessibilityProfile.MaxTextScale, profile.TextScale, 3);

        for (int i = 0; i < 40; i++)
        {
            profile.StepTextScale(-1);
        }

        Assert.Equal(AccessibilityProfile.MinTextScale, profile.TextScale, 3);

        profile.StepTextScale(0);
        Assert.Equal(AccessibilityProfile.MinTextScale, profile.TextScale, 3);

        var single = new AccessibilityProfile();
        single.StepTextScale(1);
        Assert.Equal(1.05f, single.TextScale, 3);
        single.StepTextScale(-1);
        Assert.Equal(1.0f, single.TextScale, 3);

        var broken = new AccessibilityProfile { TextScale = float.NaN };
        broken.StepTextScale(1);
        Assert.Equal(1.05f, broken.TextScale, 3);
    }

    [Fact]
    public void StepSubtitleContrast_StaysOnGridAndClampsAtBounds()
    {
        var profile = new AccessibilityProfile();
        profile.StepSubtitleContrast(1);
        Assert.Equal(1.1f, profile.SubtitleContrast, 3);
        profile.StepSubtitleContrast(-1);
        Assert.Equal(1.0f, profile.SubtitleContrast, 3);
        profile.StepSubtitleContrast(-1);
        Assert.Equal(AccessibilityProfile.MinSubtitleContrast, profile.SubtitleContrast, 3);

        for (int i = 0; i < 20; i++)
        {
            profile.StepSubtitleContrast(1);
        }

        Assert.Equal(AccessibilityProfile.MaxSubtitleContrast, profile.SubtitleContrast, 3);
    }

    [Fact]
    public void CloneAndResetToDefaults_AreIndependentAndComplete()
    {
        var profile = new AccessibilityProfile
        {
            ColorVision = ColorVisionMode.Tritanopia,
            TextScale = 1.3f,
            SubtitlesEnabled = false,
            SubtitleSize = SubtitleSize.Large,
            SubtitleBackground = SubtitleBackground.Solid,
            SubtitleContrast = 1.7f,
            ReduceScreenShake = true,
            ReduceFlash = true,
            ReduceMotion = true,
            PromptStyle = PromptStyle.Toggle,
            AutoplayEnabled = false,
            AudioCuesEnabled = false,
            InputSensitivity = InputSensitivityPreset.High,
        };

        AccessibilityProfile copy = profile.Clone();
        Assert.Equal(profile.ToJson(), copy.ToJson());

        copy.TextScale = 0.9f;
        Assert.Equal(1.3f, profile.TextScale);

        profile.ResetToDefaults();
        Assert.Equal(new AccessibilityProfile().ToJson(), profile.ToJson());
        Assert.Equal(ColorVisionMode.None, profile.ColorVision);
        Assert.Equal(PromptStyle.Hold, profile.PromptStyle);
        Assert.True(profile.AutoplayEnabled);
    }

    [Fact]
    public void JsonRoundTrip_PreservesEveryFieldAndUsesSchemaOneCamelCase()
    {
        var profile = new AccessibilityProfile
        {
            ColorVision = ColorVisionMode.Protanopia,
            TextScale = 1.35f,
            SubtitlesEnabled = false,
            SubtitleSize = SubtitleSize.Large,
            SubtitleBackground = SubtitleBackground.Solid,
            SubtitleContrast = 1.6f,
            ReduceScreenShake = true,
            ReduceFlash = true,
            ReduceMotion = true,
            PromptStyle = PromptStyle.Toggle,
            AutoplayEnabled = false,
            AudioCuesEnabled = false,
            InputSensitivity = InputSensitivityPreset.High,
        };

        string json = profile.ToJson();
        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"colorVision\": \"protanopia\"", json, StringComparison.Ordinal);
        Assert.Contains("\"textScale\": 1.35", json, StringComparison.Ordinal);
        Assert.Contains("\"promptStyle\": \"toggle\"", json, StringComparison.Ordinal);
        Assert.Contains("\"inputSensitivity\": \"high\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("subtitleScale", json, StringComparison.Ordinal);
        Assert.DoesNotContain("subtitleBackgroundAlpha", json, StringComparison.Ordinal);

        Assert.True(AccessibilityProfile.TryFromJson(json, out AccessibilityProfile parsed));
        Assert.Equal(profile.SchemaVersion, parsed.SchemaVersion);
        Assert.Equal(profile.ColorVision, parsed.ColorVision);
        Assert.Equal(profile.TextScale, parsed.TextScale);
        Assert.Equal(profile.SubtitlesEnabled, parsed.SubtitlesEnabled);
        Assert.Equal(profile.SubtitleSize, parsed.SubtitleSize);
        Assert.Equal(profile.SubtitleBackground, parsed.SubtitleBackground);
        Assert.Equal(profile.SubtitleContrast, parsed.SubtitleContrast);
        Assert.Equal(profile.ReduceScreenShake, parsed.ReduceScreenShake);
        Assert.Equal(profile.ReduceFlash, parsed.ReduceFlash);
        Assert.Equal(profile.ReduceMotion, parsed.ReduceMotion);
        Assert.Equal(profile.PromptStyle, parsed.PromptStyle);
        Assert.Equal(profile.AutoplayEnabled, parsed.AutoplayEnabled);
        Assert.Equal(profile.AudioCuesEnabled, parsed.AudioCuesEnabled);
        Assert.Equal(profile.InputSensitivity, parsed.InputSensitivity);
        Assert.Equal(json, parsed.ToJson());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("{")]
    [InlineData("{\"textScale\":")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("42")]
    [InlineData("\"text\"")]
    [InlineData("{\"textScale\":\"oops\"}")]
    [InlineData("{\"schemaVersion\":\"abc\"}")]
    [InlineData("{\"colorVision\":\"tetrachromacy\"}")]
    public void TryFromJson_CorruptedInput_ReturnsFalseAndDefaults(string? json)
    {
        Assert.False(AccessibilityProfile.TryFromJson(json, out AccessibilityProfile profile));
        Assert.Equal(new AccessibilityProfile().ToJson(), profile.ToJson());
    }

    [Fact]
    public void TryFromJson_EmptyObjectAndComments_TreatedAsDefaultsOrValid()
    {
        Assert.True(AccessibilityProfile.TryFromJson("{}", out AccessibilityProfile empty));
        Assert.Equal(AccessibilityProfile.CurrentSchemaVersion, empty.SchemaVersion);
        Assert.Equal(new AccessibilityProfile().ToJson(), empty.ToJson());

        const string withComments = "{ // comment\n  \"textScale\": 1.25, /* block */\n}";
        Assert.True(AccessibilityProfile.TryFromJson(withComments, out AccessibilityProfile commented));
        Assert.Equal(1.25f, commented.TextScale);
    }

    [Fact]
    public void TryFromJson_ClampsOutOfRangeNumbersAndUnknownEnums()
    {
        const string json = """
            {
              "schemaVersion": 1,
              "colorVision": 99,
              "textScale": 99,
              "subtitleSize": 42,
              "subtitleBackground": -1,
              "subtitleContrast": 99,
              "promptStyle": 7,
              "inputSensitivity": 9
            }
            """;

        Assert.True(AccessibilityProfile.TryFromJson(json, out AccessibilityProfile profile));
        Assert.Equal(ColorVisionMode.None, profile.ColorVision);
        Assert.Equal(AccessibilityProfile.MaxTextScale, profile.TextScale);
        Assert.Equal(SubtitleSize.Medium, profile.SubtitleSize);
        Assert.Equal(SubtitleBackground.Dim, profile.SubtitleBackground);
        Assert.Equal(AccessibilityProfile.MaxSubtitleContrast, profile.SubtitleContrast);
        Assert.Equal(PromptStyle.Hold, profile.PromptStyle);
        Assert.Equal(InputSensitivityPreset.Normal, profile.InputSensitivity);

        const string low = "{\"textScale\": -5, \"subtitleContrast\": -5}";
        Assert.True(AccessibilityProfile.TryFromJson(low, out AccessibilityProfile lowProfile));
        Assert.Equal(AccessibilityProfile.MinTextScale, lowProfile.TextScale);
        Assert.Equal(AccessibilityProfile.MinSubtitleContrast, lowProfile.SubtitleContrast);
    }

    [Fact]
    public void TryFromJson_ReadsNumbersFromStringsAndAllowsFutureSchema()
    {
        const string json = "{\"schemaVersion\": 7, \"textScale\": \"1.25\", \"subtitleContrast\": \"1.5\"}";
        Assert.True(AccessibilityProfile.TryFromJson(json, out AccessibilityProfile profile));
        Assert.Equal(1.25f, profile.TextScale);
        Assert.Equal(1.5f, profile.SubtitleContrast);
        Assert.Equal(AccessibilityProfile.CurrentSchemaVersion, profile.SchemaVersion);
    }

    [Fact]
    public void TryFromJson_LegacySchemaZero_MigratesFlatFields()
    {
        const string legacy = """
            {
              "colorBlindMode": "deuteranopia",
              "textSize": 125,
              "screenShake": false,
              "screenFlash": false,
              "motion": false,
              "subtitles": false,
              "holdPrompts": false,
              "autoplay": false,
              "audioCues": false,
              "sensitivity": "high"
            }
            """;

        Assert.True(AccessibilityProfile.TryFromJson(legacy, out AccessibilityProfile profile));
        Assert.Equal(AccessibilityProfile.CurrentSchemaVersion, profile.SchemaVersion);
        Assert.Equal(ColorVisionMode.Deuteranopia, profile.ColorVision);
        Assert.Equal(1.25f, profile.TextScale);
        Assert.False(profile.SubtitlesEnabled);
        Assert.True(profile.ReduceScreenShake);
        Assert.True(profile.ReduceFlash);
        Assert.True(profile.ReduceMotion);
        Assert.Equal(PromptStyle.Toggle, profile.PromptStyle);
        Assert.False(profile.AutoplayEnabled);
        Assert.False(profile.AudioCuesEnabled);
        Assert.Equal(InputSensitivityPreset.High, profile.InputSensitivity);

        Assert.Contains("\"schemaVersion\": 1", profile.ToJson(), StringComparison.Ordinal);
        Assert.DoesNotContain("screenShake", profile.ToJson(), StringComparison.Ordinal);
    }

    [Fact]
    public void TryFromJson_LegacyEnabledFlags_MapToInverseReduceToggles()
    {
        const string legacy = """
            {
              "schemaVersion": 0,
              "colorBlindMode": "tritanopia",
              "textSize": "110",
              "screenShake": true,
              "screenFlash": true,
              "motion": true,
              "holdPrompts": true,
              "autoplay": true,
              "audioCues": true,
              "sensitivity": 0
            }
            """;

        Assert.True(AccessibilityProfile.TryFromJson(legacy, out AccessibilityProfile profile));
        Assert.Equal(ColorVisionMode.Tritanopia, profile.ColorVision);
        Assert.Equal(1.1f, profile.TextScale, 3);
        Assert.False(profile.ReduceScreenShake);
        Assert.False(profile.ReduceFlash);
        Assert.False(profile.ReduceMotion);
        Assert.Equal(PromptStyle.Hold, profile.PromptStyle);
        Assert.True(profile.AutoplayEnabled);
        Assert.True(profile.AudioCuesEnabled);
        Assert.Equal(InputSensitivityPreset.Low, profile.InputSensitivity);
    }

    [Fact]
    public void TryFromJson_LegacyAliasesAndEnumNumbers_AreAcceptedAndClamped()
    {
        Assert.True(AccessibilityProfile.TryFromJson(
            "{\"colorblindMode\": 4, \"textSize\": 500}",
            out AccessibilityProfile highContrast));
        Assert.Equal(ColorVisionMode.HighContrast, highContrast.ColorVision);
        Assert.Equal(AccessibilityProfile.MaxTextScale, highContrast.TextScale);

        Assert.True(AccessibilityProfile.TryFromJson(
            "{\"colorBlindMode\": \"high_contrast\", \"textSize\": 10, \"sensitivity\": \"fast\"}",
            out AccessibilityProfile clamped));
        Assert.Equal(ColorVisionMode.HighContrast, clamped.ColorVision);
        Assert.Equal(AccessibilityProfile.MinTextScale, clamped.TextScale);
        Assert.Equal(InputSensitivityPreset.High, clamped.InputSensitivity);

        Assert.True(AccessibilityProfile.TryFromJson(
            "{\"colorBlindMode\": \"protan\", \"sensitivity\": 2}",
            out AccessibilityProfile shortNames));
        Assert.Equal(ColorVisionMode.Protanopia, shortNames.ColorVision);
        Assert.Equal(InputSensitivityPreset.High, shortNames.InputSensitivity);

        Assert.True(AccessibilityProfile.TryFromJson(
            "{\"colorBlindMode\": \"bogus\", \"textSize\": \"bogus\", \"sensitivity\": \"bogus\"}",
            out AccessibilityProfile ignored));
        Assert.Equal(ColorVisionMode.None, ignored.ColorVision);
        Assert.Equal(AccessibilityProfile.DefaultTextScale, ignored.TextScale);
        Assert.Equal(InputSensitivityPreset.Normal, ignored.InputSensitivity);
    }

    [Fact]
    public void TryFromJson_NewFieldsTakePrecedenceOverLegacyDuplicates()
    {
        const string json = """
            {
              "colorBlindMode": "protanopia",
              "colorVision": "tritanopia",
              "textSize": 90,
              "textScale": 1.2,
              "screenShake": false,
              "reduceScreenShake": false,
              "motion": false,
              "reduceMotion": false,
              "subtitles": false,
              "subtitlesEnabled": true,
              "holdPrompts": false,
              "promptStyle": "toggle",
              "sensitivity": "low",
              "inputSensitivity": "normal"
            }
            """;

        Assert.True(AccessibilityProfile.TryFromJson(json, out AccessibilityProfile profile));
        Assert.Equal(ColorVisionMode.Tritanopia, profile.ColorVision);
        Assert.Equal(1.2f, profile.TextScale);
        Assert.False(profile.ReduceScreenShake);
        Assert.False(profile.ReduceMotion);
        Assert.True(profile.SubtitlesEnabled);
        Assert.Equal(PromptStyle.Toggle, profile.PromptStyle);
        Assert.Equal(InputSensitivityPreset.Normal, profile.InputSensitivity);
    }

    [Fact]
    public void TryFromJson_SchemaOneIgnoresLegacyAliases()
    {
        Assert.True(AccessibilityProfile.TryFromJson(
            "{\"schemaVersion\": 1, \"textSize\": 130, \"screenShake\": false}",
            out AccessibilityProfile profile));
        Assert.Equal(AccessibilityProfile.DefaultTextScale, profile.TextScale);
        Assert.False(profile.ReduceScreenShake);
    }

    [Theory]
    [InlineData(ColorVisionMode.None, "Обычная палитра")]
    [InlineData(ColorVisionMode.Protanopia, "Протанопия")]
    [InlineData(ColorVisionMode.Deuteranopia, "Дейтеранопия")]
    [InlineData(ColorVisionMode.Tritanopia, "Тританопия")]
    [InlineData(ColorVisionMode.HighContrast, "Высокий контраст")]
    public void Catalog_ColorVisionTitles_MatchModes(ColorVisionMode mode, string expected)
    {
        Assert.Equal(expected, AccessibilityCatalog.ColorVisionTitle(mode));
        Assert.Contains(mode, AccessibilityCatalog.ColorVisionModes);
    }

    [Fact]
    public void Catalog_ListsAreStableUniqueAndCoverAllDefinedValues()
    {
        Assert.Equal(5, AccessibilityCatalog.ColorVisionModes.Count);
        Assert.Equal(3, AccessibilityCatalog.SubtitleSizes.Count);
        Assert.Equal(3, AccessibilityCatalog.SubtitleBackgrounds.Count);
        Assert.Equal(2, AccessibilityCatalog.PromptStyles.Count);
        Assert.Equal(3, AccessibilityCatalog.InputSensitivityPresets.Count);

        foreach (ColorVisionMode mode in Enum.GetValues<ColorVisionMode>())
        {
            Assert.Contains(mode, AccessibilityCatalog.ColorVisionModes);
        }

        foreach (SubtitleSize size in Enum.GetValues<SubtitleSize>())
        {
            Assert.Contains(size, AccessibilityCatalog.SubtitleSizes);
        }

        foreach (SubtitleBackground background in Enum.GetValues<SubtitleBackground>())
        {
            Assert.Contains(background, AccessibilityCatalog.SubtitleBackgrounds);
        }

        foreach (PromptStyle style in Enum.GetValues<PromptStyle>())
        {
            Assert.Contains(style, AccessibilityCatalog.PromptStyles);
        }

        foreach (InputSensitivityPreset preset in Enum.GetValues<InputSensitivityPreset>())
        {
            Assert.Contains(preset, AccessibilityCatalog.InputSensitivityPresets);
        }

        Assert.Equal("Обычная палитра", AccessibilityCatalog.ColorVisionTitle((ColorVisionMode)99));
        Assert.Equal("Средний", AccessibilityCatalog.SubtitleSizeTitle((SubtitleSize)99));
        Assert.Equal("Тёмная подложка", AccessibilityCatalog.SubtitleBackgroundTitle((SubtitleBackground)99));
        Assert.Equal("Удержание", AccessibilityCatalog.PromptStyleTitle((PromptStyle)99));
        Assert.Equal("Обычная", AccessibilityCatalog.InputSensitivityTitle((InputSensitivityPreset)99));

        Assert.Equal(
            AccessibilityCatalog.SmallSubtitleScale,
            AccessibilityCatalog.SubtitleSizeScale(SubtitleSize.Small));
        Assert.Equal(
            AccessibilityCatalog.LargeSubtitleScale,
            AccessibilityCatalog.SubtitleSizeScale(SubtitleSize.Large));
        Assert.Equal(
            AccessibilityCatalog.NoBackgroundAlpha,
            AccessibilityCatalog.SubtitleBackgroundAlpha(SubtitleBackground.None));
        Assert.Equal(
            AccessibilityCatalog.SolidBackgroundAlpha,
            AccessibilityCatalog.SubtitleBackgroundAlpha(SubtitleBackground.Solid));
        Assert.Equal(
            AccessibilityCatalog.LowSensitivityMultiplier,
            AccessibilityCatalog.InputSensitivityMultiplier(InputSensitivityPreset.Low));
        Assert.Equal(
            AccessibilityCatalog.HighSensitivityMultiplier,
            AccessibilityCatalog.InputSensitivityMultiplier(InputSensitivityPreset.High));
    }

    [Fact]
    public void Catalog_CycleWrapsBothDirectionsAndHandlesEdgeCases()
    {
        Assert.Equal(
            ColorVisionMode.Deuteranopia,
            AccessibilityCatalog.Cycle(AccessibilityCatalog.ColorVisionModes, ColorVisionMode.Protanopia, 1));
        Assert.Equal(
            ColorVisionMode.None,
            AccessibilityCatalog.Cycle(AccessibilityCatalog.ColorVisionModes, ColorVisionMode.HighContrast, 1));
        Assert.Equal(
            ColorVisionMode.HighContrast,
            AccessibilityCatalog.Cycle(AccessibilityCatalog.ColorVisionModes, ColorVisionMode.None, -1));
        Assert.Equal(
            ColorVisionMode.None,
            AccessibilityCatalog.Cycle(AccessibilityCatalog.ColorVisionModes, ColorVisionMode.Protanopia, -1));
        Assert.Equal(
            ColorVisionMode.Protanopia,
            AccessibilityCatalog.Cycle(AccessibilityCatalog.ColorVisionModes, ColorVisionMode.Protanopia, 0));
        Assert.Equal(
            ColorVisionMode.None,
            AccessibilityCatalog.Cycle(AccessibilityCatalog.ColorVisionModes, (ColorVisionMode)99, 1));

        Assert.Equal(
            PromptStyle.Toggle,
            AccessibilityCatalog.Cycle(AccessibilityCatalog.PromptStyles, PromptStyle.Hold, 1));
        Assert.Equal(
            PromptStyle.Hold,
            AccessibilityCatalog.Cycle(AccessibilityCatalog.PromptStyles, PromptStyle.Toggle, 1));
        Assert.Equal(
            InputSensitivityPreset.Low,
            AccessibilityCatalog.Cycle(AccessibilityCatalog.InputSensitivityPresets, InputSensitivityPreset.High, 1));
    }
}
