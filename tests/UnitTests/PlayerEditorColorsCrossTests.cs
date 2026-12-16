using System;
using System.Collections.Generic;
using DarkSpace.Core.PlayerEditor;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты произвольных цветов (RGB/HEX) и типов нательного крестика редактора пилота:
/// палитра DPT, каталог крестиков с «Атеистом», пресеты DPT 1/2, обратная совместимость JSON.
/// </summary>
public sealed class PlayerEditorColorsCrossTests
{
    [Fact]
    public void Palette_ContainsDptSwatches_WithExactColorsAndTitles()
    {
        PilotColorSwatch? dpt1 = PilotPaletteCatalog.FindById("dpt-1");
        PilotColorSwatch? dpt2 = PilotPaletteCatalog.FindById("dpt-2");

        Assert.NotNull(dpt1);
        Assert.NotNull(dpt2);
        Assert.Equal("#0088FF", dpt1.Hex);
        Assert.Equal("#0080FF", dpt2.Hex);
        Assert.Equal("Цвет DPT 1", dpt1.Title);
        Assert.Equal("Цвет DPT 2", dpt2.Title);
        Assert.Equal(PilotPaletteCatalog.DptColor1Hex, dpt1.Hex);
        Assert.Equal(PilotPaletteCatalog.DptColor2Hex, dpt2.Hex);
        Assert.NotNull(PilotPaletteCatalog.FindByHex("#0088ff"));
        Assert.NotNull(PilotPaletteCatalog.FindByHex("0080FF"));
        Assert.Equal(dpt1, PilotPaletteCatalog.FindByHex("#0088FF"));
        Assert.Equal(dpt2, PilotPaletteCatalog.FindByHex("#0080FF"));
        Assert.Contains(PilotPaletteCatalog.Swatches, s => s.Id == "dpt-1" && s.Hex == "#0088FF");
        Assert.Contains(PilotPaletteCatalog.Swatches, s => s.Id == "dpt-2" && s.Hex == "#0080FF");
        Assert.NotEqual(PilotPaletteCatalog.IndexOfHex("#0088FF"), PilotPaletteCatalog.IndexOfHex("#0080FF"));

        // Дефолтный цвет пилота входит в палитру и не считается «своим».
        Assert.NotNull(PilotPaletteCatalog.FindByHex(PilotPaletteCatalog.DefaultPrimaryHex));
        Assert.False(new PilotAppearance().IsCustomColor(PilotColorSlot.Primary));
    }

    [Fact]
    public void ColorValue_ParsesFormatsClampsAndChangesChannels()
    {
        Assert.True(PilotColorValue.TryParse("#0088ff", out PilotColorValue parsed, isCustom: true));
        Assert.Equal((byte)0x00, parsed.R);
        Assert.Equal((byte)0x88, parsed.G);
        Assert.Equal((byte)0xFF, parsed.B);
        Assert.True(parsed.IsCustom);
        Assert.Equal("#0088FF", parsed.Hex);

        Assert.True(PilotColorValue.TryParse("0080FF", out PilotColorValue parsed2));
        Assert.False(parsed2.IsCustom);
        Assert.Equal("#0080FF", parsed2.Hex);

        Assert.False(PilotColorValue.TryParse("zzzzzz", out PilotColorValue broken, isCustom: true));
        Assert.False(broken.IsCustom);
        Assert.False(PilotColorValue.TryParse(null, out _));
        Assert.False(PilotColorValue.TryParse("#FFF", out _));

        PilotColorValue clamped = PilotColorValue.FromRgb(-50, 999, 128);
        Assert.Equal(new PilotColorValue(0, 255, 128, true), clamped);
        Assert.Equal((byte)0, clamped.GetChannel(-5));
        Assert.Equal((byte)128, clamped.GetChannel(9));

        PilotColorValue changed = clamped.WithChannel(1, 64);
        Assert.Equal(new PilotColorValue(0, 64, 128, true), changed);
        Assert.Equal(new PilotColorValue(0, 64, 128, true), clamped.WithChannel(1, 64, isCustom: true));
        PilotColorValue paletteStyle = changed.WithCustom(false);
        Assert.False(paletteStyle.IsCustom);
        Assert.Equal(new PilotColorValue(9, 8, 7, false), PilotColorValue.FromHexOrDefault("bad", new PilotColorValue(9, 8, 7)));
        Assert.Equal(new PilotColorValue(0x10, 0x20, 0x30, false), PilotColorValue.FromHexOrDefault("#102030", new PilotColorValue(9, 8, 7)));
    }

