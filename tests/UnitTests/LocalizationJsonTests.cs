using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Localization;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class LocalizationJsonTests
{
    [Fact]
    public void SerializeThenParse_SampleCatalog_RoundtripsLosslessly()
    {
        LocalizationCatalog original = SampleLocalizationCatalog.Create();
        string json = LocalizationJson.Serialize(original);
        Assert.Contains("\"schemaVersion\": 1", json);
        Assert.Contains("\"entries\"", json);
        Assert.Contains("Начать", json);
        Assert.Contains("Pradėti", json);
        Assert.Contains("Rozpocznij", json);
        Assert.Contains("Įkelti žaidimą", json);

        LocalizationCatalog parsed = LocalizationJson.Parse(json);
        Assert.Equal(original.Keys, parsed.Keys);
        Assert.Equal(original.Count, parsed.Count);
        foreach (string key in original.Keys)
        {
            LocalizationEntry expected = original.GetEntry(key)!;
            LocalizationEntry actual = parsed.GetEntry(key)!;
            Assert.Equal(expected.IsPlural, actual.IsPlural);
            Assert.Equal(expected.Texts, actual.Texts);
            Assert.Equal(expected.PluralForms.Count, actual.PluralForms.Count);
            foreach (GameLanguage language in LocalizationLanguages.All)
            {
                IReadOnlyDictionary<PluralCategory, string>? expectedForms = expected.GetPluralForms(language);
                IReadOnlyDictionary<PluralCategory, string>? actualForms = actual.GetPluralForms(language);
                if (expectedForms is null)
                {
                    Assert.Null(actualForms);
                }
                else
                {
                    Assert.Equal(expectedForms, actualForms);
                }
            }
        }

        string second = LocalizationJson.Serialize(parsed);
        Assert.Equal(json, second);
        Assert.Equal(json, LocalizationJson.Serialize(original));
    }

    [Fact]
    public void Serialize_IsDeterministic_AndOrdersKeysAndCategoriesCanonically()
    {
        var builder = new LocalizationCatalogBuilder();
        builder.AddPlural("z.key", GameLanguage.Ru, PluralCategory.Other, "{0} x");
        builder.AddPlural("z.key", GameLanguage.Ru, PluralCategory.Many, "{0} x");
        builder.AddPlural("z.key", GameLanguage.Ru, PluralCategory.One, "{0} x");
        builder.AddPlural("z.key", GameLanguage.Ru, PluralCategory.Few, "{0} x");
        builder.AddPlural("z.key", GameLanguage.En, PluralCategory.Other, "{0} xs");
        builder.AddPlural("z.key", GameLanguage.En, PluralCategory.One, "{0} x");
        builder.AddText("a.key", GameLanguage.En, "A");
        builder.AddText("a.key", GameLanguage.Pl, "A pl");
        builder.AddText("a.key", GameLanguage.Ru, "А");
        builder.AddText("a.key", GameLanguage.Lt, "A lt");
        LocalizationCatalog catalog = builder.Build();

        string json = LocalizationJson.Serialize(catalog, indented: false);
        Assert.Equal(json, LocalizationJson.Serialize(catalog, indented: false));
        Assert.True(json.IndexOf("\"a.key\"", StringComparison.Ordinal)
            < json.IndexOf("\"z.key\"", StringComparison.Ordinal));

        int ruIndex = json.IndexOf("\"ru\":{\"one\":\"{0} x\",\"few\":\"{0} x\",\"many\":\"{0} x\",\"other\":\"{0} x\"}", StringComparison.Ordinal);
        Assert.True(ruIndex >= 0, json);
        Assert.Equal(json, LocalizationJson.Serialize(LocalizationJson.Parse(json), indented: false));

        string empty = LocalizationJson.Serialize(LocalizationCatalog.Empty);
        Assert.Equal(0, LocalizationJson.Parse(empty).Count);
        Assert.Equal(empty, LocalizationJson.Serialize(LocalizationJson.Parse(empty)));
    }

    [Fact]
    public void Parse_AcceptsCommentsTrailingCommas_AndMinimalCatalog()
    {
        const string json = """
        {
          // comment for translators
          "schemaVersion": 1,
          "entries": {
            "menu.start": { "en": "Start", "ru": "Начать", },
            "hud.ships": {
              "en": { "one": "{0} ship", "other": "{0} ships", },
              "ru": { "one": "{0} корабль", "few": "{0} корабля", "many": "{0} кораблей", "other": "{0} корабля" },
            },
          },
        }
        """;
        LocalizationCatalog catalog = LocalizationJson.Parse(json);
        Assert.Equal(new[] { "hud.ships", "menu.start" }, catalog.Keys);
        var service = new LocalizationService(catalog, GameLanguage.Ru);
        Assert.Equal("Начать", service.Get("menu.start"));
        Assert.Equal("2 корабля", service.GetPlural("hud.ships", 2));
        Assert.Equal("5 кораблей", service.GetPlural("hud.ships", 5));
        service.SetLanguage(GameLanguage.Lt);
        Assert.Equal("Start", service.Get("menu.start"));
        Assert.Equal("2 ships", service.GetPlural("hud.ships", 2));
    }

    [Theory]
    [InlineData("", "Invalid localization JSON")]
    [InlineData("{", "Invalid localization JSON")]
    [InlineData("[]", "root must be an object")]
    [InlineData("{}", "schemaVersion")]
    [InlineData("{\"schemaVersion\":1}", "entries")]
    [InlineData("{\"schemaVersion\":2,\"entries\":{}}", "schemaVersion")]
    [InlineData("{\"schemaVersion\":\"1\",\"entries\":{}}", "integer")]
    [InlineData("{\"schemaVersion\":1,\"entries\":[]}", "must be an object")]
    [InlineData("{\"schemaVersion\":1,\"entries\":{\"bad key\":{\"en\":\"x\"}}}", "Invalid localization key")]
    [InlineData("{\"schemaVersion\":1,\"entries\":{\"a\":{}}}", "no translations")]
    [InlineData("{\"schemaVersion\":1,\"entries\":{\"a\":{\"de\":\"x\"}}}", "unsupported language")]
    [InlineData("{\"schemaVersion\":1,\"entries\":{\"a\":{\"en\":\"x\",\"en\":\"y\"}}}", "repeats language")]
    [InlineData("{\"schemaVersion\":1,\"entries\":{\"a\":{\"en\":\"x\"},\"a\":{\"ru\":\"y\"}}}", "Duplicate localization key")]
    [InlineData("{\"schemaVersion\":1,\"entries\":{\"a\":{\"en\":\"\"}}}", "empty text")]
    [InlineData("{\"schemaVersion\":1,\"entries\":{\"a\":{\"en\":42}}}", "must be a string or an object")]
    [InlineData("{\"schemaVersion\":1,\"entries\":{\"a\":{\"en\":{}}}}", "empty plural form object")]
    [InlineData("{\"schemaVersion\":1,\"entries\":{\"a\":{\"en\":{\"few\":\"{0}\"}}}}", "does not support plural category")]
    [InlineData("{\"schemaVersion\":1,\"entries\":{\"a\":{\"ru\":{\"zero\":\"{0}\"}}}}", "unknown plural category")]
    [InlineData("{\"schemaVersion\":1,\"entries\":{\"a\":{\"ru\":{\"one\":1}}}}", "must be a string")]
    [InlineData("{\"schemaVersion\":1,\"entries\":{\"a\":{\"ru\":{\"one\":\"\"}}}}", "is empty")]
    public void Parse_InvalidInput_ThrowsLocalizationJsonException(string json, string expectedMessagePart)
    {
        LocalizationJsonException exception = Assert.Throws<LocalizationJsonException>(
            () => LocalizationJson.Parse(json));
        Assert.Contains(expectedMessagePart, exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Parse_Null_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => LocalizationJson.Parse(null!));
        Assert.Throws<ArgumentNullException>(() => LocalizationJson.Serialize(null!));
    }
}
