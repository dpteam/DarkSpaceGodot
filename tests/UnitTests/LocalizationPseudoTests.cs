using System;
using DarkSpace.Core.Localization;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class LocalizationPseudoTests
{
    [Fact]
    public void Transform_AccentsVowelsConsonants_ExpandsAndWraps()
    {
        string result = PseudoLocalization.Transform("Start");
        Assert.Equal("[Štáárt]", result);
        Assert.Equal(result, PseudoLocalization.Transform("Start"));
        Assert.True(result.Length > "Start".Length);
        Assert.StartsWith("[", result);
        Assert.EndsWith("]", result);
    }

    [Fact]
    public void Transform_RespectsOptions()
    {
        var plain = new PseudoLocalizationOptions
        {
            AddBrackets = false,
            ExpandVowels = false,
            AccentConsonants = false,
        };
        Assert.Equal("Stár 2", PseudoLocalization.Transform("Star 2", plain));

        var consonants = new PseudoLocalizationOptions
        {
            AddBrackets = false,
            ExpandVowels = false,
            AccentConsonants = true,
        };
        Assert.Equal("Štár 2", PseudoLocalization.Transform("Star 2", consonants));

        var expanded = new PseudoLocalizationOptions
        {
            AddBrackets = true,
            ExpandVowels = true,
            AccentConsonants = false,
        };
        Assert.Equal("[Stáár 2]", PseudoLocalization.Transform("Star 2", expanded));
    }

    [Fact]
    public void Transform_PreservesPlaceholders_NewlinesAndNonAscii()
    {
        Assert.Equal("[Štáárt {0}]", PseudoLocalization.Transform("Start {0}"));
        Assert.Equal("[Šýýštéém {0} — {1}]", PseudoLocalization.Transform("System {0} — {1}"));
        Assert.Equal("[Híí {{x}} {0}]", PseudoLocalization.Transform("Hi {{x}} {0}"));
        Assert.Equal("[lííñéé 1\nlííñéé 2]", PseudoLocalization.Transform("line 1\nline 2"));
        Assert.Equal("[Начать]", PseudoLocalization.Transform("Начать"));
        Assert.Equal("[123 — 45%]", PseudoLocalization.Transform("123 — 45%"));
        Assert.Throws<ArgumentNullException>(() => PseudoLocalization.Transform(null!));
        Assert.Equal("[]", PseudoLocalization.Transform(string.Empty));
    }

    [Fact]
    public void Transform_InService_PreservesArgumentsAndIsReversibleByToggle()
    {
        var service = new LocalizationService(SampleLocalizationCatalog.Create(), GameLanguage.En);
        service.SetPseudoLocalized(true);
        Assert.Equal("[Štáárt]", service.Get("menu.start"));
        Assert.Equal("[Šýýštéém Sol — Alpha]", service.Get("system.arrived", "Sol", "Alpha"));
        Assert.Equal("[1 šhííp]", service.GetPlural("hud.ships_count", 1));
        service.SetPseudoLocalized(false);
        Assert.Equal("Start", service.Get("menu.start"));
    }

    [Fact]
    public void MissingKeys_DoNotGetPseudoTransformed()
    {
        var service = new LocalizationService(SampleLocalizationCatalog.Create(), GameLanguage.En);
        service.SetPseudoLocalized(true);
        Assert.Equal("[?missing.key]", service.Get("missing.key"));
        Assert.Equal(1, service.MissingKeys.Count);
    }
}
