using System;
using System.Collections.Generic;
using DarkSpace.Core.Cheats.SecretCodes;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class SecretCodeCatalogTests
{
    [Fact]
    public void DefaultCatalog_IsValidAndCoversAllKindsAndEffects()
    {
        SecretCodeCatalog catalog = SecretCodeCatalog.Default;
        Assert.True(catalog.Count >= 8);
        foreach (SecretCodeDefinition definition in catalog.All)
        {
            Assert.Empty(SecretCodeCatalog.ValidateDefinition(definition));
            Assert.False(string.IsNullOrWhiteSpace(definition.Hint));
            Assert.NotNull(definition.Effect);
        }

        Assert.NotEmpty(catalog.ForKind(SecretCodeKind.Sequence));
        Assert.NotEmpty(catalog.ForKind(SecretCodeKind.TypedWord));
        Assert.NotEmpty(catalog.ForKind(SecretCodeKind.Hold));
        Assert.NotEmpty(catalog.ForKind(SecretCodeKind.Combo));

        var effectKinds = new HashSet<SecretEffectKind>();
        var effectKeys = new HashSet<string>(StringComparer.Ordinal);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (SecretCodeDefinition definition in catalog.All)
        {
            effectKinds.Add(definition.Effect.Kind);
            Assert.True(effectKeys.Add(definition.Effect.Key));
            Assert.True(ids.Add(definition.Id));
        }

        Assert.Contains(SecretEffectKind.Cosmetic, effectKinds);
        Assert.Contains(SecretEffectKind.SandboxFlag, effectKinds);
        Assert.Contains(SecretEffectKind.UiTheme, effectKinds);
        Assert.Contains(SecretEffectKind.SecretMessage, effectKinds);
        Assert.Contains(SecretEffectKind.SpawnToy, effectKinds);
        Assert.Contains(SecretEffectKind.DebugOverlayToggle, effectKinds);
    }

    [Fact]
    public void Catalog_LookupIsCaseInsensitiveAndCanonical()
    {
        SecretCodeCatalog catalog = SecretCodeCatalog.Default;
        SecretCodeDefinition? konami = catalog.Find("  KONAMI ");
        Assert.NotNull(konami);
        Assert.Equal("konami", konami!.Id);
        Assert.Equal("konami", catalog.NormalizeId("KoNaMi"));
        Assert.True(catalog.Contains("iddqd"));
        Assert.False(catalog.Contains("nope"));
        Assert.Equal(string.Empty, catalog.NormalizeId(null));
        Assert.Equal(-1, catalog.IndexOf("missing"));
        Assert.Equal(0, catalog.IndexOf("konami"));
        Assert.Same(konami, catalog.Require("konami"));
        Assert.Throws<KeyNotFoundException>(() => catalog.Require("nope"));
        Assert.Equal(catalog.Count, catalog.CanonicalIds.Count);
        foreach (string key in catalog.EffectKeys)
        {
            Assert.Contains(catalog.All, definition => definition.Effect.Key == key);
        }
    }

    [Fact]
    public void DefaultCatalog_ContainsClassicStyleCodes()
    {
        SecretCodeCatalog catalog = SecretCodeCatalog.Default;
        SecretCodeDefinition konami = catalog.Require("konami");
        Assert.Equal(SecretCodeKind.Sequence, konami.Kind);
        Assert.Equal(
            new[]
            {
                SecretInputToken.Up, SecretInputToken.Up, SecretInputToken.Down, SecretInputToken.Down,
                SecretInputToken.Left, SecretInputToken.Right, SecretInputToken.Left, SecretInputToken.Right,
                SecretInputToken.Confirm, SecretInputToken.Cancel,
            },
            konami.Steps);

        SecretCodeDefinition missingno = catalog.Require("missingno");
        Assert.Equal(SecretCodeKind.TypedWord, missingno.Kind);
        Assert.Equal("MISSINGNO", SecretCodeFormatter.FormatInput(missingno));
        Assert.Equal(SecretCodeKind.TypedWord, catalog.Require("iddqd").Kind);
        Assert.Equal(SecretCodeKind.TypedWord, catalog.Require("idkfa").Kind);
        Assert.Equal(SecretCodeKind.TypedWord, catalog.Require("xyzzy").Kind);
        Assert.Equal(SecretCodeKind.Hold, catalog.Require("select_hold").Kind);
        Assert.Equal(SecretCodeKind.Hold, catalog.Require("start_hold").Kind);
        Assert.Equal(SecretCodeKind.Combo, catalog.Require("shoulder_chord").Kind);
        Assert.Equal(SecretCodeKind.Combo, catalog.Require("confirm_cancel_combo").Kind);
    }

    [Fact]
    public void InvalidDefinitions_AreRejectedByCatalogAndValidator()
    {
        SecretCodeDefinition Valid() => SecretCodeTestKit.Sequence("valid", SecretInputToken.Up, SecretInputToken.Down);

        Assert.Throws<ArgumentException>(() => new SecretCodeCatalog(new SecretCodeDefinition[] { null! }));
        Assert.Throws<ArgumentException>(() => new SecretCodeCatalog(new[]
        {
            Valid(),
            Valid(),
        }));

        AssertInvalid(Valid() with { Id = "Bad Id!" });
        AssertInvalid(Valid() with { Id = string.Empty });
        AssertInvalid(Valid() with { Title = " " });
        AssertInvalid(Valid() with { Hint = string.Empty });
        AssertInvalid(Valid() with { Description = string.Empty });
        AssertInvalid(Valid() with { Steps = null! });
        AssertInvalid(Valid() with { Steps = Array.Empty<SecretInputToken>() });
        AssertInvalid(Valid() with { Steps = new[] { SecretInputToken.Up, SecretInputToken.None } });
        AssertInvalid(Valid() with { Steps = new[] { SecretInputToken.Up } });
        AssertInvalid(Valid() with { Steps = new[] { (SecretInputToken)999 } });
        AssertInvalid(Valid() with { MaxStepGapSeconds = 0.0 });
        AssertInvalid(Valid() with { OverallWindowSeconds = 0.5 });
        AssertInvalid(Valid() with { CooldownSeconds = -1.0 });
        AssertInvalid(Valid() with { CooldownSeconds = double.NaN });
        AssertInvalid(Valid() with { Effect = null! });
        AssertInvalid(Valid() with { Effect = new SecretEffectDefinition(SecretEffectKind.None, "key", "summary") });
        AssertInvalid(Valid() with { Effect = new SecretEffectDefinition(SecretEffectKind.UiTheme, "Bad Key", "summary") });
        AssertInvalid(Valid() with { Effect = new SecretEffectDefinition(SecretEffectKind.UiTheme, "key", " ") });

        SecretCodeDefinition typed = SecretCodeTestKit.Typed("typed", "IDDQD");
        AssertInvalid(typed with { Steps = new[] { SecretInputToken.Up, SecretInputToken.LetterA } });
        AssertInvalid(typed with { MaxStepGapSeconds = double.PositiveInfinity });

        SecretCodeDefinition hold = SecretCodeTestKit.Hold("hold", SecretInputToken.Select, 2.0);
        AssertInvalid(hold with { Steps = new[] { SecretInputToken.Select, SecretInputToken.Start } });
        AssertInvalid(hold with { Steps = new[] { SecretInputToken.LetterA } });
        AssertInvalid(hold with { HoldSeconds = 0.0 });
        AssertInvalid(hold with { HoldSeconds = 61.0 });
        AssertInvalid(hold with { HoldSeconds = double.NaN });

        SecretCodeDefinition combo = SecretCodeTestKit.Combo(
            "combo",
            0.2,
            0.0,
            SecretInputToken.ShoulderLeft,
            SecretInputToken.ShoulderRight);
        AssertInvalid(combo with { Steps = new[] { SecretInputToken.ShoulderLeft, SecretInputToken.ShoulderLeft } });
        AssertInvalid(combo with { Steps = new[] { SecretInputToken.ShoulderLeft } });
        AssertInvalid(combo with { Steps = new[] { SecretInputToken.LetterA, SecretInputToken.LetterB } });
        AssertInvalid(combo with { ComboWindowSeconds = 0.0 });
        AssertInvalid(combo with { ComboWindowSeconds = 10.0 });
        AssertInvalid(combo with { ComboWindowSeconds = double.NaN });
    }

    [Fact]
    public void Hints_AreMaskedUntilThresholdAndShowDiscoveredInput()
    {
        SecretCodeCatalog catalog = SecretCodeCatalog.Default;
        var empty = new SecretCodesState();
        empty.Normalize(catalog);
        SecretCodeDefinition konami = catalog.Require("konami");
        SecretCodeDefinition iddqd = catalog.Require("iddqd");
        SecretCodeDefinition select = catalog.Require("select_hold");
        SecretCodeDefinition chord = catalog.Require("shoulder_chord");

        Assert.Equal(SecretCodeFormatter.HiddenHint, SecretCodeFormatter.FormatHintLine(konami, empty, catalog));
        Assert.Equal(SecretCodeFormatter.HiddenHint, SecretCodeFormatter.FormatHintLine(iddqd, empty, catalog));

        Assert.Equal("↑ ↑ ↓ ↓ ← → ← → A B", SecretCodeFormatter.FormatInput(konami));
        Assert.Equal("MISSINGNO", SecretCodeFormatter.FormatInput(catalog.Require("missingno")));
        Assert.Equal("Удерживать SELECT 2 с", SecretCodeFormatter.FormatInput(select));
        Assert.Equal("L + R (0.25 с)", SecretCodeFormatter.FormatInput(chord));

        var oneFound = new SecretCodesState();
        oneFound.Codes.Add(new SecretCodeStateEntry
        {
            CodeId = konami.Id,
            RedeemCount = 1,
            FirstRedeemedAtSeconds = 1.0,
            LastRedeemedAtSeconds = 1.0,
        });
        oneFound.Normalize(catalog);
        string discoveredLine = SecretCodeFormatter.FormatHintLine(konami, oneFound, catalog);
        Assert.Contains("✓", discoveredLine);
        Assert.Contains(konami.Title, discoveredLine);
        Assert.Contains("↑ ↑ ↓ ↓ ← → ← → A B", discoveredLine);
        Assert.Equal(SecretCodeFormatter.HiddenHint, SecretCodeFormatter.FormatHintLine(iddqd, oneFound, catalog));

        var twoFound = new SecretCodesState();
        twoFound.Codes.Add(new SecretCodeStateEntry { CodeId = konami.Id, RedeemCount = 1 });
        twoFound.Codes.Add(new SecretCodeStateEntry { CodeId = iddqd.Id, RedeemCount = 1 });
        twoFound.Normalize(catalog);
        string hintLine = SecretCodeFormatter.FormatHintLine(select, twoFound, catalog);
        Assert.StartsWith("? ", hintLine, StringComparison.Ordinal);
        Assert.Contains(select.Hint, hintLine);
    }

    [Fact]
    public void FormatTokenSequence_FormatsMixedLettersAndButtons()
    {
        var tokens = new[]
        {
            SecretInputToken.LetterM,
            SecretInputToken.LetterI,
            SecretInputToken.Up,
            SecretInputToken.Down,
            SecretInputToken.LetterO,
            SecretInputToken.LetterK,
        };

        Assert.Equal("MI ↑ ↓ OK", SecretCodeFormatter.FormatTokenSequence(tokens));
        Assert.Equal("M I ↑ ↓ O K", SecretCodeFormatter.FormatTokenSequence(tokens, compactLetters: false));
        Assert.Equal("—", SecretCodeFormatter.FormatBuffer(Array.Empty<SecretInputBufferEntry>()));
    }

    private static void AssertInvalid(SecretCodeDefinition definition)
    {
        Assert.NotEmpty(SecretCodeCatalog.ValidateDefinition(definition));
        Assert.Throws<ArgumentException>(() => new SecretCodeCatalog(new[] { definition }));
    }
}