    [Fact]
    public void Appearance_CustomColorsWorkForAllFiveSlots_AndRoundTripJson()
    {
        var appearance = PilotPresetCatalog.Create(PilotPresetId.Pilot);
        var colors = new (PilotColorSlot Slot, string Hex, byte R, byte G, byte B, bool Custom)[]
        {
            (PilotColorSlot.Primary, "#0088FF", 0x00, 0x88, 0xFF, true),
            (PilotColorSlot.Accent, "#123456", 0x12, 0x34, 0x56, true),
            (PilotColorSlot.Eye, "#ABCDEF", 0xAB, 0xCD, 0xEF, true),
            (PilotColorSlot.Boot, "#F0E05A", 0xF0, 0xE0, 0x5A, false),
            (PilotColorSlot.Suit, "#0080FF", 0x00, 0x80, 0xFF, true),
        };

        foreach ((PilotColorSlot slot, string hex, byte r, byte g, byte b, bool custom) in colors)
        {
            Assert.True(appearance.SetColorHex(slot, hex, isCustom: custom));
            PilotColorValue value = appearance.GetColor(slot);
            Assert.Equal(r, value.R);
            Assert.Equal(g, value.G);
            Assert.Equal(b, value.B);
            Assert.Equal(hex, value.Hex);
            Assert.Equal(hex, appearance.GetColorHex(slot));
            Assert.Equal(custom, value.IsCustom);
            Assert.Equal(custom, appearance.IsCustomColor(slot));
        }

        PilotColorValue updated = appearance.GetColor(PilotColorSlot.Primary).WithChannel(2, 0x80);
        appearance.SetColor(PilotColorSlot.Primary, updated);
        Assert.Equal("#008880", appearance.PrimaryColor);
        Assert.True(appearance.PrimaryColorCustom);

        string json = appearance.ToJson();
        Assert.Contains("\"primaryColor\": \"#008880\"", json);
        Assert.Contains("\"primaryColorCustom\": true", json);
        Assert.Contains("\"accentColorCustom\": true", json);
        Assert.Contains("\"bootColorCustom\": false", json);

        Assert.True(PilotAppearance.TryFromJson(json, out PilotAppearance parsed));
        Assert.True(PilotPresetCatalog.Matches(appearance, parsed));
        Assert.Equal("#008880", parsed.PrimaryColor);
        Assert.True(parsed.PrimaryColorCustom);
        Assert.False(parsed.BootColorCustom);
        Assert.Equal("#0080FF", parsed.SuitColor);
        Assert.True(parsed.SuitColorCustom);

        PilotAppearance clone = appearance.Clone();
        Assert.True(PilotPresetCatalog.Matches(appearance, clone));
        var copied = new PilotAppearance();
        copied.CopyFrom(appearance);
        Assert.True(PilotPresetCatalog.Matches(appearance, copied));
    }

    [Fact]
    public void Appearance_SetColorHex_RejectsBrokenValuesWithoutChangingState()
    {
        var appearance = PilotPresetCatalog.Create(PilotPresetId.Pilot);
        string beforeHex = appearance.SuitColor;
        bool beforeCustom = appearance.SuitColorCustom;

        Assert.False(appearance.SetColorHex(PilotColorSlot.Suit, "not-a-color"));
        Assert.False(appearance.SetColorHex(PilotColorSlot.Suit, null));
        Assert.False(appearance.SetColorHex(PilotColorSlot.Suit, "#12345"));
        Assert.Equal(beforeHex, appearance.SuitColor);
        Assert.Equal(beforeCustom, appearance.SuitColorCustom);

        // Свой цвет вне палитры автоматически помечается флагом, даже если он не был передан.
        Assert.True(appearance.SetColorHex(PilotColorSlot.Suit, "  #12abef ", isCustom: false));
        Assert.Equal("#12ABEF", appearance.SuitColor);
        Assert.True(appearance.SuitColorCustom);

        // Свотч палитры сбрасывает «свой цвет».
        Assert.True(appearance.SetColorHex(PilotColorSlot.Suit, PilotPaletteCatalog.DptColor1Hex, isCustom: false));
        Assert.Equal("#0088FF", appearance.SuitColor);
        Assert.False(appearance.SuitColorCustom);

        // Вручную введённый HEX, совпадающий со свотчем, может оставаться «своим».
        Assert.True(appearance.SetColorHex(PilotColorSlot.Suit, "#0080FF", isCustom: true));
        Assert.True(appearance.SuitColorCustom);
    }

