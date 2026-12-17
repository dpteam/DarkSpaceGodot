using System;
using System.Collections.Generic;
using DarkSpace.Core.Language;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты письменности: глифы, транскрипция, атлас, растеризация и JSON.</summary>
public sealed class AlienScriptTests
{
    [Fact]
    public void Generate_SameSeed_IsDeterministic()
    {
        AlienScript first = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienScript second = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        Assert.Equal(first.Signature(), second.Signature());
        Assert.Equal(first.Direction, second.Direction);
        Assert.Equal(first.Variants.Count, second.Variants.Count);
    }

    [Fact]
    public void Generate_DifferentSeeds_Differ()
    {
        AlienScript first = AlienScript.Generate(1UL);
        AlienScript second = AlienScript.Generate(2UL);
        Assert.NotEqual(first.Signature(), second.Signature());
    }

    [Fact]
    public void Variants_CountIsThreeToFiveWithDefinedStyles()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        Assert.InRange(script.Variants.Count, 3, 5);
        var indices = new HashSet<int>();
        foreach (AlienScriptVariant variant in script.Variants)
        {
            Assert.True(indices.Add(variant.Index));
            Assert.True(Enum.IsDefined(variant.Style));
            Assert.False(string.IsNullOrWhiteSpace(variant.Name));
            Assert.InRange(variant.StrokeWidth, 0.02f, 0.3f);
        }
    }

    [Fact]
    public void Glyphs_KeysAreUniqueAndCoverPhonemesAndLetters()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (AlienGlyph glyph in script.Glyphs)
        {
            Assert.True(keys.Add(glyph.Key), $"Повторный ключ глифа: {glyph.Key}");
        }

        foreach (AlienPhoneme phoneme in AlienPhonemeCatalog.Consonants)
        {
            Assert.Contains("p:" + phoneme.Code, keys);
        }

        foreach (AlienPhoneme phoneme in AlienPhonemeCatalog.Vowels)
        {
            Assert.Contains("v:" + phoneme.Code, keys);
            Assert.Contains("v:" + phoneme.Code + ":", keys);
        }

        for (char letter = 'a'; letter <= 'z'; letter++)
        {
            Assert.Contains("l:" + letter, keys);
        }
    }

    [Fact]
    public void Glyphs_AreNonEmptyFiniteAndUniquePerVariant()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        for (int variantIndex = 0; variantIndex < script.Variants.Count; variantIndex++)
        {
            var signatures = new HashSet<string>(StringComparer.Ordinal);
            foreach (AlienGlyph glyph in script.VariantGlyphs[variantIndex])
            {
                Assert.False(glyph.IsEmpty, $"Пустой глиф: {glyph.Key}");
                Assert.True(glyph.IsFinite, $"Нечисловые координаты: {glyph.Key}");
                Assert.True(glyph.Advance > 0f);
                Assert.True(signatures.Add(glyph.Signature()), $"Одинаковые пути глифов: {glyph.Key}");
            }

            Assert.Equal(script.Glyphs.Count, script.VariantGlyphs[variantIndex].Count);
        }
    }

    [Fact]
    public void VariantGlyphs_DifferFromPrimary()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienGlyph primary = script.RequireGlyph("p:K", 0);
        AlienGlyph alternate = script.RequireGlyph("p:K", 1);
        Assert.NotEqual(primary.Signature(), alternate.Signature());
    }

    [Fact]
    public void GlyphsFor_Word_ReturnsGlyphPerPhoneme()
    {
        AlienLanguage language = AlienLanguageTestKit.SampleLanguage();
        string word = language.Lexicon.Word("voice");
        IReadOnlyList<AlienGlyph> glyphs = language.Script.GlyphsFor(word);
        Assert.NotEmpty(glyphs);
        Assert.Equal(language.Phonology.Decode(word).Count, glyphs.Count);
        foreach (AlienGlyph glyph in glyphs)
        {
            Assert.NotNull(language.Script.FindGlyph(glyph.Key));
        }
    }

    [Fact]
    public void GlyphsFor_LongVowel_UsesLengthGlyph()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienGlyph glyph = script.GlyphsFor("aa")[0];
        Assert.Equal("v:AA:", glyph.Key);
    }

    [Fact]
    public void GlyphsFor_UnsupportedCharacter_ThrowsTypedError()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienLanguageException error = Assert.Throws<AlienLanguageException>(
            () => script.GlyphsFor("ka#ta"));
        Assert.Equal(AlienErrorCode.UnsupportedCharacter, error.Code);
    }

    [Fact]
    public void GlyphsFor_Empty_ThrowsTypedError()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienLanguageException error = Assert.Throws<AlienLanguageException>(() => script.GlyphsFor(" "));
        Assert.Equal(AlienErrorCode.EmptyText, error.Code);
    }

    [Fact]
    public void Transcribe_MultiWordText_BuildsRowsAndWords()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienTranscription transcription = script.Transcribe("ka ta\nmu");
        Assert.Equal(2, transcription.Rows.Count);
        Assert.Equal(3, transcription.WordCount);
        Assert.True(transcription.GlyphCount >= 6);
        Assert.Equal(2, transcription.Rows[0].Words.Count);
        Assert.Single(transcription.Rows[1].Words);
    }

    [Fact]
    public void Transcribe_Empty_Throws()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienLanguageException error = Assert.Throws<AlienLanguageException>(
            () => script.Transcribe("   "));
        Assert.Equal(AlienErrorCode.EmptyText, error.Code);
    }

    [Fact]
    public void Transcribe_LeftToRight_VisualOrderMatchesLogical()
    {
        AlienScript script = AlienLanguageTestKit.ScriptWithDirection(AlienScriptDirection.LeftToRight);
        AlienTranscription transcription = script.Transcribe("ka ta mu");
        Assert.Equal(transcription.LogicalGlyphKeys, transcription.VisualGlyphKeys);
        Assert.Equal(0, transcription.Rows[0].VisualLineIndex);
    }

    [Fact]
    public void Transcribe_RightToLeft_ReversesEachRow()
    {
        AlienScript script = AlienLanguageTestKit.ScriptWithDirection(AlienScriptDirection.RightToLeft);
        AlienTranscription transcription = script.Transcribe("ka ta");
        Assert.Single(transcription.Rows);
        IReadOnlyList<string> logical = transcription.Rows[0].GlyphKeys;
        IReadOnlyList<string> visual = transcription.VisualGlyphKeys;
        Assert.Equal(logical.Count, visual.Count);
        for (int i = 0; i < logical.Count; i++)
        {
            Assert.Equal(logical[logical.Count - 1 - i], visual[i]);
        }
    }

    [Fact]
    public void Transcribe_Vertical_ColumnsGoRightToLeft()
    {
        AlienScript script = AlienLanguageTestKit.ScriptWithDirection(AlienScriptDirection.VerticalTopDown);
        AlienTranscription transcription = script.Transcribe("ka\nta\nmu");
        Assert.Equal(3, transcription.Rows.Count);
        Assert.Equal(2, transcription.Rows[0].VisualLineIndex);
        Assert.Equal(0, transcription.Rows[2].VisualLineIndex);
        Assert.Equal(
            transcription.Rows[2].GlyphKeys,
            transcription.VisualGlyphKeys.Take(transcription.Rows[2].GlyphCount));
    }

    [Fact]
    public void Atlas_ContainsEveryGlyphWithNonEmptyBitmaps()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienGlyphAtlas atlas = script.BuildAtlas(new AlienAtlasOptions(16, 16, AlienBitmapFormat.Alpha8));
        Assert.Equal(script.Glyphs.Count, atlas.Count);
        Assert.Equal(script.Glyphs.Count, atlas.Entries.Count);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (AlienAtlasEntry entry in atlas.Entries)
        {
            Assert.True(keys.Add(entry.GlyphKey));
            Assert.False(entry.IsEmpty, $"Пустая ячейка атласа: {entry.GlyphKey}");
            Assert.True(entry.AdvancePx > 0f);
        }
    }

    [Fact]
    public void Atlas_CellsAreInsideAtlasAndDoNotOverlap()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienGlyphAtlas atlas = script.BuildAtlas(new AlienAtlasOptions(12, 8, AlienBitmapFormat.Alpha8));
        var positions = new HashSet<(int, int)>();
        foreach (AlienAtlasEntry entry in atlas.Entries)
        {
            Assert.True(entry.X >= 0 && entry.Y >= 0);
            Assert.True(entry.X + entry.Width <= atlas.Width);
            Assert.True(entry.Y + entry.Height <= atlas.Height);
            Assert.True(positions.Add((entry.X, entry.Y)));
            Assert.Equal(12, entry.Width);
            Assert.Equal(12, entry.Height);
        }

        Assert.Equal(atlas.Width * atlas.Height, atlas.Pixels.Length);
    }

    [Fact]
    public void Atlas_BinaryFormatContainsOnlyZeroOr255()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienGlyphAtlas atlas = script.BuildAtlas(new AlienAtlasOptions(8, 8, AlienBitmapFormat.Binary));
        foreach (byte pixel in atlas.Pixels)
        {
            Assert.True(pixel is 0 or 255);
        }
    }

    [Fact]
    public void Atlas_IsDeterministic()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienGlyphAtlas first = script.BuildAtlas();
        AlienGlyphAtlas second = script.BuildAtlas();
        Assert.Equal(first.Checksum(), second.Checksum());
        Assert.Equal(first.Signature(), second.Signature());
    }

    [Fact]
    public void Atlas_CellSizeNormalizesToSupportedSizes()
    {
        Assert.Equal(8, AlienAtlasOptions.NormalizeCellSize(7));
        Assert.Equal(12, AlienAtlasOptions.NormalizeCellSize(13));
        Assert.Equal(16, AlienAtlasOptions.NormalizeCellSize(19));
        Assert.Equal(24, AlienAtlasOptions.NormalizeCellSize(22));
        Assert.Equal(8, new AlienAtlasOptions(9, 2).Normalize().CellSize);
        Assert.Equal(4, new AlienAtlasOptions(16, 1).Normalize().Columns);
    }

    [Fact]
    public void Rasterizer_ProducesInkAndRespectsCellSize()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienGlyph glyph = script.RequireGlyph("p:K");
        AlienGlyphBitmap bitmap = AlienGlyphRasterizer.Rasterize(glyph, 12, AlienBitmapFormat.Alpha8);
        Assert.Equal(12, bitmap.Width);
        Assert.Equal(12, bitmap.Height);
        Assert.False(bitmap.IsEmpty);
        Assert.True(bitmap.InkCoverage > 0f);
        Assert.True(bitmap.InkCoverage < 1f);
        Assert.True(bitmap.GetPixel(0, 0) >= 0);
        Assert.Equal(0, bitmap.GetPixel(-1, 0));
    }

    [Fact]
    public void SaveState_RoundTripsScriptExactly()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        string json = AlienScriptSaveState.ToJson(script);
        AlienScriptSaveState state = AlienScriptSaveState.FromJson(json);
        AlienScript restored = state.ToScript();
        Assert.Equal(script.Signature(), restored.Signature());
        Assert.Equal(script.Direction, restored.Direction);
        Assert.Equal(script.Variants.Count, restored.Variants.Count);
        Assert.Equal(script.Glyphs.Count, restored.Glyphs.Count);
    }

    [Fact]
    public void SaveState_TryFromJson_RejectsGarbage()
    {
        Assert.False(AlienScriptSaveState.TryFromJson("{not json", out _));
        Assert.False(AlienScriptSaveState.TryFromJson(string.Empty, out _));
        Assert.False(AlienScriptSaveState.TryFromJson("null", out _));
    }

    [Fact]
    public void SaveState_WrongSchema_IsRejected()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        string json = AlienScriptSaveState.ToJson(script)
            .Replace("\"schemaVersion\":1", "\"schemaVersion\":2", StringComparison.Ordinal);
        Assert.False(AlienScriptSaveState.TryFromJson(json, out _));
        AlienScriptSaveState state = AlienScriptSaveState.Capture(script);
        state.SchemaVersion = 99;
        AlienLanguageException error = Assert.Throws<AlienLanguageException>(() => state.Validate());
        Assert.Equal(AlienErrorCode.InvalidSchema, error.Code);
    }

    [Fact]
    public void SaveState_DetectsDuplicateGlyph()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienScriptSaveState state = AlienScriptSaveState.Capture(script);
        state.Glyphs.Add(state.Glyphs[0]);
        AlienLanguageException error = Assert.Throws<AlienLanguageException>(() => state.Validate());
        Assert.Equal(AlienErrorCode.CorruptData, error.Code);
    }

    [Fact]
    public void SaveState_DetectsNaNAndEmptyPath()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienScriptSaveState state = AlienScriptSaveState.Capture(script);
        state.Glyphs[0].Path[0].X1 = float.NaN;
        Assert.Throws<AlienLanguageException>(() => state.Validate());

        AlienScriptSaveState second = AlienScriptSaveState.Capture(script);
        second.Glyphs[0].Path.Clear();
        Assert.Throws<AlienLanguageException>(() => second.Validate());
    }

    [Fact]
    public void SaveState_ClampsOutOfRangeValues()
    {
        AlienScript script = AlienScript.Generate(AlienLanguageTestKit.LanguageSeed);
        AlienScriptSaveState state = AlienScriptSaveState.Capture(script);
        state.Glyphs[0].Advance = 99f;
        state.Glyphs[0].Path[0].X1 = 5f;
        state.Glyphs[0].Path[0].Y1 = -3f;
        string json = state.ToJson();
        AlienScript restored = AlienScriptSaveState.FromJson(json).ToScript();
        Assert.Equal(2f, restored.Glyphs[0].Advance);
        Assert.Equal(1f, restored.Glyphs[0].Path[0].X1);
        Assert.Equal(0f, restored.Glyphs[0].Path[0].Y1);
    }

    [Fact]
    public void SaveState_MissingGlyphs_ThrowsTypedError()
    {
        AlienLanguageException error = Assert.Throws<AlienLanguageException>(
            () => AlienScriptSaveState.FromJson("{\"schemaVersion\":1}"));
        Assert.Equal(AlienErrorCode.CorruptData, error.Code);
    }
}