using System;
using System.Collections.Generic;
using DarkSpace.Core.Cheats.SecretCodes;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class SecretCodeDetectorTests
{
    [Fact]
    public void Press_ClassicSequence_TriggersOnlyOnLastTokenAndConsumesBuffer()
    {
        var detector = new SecretCodeDetector();
        var steps = new[]
        {
            SecretInputToken.Up, SecretInputToken.Up, SecretInputToken.Down, SecretInputToken.Down,
            SecretInputToken.Left, SecretInputToken.Right, SecretInputToken.Left, SecretInputToken.Right,
            SecretInputToken.Confirm, SecretInputToken.Cancel,
        };

        for (int i = 0; i < steps.Length - 1; i++)
        {
            Assert.Null(SecretCodeTestKit.Tap(detector, steps[i], i * 0.2));
        }

        SecretCodeDetection? detection = SecretCodeTestKit.Tap(detector, steps[^1], (steps.Length - 1) * 0.2);
        Assert.NotNull(detection);
        Assert.Equal("konami", detection!.Code.Id);
        Assert.False(detection.SuppressedByCooldown);
        Assert.Equal(steps, detection.MatchedTokens);
        Assert.Equal(0, detector.BufferCount);
    }

    [Fact]
    public void Press_TypedWord_IsCaseInsensitiveThroughLetterTokens()
    {
        var detector = new SecretCodeDetector();
        const string word = "missingno";
        SecretCodeDetection? last = null;
        for (int i = 0; i < word.Length; i++)
        {
            last = detector.Press(SecretInputTokens.ForLetter(i % 2 == 0 ? char.ToLowerInvariant(word[i]) : char.ToUpperInvariant(word[i])), i * 0.1);
        }

        Assert.NotNull(last);
        Assert.Equal("missingno", last!.Code.Id);
        Assert.Equal("MISSINGNO", SecretCodeFormatter.FormatTokenSequence(last.MatchedTokens));
    }

    [Fact]
    public void Press_TimeoutClearsPartialSequence()
    {
        SecretCodeCatalog catalog = SecretCodeTestKit.CatalogOf(
            SecretCodeTestKit.Sequence("alpha", SecretInputToken.Up, SecretInputToken.Up, SecretInputToken.Down));
        var detector = new SecretCodeDetector(catalog, new SecretCodeDetectorOptions { BufferTimeoutSeconds = 2.0 });

        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 0.0));
        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 0.5));
        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Down, 3.0));
        Assert.Equal(1, detector.BufferCount);
        SecretInputBufferEntry only = Assert.Single(detector.BufferSnapshot());
        Assert.Equal(SecretInputToken.Down, only.Token);
        Assert.Equal(3.0, only.GameSeconds);
    }

    [Fact]
    public void Press_GapAndOverallWindow_LimitSequence()
    {
        SecretCodeCatalog gapCatalog = SecretCodeTestKit.CatalogOf(
            SecretCodeTestKit.MakeSequence("gap", 0.0, 0.5, 8.0, SecretInputToken.Up, SecretInputToken.Down));
        var gapDetector = new SecretCodeDetector(gapCatalog, new SecretCodeDetectorOptions { BufferTimeoutSeconds = 2.0 });
        Assert.Null(SecretCodeTestKit.Tap(gapDetector, SecretInputToken.Up, 0.0));
        Assert.Null(SecretCodeTestKit.Tap(gapDetector, SecretInputToken.Down, 0.6));

        SecretCodeCatalog windowCatalog = SecretCodeTestKit.CatalogOf(
            SecretCodeTestKit.MakeSequence("window", 0.0, 1.0, 1.5, SecretInputToken.Up, SecretInputToken.Down, SecretInputToken.Left));
        var windowDetector = new SecretCodeDetector(windowCatalog, new SecretCodeDetectorOptions { BufferTimeoutSeconds = 2.0 });
        Assert.Null(SecretCodeTestKit.Tap(windowDetector, SecretInputToken.Up, 0.0));
        Assert.Null(SecretCodeTestKit.Tap(windowDetector, SecretInputToken.Down, 0.9));
        Assert.Null(SecretCodeTestKit.Tap(windowDetector, SecretInputToken.Left, 1.8));

        var inWindowDetector = new SecretCodeDetector(windowCatalog, new SecretCodeDetectorOptions { BufferTimeoutSeconds = 2.0 });
        Assert.Null(SecretCodeTestKit.Tap(inWindowDetector, SecretInputToken.Up, 0.0));
        Assert.Null(SecretCodeTestKit.Tap(inWindowDetector, SecretInputToken.Down, 0.9));
        SecretCodeDetection? ok = SecretCodeTestKit.Tap(inWindowDetector, SecretInputToken.Left, 1.5);
        Assert.NotNull(ok);
        Assert.Equal("window", ok!.Code.Id);
    }

    [Fact]
    public void Update_PrunesStaleBuffer()
    {
        var detector = new SecretCodeDetector(
            SecretCodeTestKit.CatalogOf(SecretCodeTestKit.Sequence("alpha", SecretInputToken.Up, SecretInputToken.Down)),
            new SecretCodeDetectorOptions { BufferTimeoutSeconds = 2.0 });

        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 0.0));
        Assert.Equal(1, detector.BufferCount);
        Assert.Empty(detector.Update(1.99));
        Assert.Equal(1, detector.BufferCount);
        Assert.Empty(detector.Update(2.01));
        Assert.Equal(0, detector.BufferCount);
        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Down, 2.02));
    }

    [Fact]
    public void Reset_ClearsBufferHeldTokensAndCooldown()
    {
        SecretCodeCatalog catalog = SecretCodeTestKit.CatalogOf(
            SecretCodeTestKit.Sequence("alpha", 10.0, SecretInputToken.Up, SecretInputToken.Down),
            SecretCodeTestKit.Hold("holdsel", SecretInputToken.Select, 2.0, 10.0));
        var detector = new SecretCodeDetector(catalog);

        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 0.0));
        Assert.Equal(1, detector.BufferCount);
        detector.Reset();
        Assert.Equal(0, detector.BufferCount);
        Assert.Empty(detector.HeldTokensSnapshot());

        detector.Press(SecretInputToken.Select, 1.0);
        Assert.Single(detector.HeldTokensSnapshot());
        detector.Reset();
        Assert.Empty(detector.HeldTokensSnapshot());
        Assert.Empty(detector.Update(4.0));

        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 5.0));
        SecretCodeDetection? first = SecretCodeTestKit.Tap(detector, SecretInputToken.Down, 5.1);
        Assert.NotNull(first);
        Assert.False(first!.SuppressedByCooldown);
        detector.Reset();
        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 6.0));
        SecretCodeDetection? second = SecretCodeTestKit.Tap(detector, SecretInputToken.Down, 6.1);
        Assert.NotNull(second);
        Assert.False(second!.SuppressedByCooldown);
    }

    [Fact]
    public void BackwardTime_ResetsRuntimeIncludingCooldown()
    {
        SecretCodeCatalog catalog = SecretCodeTestKit.CatalogOf(
            SecretCodeTestKit.Sequence("alpha", 10.0, SecretInputToken.Up, SecretInputToken.Up));
        var detector = new SecretCodeDetector(catalog);

        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 0.0));
        SecretCodeDetection? first = SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 1.0);
        Assert.NotNull(first);
        Assert.False(first!.SuppressedByCooldown);

        // Время пошло назад: буфер и перезарядка сбрасываются.
        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 0.5));
        Assert.Equal(1, detector.BufferCount);
        SecretCodeDetection? second = SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 0.6);
        Assert.NotNull(second);
        Assert.False(second!.SuppressedByCooldown);
    }

    [Fact]
    public void OverlappingCodes_RetainSharedSuffixPrefixTokens()
    {
        SecretCodeCatalog catalog = SecretCodeTestKit.CatalogOf(
            SecretCodeTestKit.Sequence("alpha", SecretInputToken.Up, SecretInputToken.Up, SecretInputToken.Down),
            SecretCodeTestKit.Sequence("beta", SecretInputToken.Up, SecretInputToken.Down, SecretInputToken.Down));
        var detector = new SecretCodeDetector(catalog);

        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 0.0));
        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 0.1));
        SecretCodeDetection? first = SecretCodeTestKit.Tap(detector, SecretInputToken.Down, 0.2);
        Assert.NotNull(first);
        Assert.Equal("alpha", first!.Code.Id);
        Assert.Equal(2, detector.BufferCount);
        Assert.Equal(
            new[] { SecretInputToken.Up, SecretInputToken.Down },
            new[] { detector.BufferSnapshot()[0].Token, detector.BufferSnapshot()[1].Token });

        SecretCodeDetection? second = SecretCodeTestKit.Tap(detector, SecretInputToken.Down, 0.3);
        Assert.NotNull(second);
        Assert.Equal("beta", second!.Code.Id);
        Assert.Equal(0, detector.BufferCount);
    }

    [Fact]
    public void SimultaneousMatches_LongestWinsAndSecondDoesNotFireLater()
    {
        SecretCodeCatalog catalog = SecretCodeTestKit.CatalogOf(
            SecretCodeTestKit.Sequence("short", SecretInputToken.Left, SecretInputToken.Right),
            SecretCodeTestKit.Sequence("long", SecretInputToken.Up, SecretInputToken.Left, SecretInputToken.Right));
        var detector = new SecretCodeDetector(catalog);

        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 0.0));
        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Left, 0.1));
        SecretCodeDetection? detection = SecretCodeTestKit.Tap(detector, SecretInputToken.Right, 0.2);
        Assert.NotNull(detection);
        Assert.Equal("long", detection!.Code.Id);
        Assert.Equal(0, detector.BufferCount);
        Assert.Empty(detector.Update(1.0));
        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Down, 1.1));
    }

    [Fact]
    public void EqualLengthMatches_FirstCatalogEntryWins()
    {
        SecretCodeCatalog catalog = SecretCodeTestKit.CatalogOf(
            SecretCodeTestKit.Sequence("first", SecretInputToken.Up, SecretInputToken.Down),
            SecretCodeTestKit.Sequence("second", SecretInputToken.Up, SecretInputToken.Down));
        var detector = new SecretCodeDetector(catalog);

        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 0.0));
        SecretCodeDetection? detection = SecretCodeTestKit.Tap(detector, SecretInputToken.Down, 0.1);
        Assert.NotNull(detection);
        Assert.Equal("first", detection!.Code.Id);
        Assert.Equal(0, detector.BufferCount);
    }

    [Fact]
    public void Cooldown_SuppressesRepeatWithoutExtendingWindow()
    {
        SecretCodeCatalog catalog = SecretCodeTestKit.CatalogOf(
            SecretCodeTestKit.Sequence("alpha", 5.0, SecretInputToken.Up, SecretInputToken.Down));
        var detector = new SecretCodeDetector(catalog);

        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 0.0));
        SecretCodeDetection? first = SecretCodeTestKit.Tap(detector, SecretInputToken.Down, 0.1);
        Assert.False(first!.SuppressedByCooldown);

        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 0.5));
        SecretCodeDetection? suppressed = SecretCodeTestKit.Tap(detector, SecretInputToken.Down, 0.6);
        Assert.NotNull(suppressed);
        Assert.Equal("alpha", suppressed!.Code.Id);
        Assert.True(suppressed.SuppressedByCooldown);

        // Перезарядка не продлилась от подавленной попытки: 5.2 - 0.1 = 5.1 >= 5.0.
        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 5.1));
        SecretCodeDetection? afterCooldown = SecretCodeTestKit.Tap(detector, SecretInputToken.Down, 5.2);
        Assert.NotNull(afterCooldown);
        Assert.False(afterCooldown!.SuppressedByCooldown);
    }

    [Fact]
    public void CooldownZero_AllowsImmediateRepeat()
    {
        SecretCodeCatalog catalog = SecretCodeTestKit.CatalogOf(
            SecretCodeTestKit.Sequence("alpha", 0.0, SecretInputToken.Up, SecretInputToken.Down));
        var detector = new SecretCodeDetector(catalog);

        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 0.0));
        Assert.NotNull(SecretCodeTestKit.Tap(detector, SecretInputToken.Down, 0.1));
        Assert.Null(SecretCodeTestKit.Tap(detector, SecretInputToken.Up, 0.2));
        SecretCodeDetection? second = SecretCodeTestKit.Tap(detector, SecretInputToken.Down, 0.3);
        Assert.NotNull(second);
        Assert.False(second!.SuppressedByCooldown);
    }

    [Fact]
    public void Hold_TriggersOnceAtThresholdAndRespectsReleaseAndCooldown()
    {
        SecretCodeCatalog catalog = SecretCodeTestKit.CatalogOf(
            SecretCodeTestKit.Hold("holdsel", SecretInputToken.Select, 2.0, 3.0));
        var detector = new SecretCodeDetector(catalog);

        Assert.Null(detector.Press(SecretInputToken.Select, 0.0));
        Assert.Empty(detector.Update(1.99));
        IReadOnlyList<SecretCodeDetection> atThreshold = detector.Update(2.0);
        SecretCodeDetection detection = Assert.Single(atThreshold);
        Assert.Equal("holdsel", detection.Code.Id);
        Assert.False(detection.SuppressedByCooldown);
        Assert.Empty(detector.Update(3.0));
        Assert.Empty(detector.Update(10.0));

        detector.Release(SecretInputToken.Select, 10.1);
        Assert.Null(detector.Press(SecretInputToken.Select, 10.2));
        Assert.Empty(detector.Update(12.1));
        IReadOnlyList<SecretCodeDetection> second = detector.Update(12.2);
        SecretCodeDetection secondDetection = Assert.Single(second);
        Assert.Equal("holdsel", secondDetection.Code.Id);
        Assert.False(secondDetection.SuppressedByCooldown);
    }

    [Fact]
    public void Hold_CooldownSuppressedOncePerHoldUntilRelease()
    {
        SecretCodeCatalog catalog = SecretCodeTestKit.CatalogOf(
            SecretCodeTestKit.Hold("holdsel", SecretInputToken.Select, 1.0, 5.0));
        var detector = new SecretCodeDetector(catalog);

        detector.Press(SecretInputToken.Select, 0.0);
        Assert.Single(detector.Update(1.0));
        detector.Release(SecretInputToken.Select, 1.1);

        detector.Press(SecretInputToken.Select, 1.2);
        SecretCodeDetection suppressed = Assert.Single(detector.Update(2.2));
        Assert.True(suppressed.SuppressedByCooldown);
        Assert.Empty(detector.Update(3.0));
        Assert.Empty(detector.Update(10.0));
    }

    [Fact]
    public void Hold_ReleaseBeforeThresholdOrRepeatedPressDoesNotTriggerEarly()
    {
        SecretCodeCatalog catalog = SecretCodeTestKit.CatalogOf(
            SecretCodeTestKit.Hold("holdsel", SecretInputToken.Select, 2.0));
        var detector = new SecretCodeDetector(catalog);

        detector.Press(SecretInputToken.Select, 0.0);
        // Автоповтор удерживаемой кнопки игнорируется и не сдвигает момент нажатия.
        Assert.Null(detector.Press(SecretInputToken.Select, 1.0));
        Assert.Empty(detector.Update(1.5));
        detector.Release(SecretInputToken.Select, 1.6);
        Assert.Empty(detector.Update(3.0));

        detector.Press(SecretInputToken.Select, 4.0);
        detector.Press(SecretInputToken.Select, 5.0);
        Assert.Single(detector.Update(6.0));
    }

    [Fact]
    public void Combo_TriggersWithinWindowAndLatchesUntilRelease()
    {
        SecretCodeCatalog catalog = SecretCodeTestKit.CatalogOf(
            SecretCodeTestKit.Combo("chord", 0.25, 0.0, SecretInputToken.ShoulderLeft, SecretInputToken.ShoulderRight));
        var detector = new SecretCodeDetector(catalog);

        Assert.Null(detector.Press(SecretInputToken.ShoulderLeft, 0.0));
        SecretCodeDetection? detection = detector.Press(SecretInputToken.ShoulderRight, 0.2);
        Assert.NotNull(detection);
        Assert.Equal("chord", detection!.Code.Id);
        Assert.False(detection.SuppressedByCooldown);

        // Пока кнопки зажаты, повторного срабатывания нет.
        Assert.Null(detector.Press(SecretInputToken.ShoulderLeft, 0.3));
        Assert.Empty(detector.Update(1.0));

        detector.Release(SecretInputToken.ShoulderLeft, 1.1);
        detector.Release(SecretInputToken.ShoulderRight, 1.2);
        Assert.Null(detector.Press(SecretInputToken.ShoulderRight, 2.0));
        SecretCodeDetection? second = detector.Press(SecretInputToken.ShoulderLeft, 2.1);
        Assert.NotNull(second);
        Assert.Equal("chord", second!.Code.Id);
    }

    [Fact]
    public void Combo_OutsideWindowDoesNotTrigger()
    {
        SecretCodeCatalog catalog = SecretCodeTestKit.CatalogOf(
            SecretCodeTestKit.Combo("chord", 0.25, 0.0, SecretInputToken.ShoulderLeft, SecretInputToken.ShoulderRight));
        var detector = new SecretCodeDetector(catalog);

        Assert.Null(detector.Press(SecretInputToken.ShoulderLeft, 0.0));
        Assert.Null(detector.Press(SecretInputToken.ShoulderRight, 0.3));
        detector.Release(SecretInputToken.ShoulderLeft, 0.4);
        detector.Release(SecretInputToken.ShoulderRight, 0.5);

        Assert.Null(detector.Press(SecretInputToken.ShoulderLeft, 1.0));
        Assert.NotNull(detector.Press(SecretInputToken.ShoulderRight, 1.2));
    }

    [Fact]
    public void Combo_CooldownSuppressesAfterRelease()
    {
        SecretCodeCatalog catalog = SecretCodeTestKit.CatalogOf(
            SecretCodeTestKit.Combo("chord", 0.25, 1.0, SecretInputToken.ShoulderLeft, SecretInputToken.ShoulderRight));
        var detector = new SecretCodeDetector(catalog);

        detector.Press(SecretInputToken.ShoulderLeft, 0.0);
        Assert.NotNull(detector.Press(SecretInputToken.ShoulderRight, 0.1));
        detector.Release(SecretInputToken.ShoulderLeft, 0.2);
        detector.Release(SecretInputToken.ShoulderRight, 0.3);

        detector.Press(SecretInputToken.ShoulderLeft, 0.5);
        SecretCodeDetection? suppressed = detector.Press(SecretInputToken.ShoulderRight, 0.6);
        Assert.NotNull(suppressed);
        Assert.True(suppressed!.SuppressedByCooldown);

        detector.Release(SecretInputToken.ShoulderLeft, 0.7);
        detector.Release(SecretInputToken.ShoulderRight, 0.8);
        detector.Press(SecretInputToken.ShoulderLeft, 1.2);
        SecretCodeDetection? accepted = detector.Press(SecretInputToken.ShoulderRight, 1.3);
        Assert.NotNull(accepted);
        Assert.False(accepted!.SuppressedByCooldown);
    }

    [Fact]
    public void SecretInputMap_MapsKeyboardAndGamepadNeutralNames()
    {
        Assert.True(SecretInputMap.TryTokenForKeyName("Up", out SecretInputToken token));
        Assert.Equal(SecretInputToken.Up, token);
        Assert.True(SecretInputMap.TryTokenForKeyName("arrowdown", out token));
        Assert.Equal(SecretInputToken.Down, token);
        Assert.True(SecretInputMap.TryTokenForKeyName("Enter", out token));
        Assert.Equal(SecretInputToken.Confirm, token);
        Assert.True(SecretInputMap.TryTokenForKeyName("Space", out token));
        Assert.Equal(SecretInputToken.Confirm, token);
        Assert.True(SecretInputMap.TryTokenForKeyName("Backspace", out token));
        Assert.Equal(SecretInputToken.Cancel, token);
        Assert.True(SecretInputMap.TryTokenForKeyName("F1", out token));
        Assert.Equal(SecretInputToken.Select, token);
        Assert.True(SecretInputMap.TryTokenForKeyName("Tab", out token));
        Assert.Equal(SecretInputToken.Start, token);
        Assert.True(SecretInputMap.TryTokenForKeyName("F3", out token));
        Assert.Equal(SecretInputToken.ActionX, token);
        Assert.True(SecretInputMap.TryTokenForKeyName("F4", out token));
        Assert.Equal(SecretInputToken.ActionY, token);
        Assert.True(SecretInputMap.TryTokenForKeyName("PageUp", out token));
        Assert.Equal(SecretInputToken.ShoulderLeft, token);
        Assert.True(SecretInputMap.TryTokenForKeyName("PageDown", out token));
        Assert.Equal(SecretInputToken.ShoulderRight, token);

        // Буквы A..Z — всегда буквы, даже если совпадают с подписями кнопок.
        Assert.True(SecretInputMap.TryTokenForKeyName("a", out token));
        Assert.Equal(SecretInputToken.LetterA, token);
        Assert.True(SecretInputMap.TryTokenForKeyName("X", out token));
        Assert.Equal(SecretInputToken.LetterX, token);
        Assert.True(SecretInputMap.TryTokenForKeyName("z", out token));
        Assert.Equal(SecretInputToken.LetterZ, token);
        Assert.Equal(SecretInputToken.LetterM, SecretInputMap.TokenForCharacter('m'));
        Assert.Equal(SecretInputToken.None, SecretInputMap.TokenForCharacter('1'));
        Assert.Equal(SecretInputToken.None, SecretInputMap.TokenForCharacter('Ж'));

        Assert.False(SecretInputMap.TryTokenForKeyName("nope", out token));
        Assert.False(SecretInputMap.TryTokenForKeyName("", out token));
        Assert.False(SecretInputMap.TryTokenForKeyName(null, out token));
        Assert.Equal(12, SecretInputMap.CanonicalButtonNames.Count);
    }

    [Fact]
    public void SecretInputTokens_DescribeAndClassify()
    {
        Assert.True(SecretInputTokens.IsLetter(SecretInputToken.LetterA));
        Assert.True(SecretInputTokens.IsLetter(SecretInputToken.LetterZ));
        Assert.False(SecretInputTokens.IsLetter(SecretInputToken.Confirm));
        Assert.True(SecretInputTokens.IsButton(SecretInputToken.Up));
        Assert.True(SecretInputTokens.IsButton(SecretInputToken.ShoulderRight));
        Assert.False(SecretInputTokens.IsButton(SecretInputToken.LetterA));
        Assert.False(SecretInputTokens.IsDefined(SecretInputToken.None));
        Assert.False(SecretInputTokens.IsDefined((SecretInputToken)999));
        Assert.True(SecretInputTokens.IsDirection(SecretInputToken.Left));
        Assert.False(SecretInputTokens.IsDirection(SecretInputToken.Confirm));
        Assert.Equal('M', SecretInputTokens.LetterChar(SecretInputToken.LetterM));
        Assert.Equal('\0', SecretInputTokens.LetterChar(SecretInputToken.Up));
        Assert.Equal("↑", SecretInputTokens.Describe(SecretInputToken.Up));
        Assert.Equal("↓", SecretInputTokens.Describe(SecretInputToken.Down));
        Assert.Equal("←", SecretInputTokens.Describe(SecretInputToken.Left));
        Assert.Equal("→", SecretInputTokens.Describe(SecretInputToken.Right));
        Assert.Equal("A", SecretInputTokens.Describe(SecretInputToken.Confirm));
        Assert.Equal("B", SecretInputTokens.Describe(SecretInputToken.Cancel));
        Assert.Equal("SELECT", SecretInputTokens.Describe(SecretInputToken.Select));
        Assert.Equal("START", SecretInputTokens.Describe(SecretInputToken.Start));
        Assert.Equal("Z", SecretInputTokens.Describe(SecretInputToken.LetterZ));
        Assert.Equal("·", SecretInputTokens.Describe(SecretInputToken.None));
        Assert.True(SecretInputTokens.TryParse("↑", out SecretInputToken parsed));
        Assert.Equal(SecretInputToken.Up, parsed);
    }

    [Fact]
    public void Detector_KeyboardMappedAndGamepadNamesProduceIdenticalDetection()
    {
        var keyNames = new[]
        {
            "Up", "Up", "Down", "Down", "Left", "Right", "Left", "Right", "Enter", "Backspace",
        };
        var gamepadTokens = new[]
        {
            SecretInputToken.Up, SecretInputToken.Up, SecretInputToken.Down, SecretInputToken.Down,
            SecretInputToken.Left, SecretInputToken.Right, SecretInputToken.Left, SecretInputToken.Right,
            SecretInputToken.Confirm, SecretInputToken.Cancel,
        };

        var keyboardDetector = new SecretCodeDetector();
        var gamepadDetector = new SecretCodeDetector();
        SecretCodeDetection? keyboardDetection = null;
        SecretCodeDetection? gamepadDetection = null;
        for (int i = 0; i < keyNames.Length; i++)
        {
            Assert.True(SecretInputMap.TryTokenForKeyName(keyNames[i], out SecretInputToken mapped));
            keyboardDetection = SecretCodeTestKit.Tap(keyboardDetector, mapped, i * 0.1);
            gamepadDetection = SecretCodeTestKit.Tap(gamepadDetector, gamepadTokens[i], i * 0.1);
        }

        Assert.NotNull(keyboardDetection);
        Assert.NotNull(gamepadDetection);
        Assert.Equal(gamepadDetection!.Code.Id, keyboardDetection!.Code.Id);
        Assert.Equal(gamepadDetection.GameSeconds, keyboardDetection.GameSeconds);
        Assert.Equal(gamepadDetection.MatchedTokens, keyboardDetection.MatchedTokens);
        Assert.Equal(gamepadDetector.BufferSnapshot(), keyboardDetector.BufferSnapshot());
    }

    [Fact]
    public void InvalidInput_IsIgnoredWithoutCorruptingBuffer()
    {
        var detector = new SecretCodeDetector(
            SecretCodeTestKit.CatalogOf(SecretCodeTestKit.Sequence("alpha", SecretInputToken.Up, SecretInputToken.Down)),
            new SecretCodeDetectorOptions { BufferTimeoutSeconds = 2.0, MaxBufferEntries = 4 });

        Assert.Null(detector.Press(SecretInputToken.None, 0.0));
        Assert.Null(detector.Press((SecretInputToken)999, 0.0));
        Assert.Null(detector.Press(SecretInputToken.Up, double.NaN));
        Assert.Null(detector.Press(SecretInputToken.Up, double.PositiveInfinity));
        Assert.Null(detector.Press(SecretInputToken.Up, -1.0));
        Assert.Equal(0, detector.BufferCount);
        Assert.Empty(detector.Update(double.NaN));
        Assert.Empty(detector.Update(-5.0));

        detector.Release(SecretInputToken.Up, 0.0);
        detector.Release(SecretInputToken.LetterA, 0.0);
        detector.Release((SecretInputToken)999, 0.0);
        detector.Release(SecretInputToken.Up, double.NaN);

        for (int i = 0; i < 10; i++)
        {
            Assert.Null(detector.Press(SecretInputToken.LetterQ, 1.0 + (i * 0.01)));
        }

        Assert.Equal(4, detector.BufferCount);

        // Автоповтор зажатой кнопки не попадает в буфер.
        detector.Reset();
        Assert.Null(detector.Press(SecretInputToken.Up, 2.0));
        Assert.Null(detector.Press(SecretInputToken.Up, 2.1));
        Assert.Equal(1, detector.BufferCount);
    }

    [Fact]
    public void DetectorOptions_InvalidValuesThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SecretCodeDetector(
            options: new SecretCodeDetectorOptions { BufferTimeoutSeconds = 0.0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SecretCodeDetector(
            options: new SecretCodeDetectorOptions { BufferTimeoutSeconds = double.NaN }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SecretCodeDetector(
            options: new SecretCodeDetectorOptions { MaxBufferEntries = 2 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SecretCodeDetector(
            options: new SecretCodeDetectorOptions { MaxBufferEntries = 5000 }));
    }
}