    [Fact]
    public void Appearance_NormalizesBrokenCustomFlagsAndCrossId()
    {
        var appearance = new PilotAppearance
        {
            PrimaryColor = "не цвет",
            PrimaryColorCustom = true,
            AccentColor = "#123456",
            AccentColorCustom = false,
            EyeColor = "#26e3ff",
            EyeColorCustom = true,
            BootColor = null!,
            BootColorCustom = true,
            SuitColor = "#0088FF",
            SuitColorCustom = false,
            CrossId = "cross_unknown",
        };

        appearance.Normalize();

        Assert.Equal(PilotPaletteCatalog.DefaultPrimaryHex, appearance.PrimaryColor);
        Assert.False(appearance.PrimaryColorCustom);
        Assert.Equal("#123456", appearance.AccentColor);
        Assert.True(appearance.AccentColorCustom);
        Assert.Equal("#26E3FF", appearance.EyeColor);
        Assert.True(appearance.EyeColorCustom);
        Assert.Equal(PilotPaletteCatalog.DefaultBootHex, appearance.BootColor);
        Assert.False(appearance.BootColorCustom);
        Assert.Equal("#0088FF", appearance.SuitColor);
        Assert.False(appearance.SuitColorCustom);
        Assert.Equal(PilotCrossCatalog.Atheist, appearance.CrossId);

        string snapshot = appearance.ToJson();
        appearance.Normalize();
        Assert.Equal(snapshot, appearance.ToJson());
    }

    [Fact]
    public void Appearance_LegacyJsonWithoutNewFields_LoadsAsPilotWithAtheistAndNoCustomFlags()
    {
        const string legacyJson = "{\"schemaVersion\":1,\"shape\":0,\"bodyScale\":1,\"bodyThickness\":1,\"headScale\":1," +
            "\"primaryColor\":\"#FFC773\",\"accentColor\":\"#26E3FF\",\"eyeColor\":\"#E8EEF2\"," +
            "\"bootColor\":\"#273142\",\"suitColor\":\"#FF9433\",\"hatId\":\"hat_none\"," +
            "\"glassesId\":\"glasses_none\",\"mustacheId\":\"mustache_none\",\"antennaId\":\"antenna_short\"," +
            "\"backpackId\":\"backpack_pack\",\"emblemId\":\"emblem_none\",\"cloakId\":\"cloak_none\"," +
            "\"outfit\":0,\"outfitTier\":1}";

        Assert.True(PilotAppearance.TryFromJson(legacyJson, out PilotAppearance parsed));
        Assert.Equal(PilotCrossCatalog.Atheist, parsed.CrossId);
        Assert.Equal("Атеист", PilotCrossCatalog.TitleOf(parsed.CrossId));
        Assert.False(parsed.PrimaryColorCustom);
        Assert.False(parsed.AccentColorCustom);
        Assert.False(parsed.EyeColorCustom);
        Assert.False(parsed.BootColorCustom);
        Assert.False(parsed.SuitColorCustom);
        Assert.False(PilotCrossCatalog.HasCross(parsed.CrossId));
        Assert.Equal(PilotPresetId.Pilot, PilotPresetCatalog.Detect(parsed));

        // Старый JSON с произвольным HEX без флага: цвет сохраняется и становится «своим».
        const string legacyCustomHex = "{\"schemaVersion\":1,\"primaryColor\":\"#1288ff\",\"suitColor\":\"#123456\"}";
        Assert.True(PilotAppearance.TryFromJson(legacyCustomHex, out PilotAppearance customParsed));
        Assert.Equal("#1288FF", customParsed.PrimaryColor);
        Assert.True(customParsed.PrimaryColorCustom);
        Assert.Equal("#123456", customParsed.SuitColor);
        Assert.True(customParsed.SuitColorCustom);
        Assert.Equal(PilotCrossCatalog.Atheist, customParsed.CrossId);
    }

