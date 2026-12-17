using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Audio.Tts;
using DarkSpace.Core.Data;
using DarkSpace.Core.Language;
using DarkSpace.Core.Network;
using DarkSpace.Core.Simulation;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты Phase 1 для UI-контрактов: векторная раскладка глифов (границы, направления,
/// детерминизм), привязка голоса к TTS, исходники автономной панели AlienLanguagePanel
/// (не подключена к сценам) и неизменность существующего golden-сценария симуляции.
/// </summary>
public sealed class AlienLanguageUiTests
{
    private const ulong GoldenSeed = 0x51A7UL;
    private const double GoldenDt = 1.0 / 60.0;
    private const int GoldenTicks = 660;
    private const string EliteGolden = "7dcd98483024acca53c1909444a0bf5726ab80e889b3599d93ba8b4f6b66a8ee";

    [Fact]
    public void LayoutWord_EachDirection_ProducesFiniteBoundedOrderedStrokes()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        foreach (AlienScriptDirection direction in Enum.GetValues<AlienScriptDirection>())
        {
            AlienScript script = AlienLanguageTestKit.ScriptWithDirection(direction);
            AlienWordLayout layout = AlienScriptLayout.LayoutWord(script, "kata", 0, 12f, 24f, 32f);
            Assert.Equal("kata", layout.Word);
            Assert.Equal(direction, layout.Direction);
            Assert.Equal(0, layout.VariantIndex);
            Assert.Equal(12f, layout.OriginX);
            Assert.Equal(24f, layout.OriginY);
            Assert.Equal(32f, layout.SizePx);
            Assert.True(layout.WidthPx > 0f);
            Assert.True(layout.HeightPx > 0f);
            Assert.NotEmpty(layout.Glyphs);
            Assert.Equal(script.GlyphsFor("kata").Count, layout.Glyphs.Count);
            AssertBounded(layout);

            for (int index = 0; index < layout.Glyphs.Count; index++)
            {
                AlienGlyphPlacement glyph = layout.Glyphs[index];
                Assert.Equal(index, glyph.Index);
                Assert.Equal(32f, glyph.SizePx);
                Assert.True(glyph.AdvancePx > 0f);
                Assert.True(glyph.StrokeWidthPx > 0f);
                Assert.NotEmpty(glyph.Strokes);
                Assert.InRange(glyph.X, layout.OriginX - 0.01f, layout.OriginX + layout.WidthPx + 0.01f);
                if (direction == AlienScriptDirection.VerticalTopDown)
                {
                    Assert.Equal(layout.OriginX, glyph.X);
                    Assert.InRange(glyph.Y, layout.OriginY - 0.01f, layout.OriginY + layout.HeightPx + 0.01f);
                    if (index > 0)
                    {
                        Assert.True(glyph.Y > layout.Glyphs[index - 1].Y);
                    }
                }
                else
                {
                    Assert.Equal(layout.OriginY, glyph.Y);
                }
            }

            if (direction == AlienScriptDirection.LeftToRight)
            {
                for (int index = 1; index < layout.Glyphs.Count; index++)
                {
                    Assert.True(layout.Glyphs[index].X > layout.Glyphs[index - 1].X);
                }
            }
            else if (direction == AlienScriptDirection.RightToLeft)
            {
                Assert.True(layout.Glyphs[0].X > layout.Glyphs[layout.Glyphs.Count - 1].X);
                for (int index = 1; index < layout.Glyphs.Count; index++)
                {
                    Assert.True(layout.Glyphs[index].X < layout.Glyphs[index - 1].X);
                }
            }

            AlienWordLayout second = AlienScriptLayout.LayoutWord(script, "kata", 0, 12f, 24f, 32f);
            Assert.Equal(layout.Signature(), second.Signature());
        }

        // Сид языка тоже даёт конечную раскладку своего слова.
        AlienWordLayout sample = AlienScriptLayout.LayoutWord(
            language.Script,
            language.Lexicon.Word("voice"),
            0,
            0f,
            0f,
            24f);
        AssertBounded(sample);
    }

    [Fact]
    public void LayoutWord_EveryRootInSampleLanguage_IsFiniteAndBounded()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        int variants = language.Script.Variants.Count;
        foreach (AlienRoot root in language.Lexicon.Roots)
        {
            for (int variant = 0; variant < variants; variant++)
            {
                AlienWordLayout layout = AlienScriptLayout.LayoutWord(language.Script, root.Form, variant, 3f, 5f, 20f);
                Assert.NotEmpty(layout.Glyphs);
                AssertBounded(layout);
            }
        }
    }

    [Fact]
    public void LayoutWord_VariantAndStyleChangeStrokes()
    {
        AlienScript dotScript = FindScriptWithStyle(AlienGlyphStyle.DotMatrix, out int dotVariant);
        AlienWordLayout dotLayout = AlienScriptLayout.LayoutWord(dotScript, "kata", dotVariant, 0f, 0f, 28f);
        AssertBounded(dotLayout);
        bool hasDot = false;
        foreach (AlienGlyphPlacement glyph in dotLayout.Glyphs)
        {
            foreach (AlienViewStroke stroke in glyph.Strokes)
            {
                if (stroke.IsDot)
                {
                    hasDot = true;
                    Assert.Single(stroke.Points);
                    Assert.True(stroke.RadiusPx > 0f);
                }
            }
        }

        Assert.True(hasDot, "Точечный стиль должен давать хотя бы одну точку.");

        AlienScript flowScript = FindScriptWithStyle(AlienGlyphStyle.Flowing, out int flowVariant);
        AlienWordLayout flowLayout = AlienScriptLayout.LayoutWord(flowScript, "kata", flowVariant, 0f, 0f, 28f);
        AssertBounded(flowLayout);
        bool hasCurve = false;
        foreach (AlienGlyphPlacement glyph in flowLayout.Glyphs)
        {
            foreach (AlienViewStroke stroke in glyph.Strokes)
            {
                if (!stroke.IsDot && stroke.Points.Count > 2)
                {
                    hasCurve = true;
                    Assert.Equal(AlienScriptLayout.CurveSteps + 1, stroke.Points.Count);
                }
            }
        }

        Assert.True(hasCurve, "Потоковый стиль должен сэмплировать кривые Безье.");

        AlienScript script = AlienLanguageTestKit.ScriptWithDirection(AlienScriptDirection.LeftToRight);
        AlienWordLayout primary = AlienScriptLayout.LayoutWord(script, "kata", 0, 0f, 0f, 24f);
        AlienWordLayout alternate = AlienScriptLayout.LayoutWord(script, "kata", 1, 0f, 0f, 24f);
        Assert.NotEqual(primary.Signature(), alternate.Signature());
    }

    [Fact]
    public void LayoutWord_InvalidInput_ThrowsTypedErrors()
    {
        AlienScript script = AlienLanguageTestKit.ScriptWithDirection(AlienScriptDirection.LeftToRight);
        Assert.Throws<ArgumentNullException>(() => AlienScriptLayout.LayoutWord(null!, "ka"));
        Assert.Equal(
            AlienErrorCode.EmptyText,
            Assert.Throws<AlienLanguageException>(() => AlienScriptLayout.LayoutWord(script, "   ")).Code);
        Assert.Equal(
            AlienErrorCode.InvalidWord,
            Assert.Throws<AlienLanguageException>(() => AlienScriptLayout.LayoutWord(script, "ka ta")).Code);
        Assert.Equal(
            AlienErrorCode.UnsupportedCharacter,
            Assert.Throws<AlienLanguageException>(() => AlienScriptLayout.LayoutWord(script, "ka#ta")).Code);
        Assert.Equal(
            AlienErrorCode.InvalidParameter,
            Assert.Throws<AlienLanguageException>(() => AlienScriptLayout.LayoutWord(script, "ka", 99)).Code);
        Assert.Equal(
            AlienErrorCode.InvalidParameter,
            Assert.Throws<AlienLanguageException>(() => AlienScriptLayout.LayoutWord(script, "ka", 0, 0f, 0f, 0f)).Code);
        Assert.Equal(
            AlienErrorCode.InvalidParameter,
            Assert.Throws<AlienLanguageException>(() => AlienScriptLayout.LayoutWord(script, "ka", 0, 0f, 0f, float.NaN)).Code);
        Assert.Equal(
            AlienErrorCode.InvalidParameter,
            Assert.Throws<AlienLanguageException>(() => AlienScriptLayout.LayoutWord(script, "ka", 0, float.NaN, 0f, 24f)).Code);
    }

    [Fact]
    public void LayoutText_MultiWordAndMultiline_RespectsDirectionAndBounds()
    {
        AlienScript ltr = AlienLanguageTestKit.ScriptWithDirection(AlienScriptDirection.LeftToRight);
        AlienTextLayout ltrLayout = AlienScriptLayout.LayoutText(ltr, "ka ta", 0, 10f, 20f, 24f);
        Assert.Single(ltrLayout.Lines);
        Assert.Equal(2, ltrLayout.Words.Count);
        Assert.True(ltrLayout.Words[0].OriginX < ltrLayout.Words[1].OriginX);
        Assert.True(ltrLayout.WidthPx > ltrLayout.Words[0].WidthPx);
        Assert.True(ltrLayout.HeightPx > 0f);
        AssertBounded(ltrLayout);
        Assert.Equal(ltrLayout.Signature(), AlienScriptLayout.LayoutText(ltr, "ka ta", 0, 10f, 20f, 24f).Signature());

        AlienTextLayout multiline = AlienScriptLayout.LayoutText(ltr, "ka ta\nmu", 0, 0f, 0f, 24f);
        Assert.Equal(2, multiline.Lines.Count);
        Assert.Equal(3, multiline.Words.Count);
        Assert.True(multiline.Lines[1].Y > multiline.Lines[0].Y);
        Assert.True(multiline.HeightPx > multiline.Lines[0].HeightPx);
        Assert.Equal(0, multiline.Lines[0].VisualLineIndex);
        Assert.Equal(1, multiline.Lines[1].VisualLineIndex);
        AssertBounded(multiline);

        AlienScript rtl = AlienLanguageTestKit.ScriptWithDirection(AlienScriptDirection.RightToLeft);
        AlienTextLayout rtlLayout = AlienScriptLayout.LayoutText(rtl, "ka ta", 0, 10f, 20f, 24f);
        Assert.Equal(2, rtlLayout.Words.Count);
        Assert.True(rtlLayout.Words[0].OriginX > rtlLayout.Words[1].OriginX);
        Assert.True(rtlLayout.Words[0].OriginX < rtlLayout.OriginX + rtlLayout.WidthPx + 0.01f);
        AssertBounded(rtlLayout);

        AlienScript vertical = AlienLanguageTestKit.ScriptWithDirection(AlienScriptDirection.VerticalTopDown);
        AlienTextLayout verticalLayout = AlienScriptLayout.LayoutText(vertical, "ka\nta", 0, 5f, 7f, 24f);
        Assert.Equal(2, verticalLayout.Lines.Count);
        Assert.Equal(1, verticalLayout.Lines[0].VisualLineIndex);
        Assert.Equal(0, verticalLayout.Lines[1].VisualLineIndex);
        Assert.True(verticalLayout.Lines[0].X > verticalLayout.Lines[1].X);
        Assert.Equal(verticalLayout.Lines[0].X, verticalLayout.Words[0].OriginX);
        Assert.True(verticalLayout.Words[0].Glyphs[1].Y > verticalLayout.Words[0].Glyphs[0].Y);
        AssertBounded(verticalLayout);
    }

    [Fact]
    public void LayoutText_InvalidInput_ThrowsTypedErrors()
    {
        AlienScript script = AlienLanguageTestKit.ScriptWithDirection(AlienScriptDirection.LeftToRight);
        Assert.Throws<ArgumentNullException>(() => AlienScriptLayout.LayoutText(null!, "ka"));
        Assert.Equal(
            AlienErrorCode.EmptyText,
            Assert.Throws<AlienLanguageException>(() => AlienScriptLayout.LayoutText(script, "  \n ")).Code);
        Assert.Equal(
            AlienErrorCode.InvalidParameter,
            Assert.Throws<AlienLanguageException>(() => AlienScriptLayout.LayoutText(script, "ka", 0, 0f, 0f, 24f, -1f)).Code);
        Assert.Equal(
            AlienErrorCode.InvalidParameter,
            Assert.Throws<AlienLanguageException>(() => AlienScriptLayout.LayoutText(script, "ka", 0, 0f, 0f, 24f, 0.4f, float.NaN)).Code);
        Assert.Equal(
            AlienErrorCode.UnsupportedCharacter,
            Assert.Throws<AlienLanguageException>(() => AlienScriptLayout.LayoutText(script, "ka ###")).Code);
    }

    [Fact]
    public void VoiceBinding_BindsLanguageProfileToTtsRequests()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        AlienVoiceBinding binding = AlienVoiceBinding.FromLanguage(language);
        binding.Validate();
        Assert.Equal(language.Seed, binding.LanguageSeed);
        Assert.Equal(language.Voice.Character, binding.Voice.Character);
        Assert.Equal(language.Voice.PitchHz, binding.Voice.PitchHz);
        Assert.Equal("alien_" + language.Voice.Character, binding.TtsProfile.Id);
        Assert.Equal(language.Voice.PitchHz, binding.TtsProfile.BasePitchHz);
        Assert.Equal(language.Voice.Speed, binding.TtsProfile.Speed);

        AlienVoiceBinding second = AlienVoiceBinding.FromLanguage(language);
        Assert.Equal(binding.Signature(), second.Signature());
        Assert.Equal(binding.TtsProfile.ToJson(), second.TtsProfile.ToJson());

        AlienPhrasebook book = AlienPhrasebook.Generate(language);
        AlienPhrasebookEntry question = book.Require("trade.price");
        SpeechRequest questionRequest = binding.CreateRequest(question);
        Assert.Equal(question.Phonemes, questionRequest.Phonemes);
        Assert.Equal(SpeechLanguage.PhonemeCodes, questionRequest.Language);
        Assert.Equal(language.Seed, questionRequest.Seed);
        Assert.Same(binding.TtsProfile, questionRequest.Profile);
        Assert.Equal(IntonationMode.Question, questionRequest.Intonation);
        Assert.Equal(
            language.Voice.Speak(question.Alien + "?").EstimatedDurationMs,
            binding.EstimateDurationMs(question.Alien + "?"));

        AlienPhrasebookEntry statement = book.Require("ui.hello");
        SpeechRequest statementRequest = binding.CreateRequest(statement);
        Assert.Equal(statement.Phonemes, statementRequest.Phonemes);
        Assert.Equal(IntonationMode.Statement, statementRequest.Intonation);
        Assert.False(string.IsNullOrWhiteSpace(binding.Describe()));
        Assert.Contains("Гц", binding.Describe(), StringComparison.Ordinal);
        Assert.Contains("темп", binding.Describe(), StringComparison.Ordinal);

        Assert.Throws<ArgumentNullException>(() => AlienVoiceBinding.FromLanguage(null!));
        Assert.Throws<ArgumentNullException>(() => AlienVoiceBinding.FromProfile(null!));
        Assert.Throws<ArgumentNullException>(() => binding.CreateRequest((AlienPhrasebookEntry)null!));
        Assert.Throws<AlienLanguageException>(() => binding.CreateRequest("###"));
    }

    [Fact]
    public void AlienLanguagePanel_IsStandaloneDrawnAndSupportsAllInputDevices()
    {
        string root = AlienLanguageTestKit.FindRepositoryRoot();
        string panelPath = Path.Combine(root, "src", "UI", "Gameplay", "AlienLanguagePanel.cs");
        Assert.True(File.Exists(panelPath), "Не найден src/UI/Gameplay/AlienLanguagePanel.cs.");
        string panel = File.ReadAllText(panelPath);
        string[] required =
        {
            "class AlienLanguagePanel : Control",
            "DesignWidth = 640f",
            "DesignHeight = 480f",
            "override void _Draw()",
            "AlienScriptLayout",
            "DrawPolyline",
            "DrawCircle",
            "AlienPhrasebook",
            "AlienLanguageLearning",
            "AlienVoiceBinding",
            "InputEventKey",
            "InputEventMouseButton",
            "InputEventJoypadButton",
            "InputEventJoypadMotion",
            "MouseButton.WheelUp",
            "MouseButton.WheelDown",
            "MouseButton.Right",
            "HandleKey(",
            "HandleMouseButton(",
            "HandleJoyButton(",
            "HandleJoyAxis(",
            "CycleTranslatorTier(",
            "CycleGlyphVariant(",
            "Configure(",
        };
        foreach (string token in required)
        {
            Assert.Contains(token, panel, StringComparison.Ordinal);
        }

        string[] forbidden =
        {
            "res://",
            "PackedScene",
            "GD.Print",
            "Console.WriteLine",
            "System.Random",
            "new Random(",
            "DateTime",
            "GetHashCode",
            "Load<",
        };
        foreach (string token in forbidden)
        {
            Assert.DoesNotContain(token, panel, StringComparison.Ordinal);
        }

        // Панель не подключена к сценам и другим модулям: единственное упоминание — её файл.
        var references = new List<string>();
        string sourceRoot = Path.Combine(root, "src");
        foreach (string file in Directory.GetFiles(sourceRoot, "*.cs", SearchOption.AllDirectories))
        {
            if (string.Equals(Path.GetFullPath(file), Path.GetFullPath(panelPath), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string text = File.ReadAllText(file);
            if (text.Contains("AlienLanguagePanel", StringComparison.Ordinal))
            {
                references.Add(file);
            }
        }

        Assert.Empty(references);
    }

    [Fact]
    public void ExistingGoldenSimulationSnapshot_IsUnchanged()
    {
        ReplayResult result = SimulationReplay.Run(GoldenSeed, GoldenDt, GoldenTicks, FlightScript());
        Assert.Equal(EliteGolden, result.SnapshotHash);
    }

    private static ReplayCommand[] FlightScript() => new[]
    {
        new ReplayCommand(0, new MoveCommand(1, 0, 0.6, 0.0)),
        new ReplayCommand(60, new RotateCommand(1, 1, 0.4, 0.0, 0.25)),
        new ReplayCommand(180, new RotateCommand(1, 2, 0.0, 0.0, 0.0)),
        new ReplayCommand(300, new MoveCommand(1, 3, -0.6, 0.0)),
        new ReplayCommand(600, new MoveCommand(1, 4, 0.0, 0.0)),
    };

    private static void AssertBounded(AlienWordLayout layout)
    {
        AssertFinite(layout.BoundsMinX, layout.BoundsMinY, layout.BoundsMaxX, layout.BoundsMaxY);
        Assert.True(layout.BoundsMaxX >= layout.BoundsMinX);
        Assert.True(layout.BoundsMaxY >= layout.BoundsMinY);
        foreach (AlienGlyphPlacement glyph in layout.Glyphs)
        {
            AssertFinite(glyph.BoundsMinX, glyph.BoundsMinY, glyph.BoundsMaxX, glyph.BoundsMaxY);
            Assert.True(glyph.BoundsMinX >= layout.BoundsMinX - 0.01f);
            Assert.True(glyph.BoundsMinY >= layout.BoundsMinY - 0.01f);
            Assert.True(glyph.BoundsMaxX <= layout.BoundsMaxX + 0.01f);
            Assert.True(glyph.BoundsMaxY <= layout.BoundsMaxY + 0.01f);
            Assert.NotEmpty(glyph.Strokes);
            foreach (AlienViewStroke stroke in glyph.Strokes)
            {
                Assert.True(stroke.IsFinite);
                Assert.NotEmpty(stroke.Points);
                if (stroke.IsDot)
                {
                    Assert.Single(stroke.Points);
                    Assert.True(stroke.RadiusPx > 0f);
                }
                else
                {
                    Assert.True(stroke.Points.Count >= 2);
                    Assert.True(stroke.WidthPx > 0f);
                }

                foreach (AlienViewPoint point in stroke.Points)
                {
                    Assert.InRange(point.X, glyph.BoundsMinX - 0.01f, glyph.BoundsMaxX + 0.01f);
                    Assert.InRange(point.Y, glyph.BoundsMinY - 0.01f, glyph.BoundsMaxY + 0.01f);
                    Assert.InRange(point.X, layout.BoundsMinX - 0.01f, layout.BoundsMaxX + 0.01f);
                    Assert.InRange(point.Y, layout.BoundsMinY - 0.01f, layout.BoundsMaxY + 0.01f);
                }
            }
        }
    }

    private static void AssertBounded(AlienTextLayout layout)
    {
        AssertFinite(layout.BoundsMinX, layout.BoundsMinY, layout.BoundsMaxX, layout.BoundsMaxY);
        Assert.True(layout.BoundsMaxX >= layout.BoundsMinX);
        Assert.True(layout.BoundsMaxY >= layout.BoundsMinY);
        foreach (AlienTextLineLayout line in layout.Lines)
        {
            AssertFinite(line.BoundsMinX, line.BoundsMinY, line.BoundsMaxX, line.BoundsMaxY);
            Assert.True(line.BoundsMinX >= layout.BoundsMinX - 0.01f);
            Assert.True(line.BoundsMinY >= layout.BoundsMinY - 0.01f);
            Assert.True(line.BoundsMaxX <= layout.BoundsMaxX + 0.01f);
            Assert.True(line.BoundsMaxY <= layout.BoundsMaxY + 0.01f);
            Assert.NotEmpty(line.Words);
            foreach (AlienWordLayout word in line.Words)
            {
                AssertBounded(word);
                Assert.True(word.BoundsMinX >= line.BoundsMinX - 0.01f);
                Assert.True(word.BoundsMinY >= line.BoundsMinY - 0.01f);
                Assert.True(word.BoundsMaxX <= line.BoundsMaxX + 0.01f);
                Assert.True(word.BoundsMaxY <= line.BoundsMaxY + 0.01f);
                Assert.True(word.BoundsMinX >= layout.BoundsMinX - 0.01f);
                Assert.True(word.BoundsMaxX <= layout.BoundsMaxX + 0.01f);
                Assert.True(word.BoundsMinY >= layout.BoundsMinY - 0.01f);
                Assert.True(word.BoundsMaxY <= layout.BoundsMaxY + 0.01f);
            }
        }
    }

    private static void AssertFinite(float minX, float minY, float maxX, float maxY)
    {
        Assert.True(float.IsFinite(minX));
        Assert.True(float.IsFinite(minY));
        Assert.True(float.IsFinite(maxX));
        Assert.True(float.IsFinite(maxY));
    }

    private static AlienScript FindScriptWithStyle(AlienGlyphStyle style, out int variantIndex)
    {
        for (ulong seed = 1; seed <= 128; seed++)
        {
            AlienScript script = AlienScript.Generate(seed);
            for (int index = 0; index < script.Variants.Count; index++)
            {
                if (script.Variants[index].Style == style)
                {
                    variantIndex = index;
                    return script;
                }
            }
        }

        throw new InvalidOperationException($"Не найдено письмо со стилем {style}.");
    }
}