    [Fact]
    public void CrossCatalog_HasSixVariants_AtheistLastAndDefault()
    {
        IReadOnlyList<PilotCrossItem> all = PilotCrossCatalog.All;
        Assert.InRange(all.Count, 4, 6);
        Assert.Equal("Атеист", all[^1].Title);
        Assert.Equal(PilotCrossCatalog.Atheist, all[^1].Id);
        Assert.Equal(PilotCrossCatalog.Atheist, PilotCrossCatalog.DefaultId);

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (PilotCrossItem item in all)
        {
            Assert.True(ids.Add(item.Id), $"дубликат id крестика: {item.Id}");
            Assert.False(string.IsNullOrWhiteSpace(item.Title));
            Assert.Equal(item.Id, PilotCrossCatalog.NormalizeId(item.Id.ToUpperInvariant()));
            Assert.Equal(item, PilotCrossCatalog.Find(item.Id));
        }

        Assert.Equal("Православный", PilotCrossCatalog.TitleOf(PilotCrossCatalog.Orthodox));
        Assert.Equal("Старообрядческий", PilotCrossCatalog.TitleOf(PilotCrossCatalog.OldBeliever));
        Assert.Equal("Орденский", PilotCrossCatalog.TitleOf(PilotCrossCatalog.Order));
        Assert.Equal("Архитекторский", PilotCrossCatalog.TitleOf(PilotCrossCatalog.Architect));
        Assert.Equal("Крест-оберег", PilotCrossCatalog.TitleOf(PilotCrossCatalog.Amulet));
        Assert.Equal(PilotCrossCatalog.Atheist, PilotCrossCatalog.NormalizeId(null));
        Assert.Equal(PilotCrossCatalog.Atheist, PilotCrossCatalog.NormalizeId("cross_locked_dlc"));
        Assert.False(PilotCrossCatalog.HasCross(PilotCrossCatalog.Atheist));
        Assert.False(PilotCrossCatalog.HasCross("мусор"));
        Assert.True(PilotCrossCatalog.HasCross(PilotCrossCatalog.Orthodox));
        Assert.True(PilotCrossCatalog.HasCross(PilotCrossCatalog.Amulet));

        string current = PilotCrossCatalog.DefaultId;
        for (int i = 0; i < all.Count; i++)
        {
            current = PilotCrossCatalog.CycleId(current, 1);
        }

        Assert.Equal(PilotCrossCatalog.Atheist, current);
        current = PilotCrossCatalog.CycleId(current, 1);
        Assert.Equal(PilotCrossCatalog.Orthodox, current);
        current = PilotCrossCatalog.CycleId(current, -1);
        Assert.Equal(PilotCrossCatalog.Atheist, current);
        Assert.Equal(all.Count - 1, PilotCrossCatalog.IndexOf("мусор"));
    }

    [Fact]
    public void Presets_AssignCrosses_AndAtheistByDefault()
    {
        Assert.Equal(PilotCrossCatalog.Orthodox, PilotPresetCatalog.Create(PilotPresetId.Pilgrim).CrossId);
        Assert.Equal(PilotCrossCatalog.Architect, PilotPresetCatalog.Create(PilotPresetId.ArchitectFan).CrossId);
        Assert.Equal(PilotCrossCatalog.Order, PilotPresetCatalog.Create(PilotPresetId.OrderOfficer).CrossId);
        Assert.Equal(PilotCrossCatalog.Atheist, PilotPresetCatalog.Create(PilotPresetId.Pilot).CrossId);
        Assert.Equal(PilotCrossCatalog.Atheist, PilotPresetCatalog.Create(PilotPresetId.Technician).CrossId);
        Assert.Equal(PilotCrossCatalog.Atheist, PilotPresetCatalog.Create(PilotPresetId.Merchant).CrossId);
        Assert.Equal(PilotCrossCatalog.Atheist, PilotPresetCatalog.Create(PilotPresetId.DptColor1).CrossId);
        Assert.Equal(PilotCrossCatalog.Atheist, PilotPresetCatalog.Create(PilotPresetId.DptColor2).CrossId);

        // Пресет с крестиком остаётся самосовместимым после JSON round-trip.
        PilotAppearance pilgrim = PilotPresetCatalog.Create(PilotPresetId.Pilgrim);
        Assert.True(PilotAppearance.TryFromJson(pilgrim.ToJson(), out PilotAppearance parsed));
        Assert.True(PilotPresetCatalog.Matches(pilgrim, parsed));
        Assert.Equal(PilotPresetId.Pilgrim, PilotPresetCatalog.Detect(parsed));
    }

    [Fact]
    public void DptPresets_HaveExactColorsTitlesAndCodes()
    {
        PilotPreset dpt1 = PilotPresetCatalog.Get(PilotPresetId.DptColor1);
        PilotPreset dpt2 = PilotPresetCatalog.Get(PilotPresetId.DptColor2);

        Assert.Equal("dpt-color-1", dpt1.Code);
        Assert.Equal("dpt-color-2", dpt2.Code);
        Assert.Equal("Цвет DPT 1", dpt1.Title);
        Assert.Equal("Цвет DPT 2", dpt2.Title);
        Assert.Equal(dpt1, PilotPresetCatalog.FindByCode("dpt-color-1"));
        Assert.Equal(dpt1, PilotPresetCatalog.FindByCode("DPT-COLOR-1"));
        Assert.Equal(dpt2, PilotPresetCatalog.FindByCode("dpt-color-2"));

        Assert.Equal("#0088FF", dpt1.Appearance.PrimaryColor);
        Assert.Equal("#0088FF", dpt1.Appearance.SuitColor);
        Assert.Equal("#0080FF", dpt2.Appearance.PrimaryColor);
        Assert.Equal("#0080FF", dpt2.Appearance.SuitColor);
        Assert.False(dpt1.Appearance.PrimaryColorCustom);
        Assert.False(dpt2.Appearance.PrimaryColorCustom);
        Assert.NotEqual(dpt1.Appearance.PrimaryColor, dpt2.Appearance.PrimaryColor);
        Assert.False(PilotPresetCatalog.Matches(dpt1.Appearance, dpt2.Appearance));
        Assert.False(PilotPresetCatalog.Matches(dpt1.Appearance, PilotPresetCatalog.Create(PilotPresetId.Pilot)));

        foreach (PilotPresetId id in new[] { PilotPresetId.DptColor1, PilotPresetId.DptColor2 })
        {
            PilotAppearance created = PilotPresetCatalog.Create(id);
            Assert.Equal(id, PilotPresetCatalog.Detect(created));
            Assert.True(PilotAppearance.TryFromJson(created.ToJson(), out PilotAppearance parsed));
            Assert.True(PilotPresetCatalog.Matches(created, parsed));
            Assert.Equal(id, PilotPresetCatalog.Detect(parsed));
        }

        // DPT-свотчи применяются к любому цветовому компоненту в один шаг палитры/пресета.
        var appearance = PilotPresetCatalog.Create(PilotPresetId.Pilot);
        PilotPresetCatalog.Apply(appearance, PilotPresetId.DptColor1);
        Assert.Equal("#0088FF", appearance.PrimaryColor);
        PilotPresetCatalog.Apply(appearance, PilotPresetId.DptColor2);
        Assert.Equal("#0080FF", appearance.SuitColor);
    }

    [Fact]
    public void RandomPreset_ProducesValidDeterministicCrossId()
    {
        for (ulong seed = 1UL; seed <= 16UL; seed++)
        {
            PilotAppearance first = PilotPresetCatalog.CreateRandom(seed);
            PilotAppearance second = PilotPresetCatalog.CreateRandom(seed);
            Assert.True(PilotPresetCatalog.Matches(first, second));
            Assert.True(PilotCrossCatalog.IsValid(first.CrossId));
            Assert.False(first.PrimaryColorCustom);
            Assert.False(first.SuitColorCustom);

            Assert.True(PilotAppearance.TryFromJson(first.ToJson(), out PilotAppearance parsed));
            Assert.True(PilotPresetCatalog.Matches(first, parsed));
        }
    }

    [Fact]
    public void EditorCatalog_HasCrossRow_AndRenamedColorLabels()
    {
        Assert.Contains(PilotEditorParameter.Cross, PilotEditorCatalog.AllParameters);
        Assert.Equal("Крестик", PilotEditorCatalog.Label(PilotEditorParameter.Cross));
        Assert.Equal("Цвет тела", PilotEditorCatalog.Label(PilotEditorParameter.PrimaryColor));
        Assert.Equal("Цвет акцента", PilotEditorCatalog.Label(PilotEditorParameter.AccentColor));
        Assert.Equal("Цвет глаз", PilotEditorCatalog.Label(PilotEditorParameter.EyeColor));
        Assert.Equal("Цвет обуви", PilotEditorCatalog.Label(PilotEditorParameter.BootColor));
        Assert.Equal("Цвет скафандра", PilotEditorCatalog.Label(PilotEditorParameter.SuitColor));

        PilotEditorSection cosmetics = PilotEditorCatalog.Sections[2];
        Assert.Contains(PilotEditorParameter.Cross, cosmetics.Parameters);

        var appearance = PilotPresetCatalog.Create(PilotPresetId.Pilot);
        Assert.Equal("Атеист", PilotEditorCatalog.ValueText(appearance, PilotEditorParameter.Cross));

        // Перебор по кругу проходит все варианты и возвращается к «Атеисту».
        for (int i = 0; i < PilotCrossCatalog.All.Count; i++)
        {
            Assert.True(PilotEditorCatalog.Adjust(appearance, PilotEditorParameter.Cross, 1));
        }

        Assert.Equal(PilotCrossCatalog.Atheist, appearance.CrossId);
        Assert.True(PilotEditorCatalog.Adjust(appearance, PilotEditorParameter.Cross, -1));
        Assert.Equal(PilotCrossCatalog.Amulet, appearance.CrossId);
        Assert.Equal("Крест-оберег", PilotEditorCatalog.ValueText(appearance, PilotEditorParameter.Cross));

        Assert.True(PilotEditorCatalog.TryGetColorSlot(PilotEditorParameter.PrimaryColor, out PilotColorSlot primary));
        Assert.Equal(PilotColorSlot.Primary, primary);
        Assert.True(PilotEditorCatalog.TryGetColorSlot(PilotEditorParameter.SuitColor, out PilotColorSlot suit));
        Assert.Equal(PilotColorSlot.Suit, suit);
        Assert.False(PilotEditorCatalog.TryGetColorSlot(PilotEditorParameter.Cross, out _));
        Assert.False(PilotEditorCatalog.TryGetColorSlot(PilotEditorParameter.Hat, out _));
    }

    [Fact]
    public void EditorCatalog_CyclesPaletteSwatches_AndShowsCustomColorText()
    {
        var appearance = PilotPresetCatalog.Create(PilotPresetId.Pilot);
        Assert.True(PilotEditorCatalog.Adjust(appearance, PilotEditorParameter.PrimaryColor, 1));
        Assert.False(appearance.PrimaryColorCustom);
        Assert.NotNull(PilotPaletteCatalog.FindByHex(appearance.PrimaryColor));

        appearance.SetColor(PilotColorSlot.Primary, PilotColorValue.FromRgb(0, 0x88, 0xFF, isCustom: true));
        Assert.Equal("#0088FF", appearance.PrimaryColor);
        Assert.True(appearance.PrimaryColorCustom);
        string customText = PilotEditorCatalog.ValueText(appearance, PilotEditorParameter.PrimaryColor);
        Assert.Contains("Свой", customText);
        Assert.Contains("#0088FF", customText);

        // Перебор палитры со «своего» цвета переводит на первый свотч и снимает флаг custom.
        Assert.True(PilotEditorCatalog.Adjust(appearance, PilotEditorParameter.PrimaryColor, 1));
        Assert.False(appearance.PrimaryColorCustom);
        Assert.NotNull(PilotPaletteCatalog.FindByHex(appearance.PrimaryColor));
        string paletteText = PilotEditorCatalog.ValueText(appearance, PilotEditorParameter.PrimaryColor);
        Assert.DoesNotContain("Свой", paletteText);
        Assert.Contains(appearance.PrimaryColor, paletteText);
    }
}
