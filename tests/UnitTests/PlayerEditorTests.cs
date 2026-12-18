using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.PlayerEditor;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты редактора игрока: модель внешности, палитра, каталог косметики, пресеты,
/// детерминированный случайный образ, нормализация битых данных, JSON и файловый стор.
/// </summary>
public sealed class PlayerEditorTests : IDisposable
{
    private readonly string _directory;

    public PlayerEditorTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "darkspace-player-editor-" + Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void CosmeticCatalog_IdsAreGloballyUnique_AndEverySlotHasNoneFirst()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int total = 0;
        foreach (PilotCosmeticItem item in PilotCosmeticCatalog.AllItems)
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Id));
            Assert.False(string.IsNullOrWhiteSpace(item.Title));
            Assert.True(seen.Add(item.Id), $"дубликат id косметики: {item.Id}");
            total++;
        }

        Assert.Equal(total, PilotCosmeticCatalog.AllItems.Count);
        Assert.True(total >= 25);

        foreach (PilotCosmeticSlot slot in PilotCosmeticCatalog.Slots)
        {
            IReadOnlyList<PilotCosmeticItem> items = PilotCosmeticCatalog.ItemsFor(slot);
            Assert.NotEmpty(items);
            Assert.Equal(PilotCosmeticCatalog.DefaultId(slot), items[0].Id);
            Assert.Equal(slot, items[0].Slot);
            foreach (PilotCosmeticItem item in items)
            {
                Assert.Equal(slot, item.Slot);
                Assert.Equal(item.Id, PilotCosmeticCatalog.NormalizeId(slot, item.Id.ToUpperInvariant()));
            }
        }

        Assert.Equal(PilotCosmeticCatalog.HatNone, PilotCosmeticCatalog.NormalizeId(PilotCosmeticSlot.Hat, "hat_unknown"));
        Assert.Equal(PilotCosmeticCatalog.HatNone, PilotCosmeticCatalog.NormalizeId(PilotCosmeticSlot.Hat, null));
        Assert.Equal(PilotCosmeticCatalog.GlassesNone, PilotCosmeticCatalog.NormalizeId(PilotCosmeticSlot.Glasses, "hat_cap"));
    }

    [Fact]
    public void CosmeticCatalog_CycleWrapsBothDirections()
    {
        foreach (PilotCosmeticSlot slot in PilotCosmeticCatalog.Slots)
        {
            IReadOnlyList<PilotCosmeticItem> items = PilotCosmeticCatalog.ItemsFor(slot);
            string current = PilotCosmeticCatalog.DefaultId(slot);
            for (int i = 0; i < items.Count; i++)
            {
                current = PilotCosmeticCatalog.CycleId(slot, current, 1);
            }

            Assert.Equal(PilotCosmeticCatalog.DefaultId(slot), current);

            current = PilotCosmeticCatalog.CycleId(slot, current, -1);
            Assert.Equal(items[items.Count - 1].Id, current);

            current = PilotCosmeticCatalog.CycleId(slot, current, 1);
            Assert.Equal(items[0].Id, current);
        }
    }

    [Fact]
    public void Palette_NormalizesHex_ParsesAndCycles()
    {
        Assert.True(PilotPaletteCatalog.TryParseHex("#ff9433", out byte r, out byte g, out byte b));
        Assert.Equal((byte)0xFF, r);
        Assert.Equal((byte)0x94, g);
        Assert.Equal((byte)0x33, b);
        Assert.Equal("#FF9433", PilotPaletteCatalog.ToHex(r, g, b));
        Assert.True(PilotPaletteCatalog.TryParseHex("26E3FF", out _, out _, out _));
        Assert.False(PilotPaletteCatalog.TryParseHex("#FFF", out _, out _, out _));
        Assert.False(PilotPaletteCatalog.TryParseHex("zzzzzz", out _, out _, out _));
        Assert.False(PilotPaletteCatalog.TryParseHex(null, out _, out _, out _));

        Assert.Equal("#FF9433", PilotPaletteCatalog.NormalizeHex(" ff9433 ", "#000000"));
        Assert.Equal(PilotPaletteCatalog.DefaultPrimaryHex, PilotPaletteCatalog.NormalizeHex("не цвет", PilotPaletteCatalog.DefaultPrimaryHex));
        Assert.NotNull(PilotPaletteCatalog.FindByHex("#26e3ff"));
        Assert.Null(PilotPaletteCatalog.FindByHex("#123456"));

        int count = PilotPaletteCatalog.Swatches.Count;
        string hex = PilotPaletteCatalog.Swatches[0].Hex;
        for (int i = 0; i < count; i++)
        {
            hex = PilotPaletteCatalog.CycleHex(hex, 1);
        }

        Assert.Equal(PilotPaletteCatalog.Swatches[0].Hex, hex);
        Assert.Equal(PilotPaletteCatalog.Swatches[count - 1].Hex, PilotPaletteCatalog.CycleHex(hex, -1));
    }

    [Fact]
    public void Defaults_AreValidAndNormalizeIsIdempotent()
    {
        PilotAppearance pilot = PilotPresetCatalog.Create(PilotPresetId.Pilot);
        Assert.Equal(PilotPresetId.Pilot, PilotPresetCatalog.Detect(pilot));
        Assert.True(PilotPresetCatalog.Matches(pilot, PilotAppearance.Default));

        var garbage = new PilotAppearance();
        garbage.Normalize();
        string snapshot = garbage.ToJson();
        garbage.Normalize();
        Assert.Equal(snapshot, garbage.ToJson());
    }

    [Fact]
    public void Normalize_ClampsSizesAndSanitizesGarbageFields()
    {
        var appearance = new PilotAppearance
        {
            SchemaVersion = 999,
            Shape = (PilotBodyShape)123,
            BodyScale = 99f,
            BodyThickness = -5f,
            HeadScale = float.NaN,
            PrimaryColor = "not-a-color",
            AccentColor = null!,
            EyeColor = "#abc",
            BootColor = "  #12abef ",
            SuitColor = "",
            HatId = "hat_locked_dlc",
            GlassesId = null!,
            MustacheId = "mustache_unknown",
            AntennaId = "hat_cap",
            BackpackId = "backpack_pack",
            EmblemId = "emblem_nope",
            CloakId = "cloak_long",
            Outfit = (PilotOutfitKind)(-10),
            OutfitTier = 99,
        };

        appearance.Normalize();

        Assert.Equal(PilotAppearance.CurrentSchemaVersion, appearance.SchemaVersion);
        Assert.Equal(PilotBodyShape.Round, appearance.Shape);
        Assert.Equal(PilotAppearance.MaxBodyScale, appearance.BodyScale);
        Assert.Equal(PilotAppearance.MinBodyThickness, appearance.BodyThickness);
        Assert.Equal(1.0f, appearance.HeadScale);
        Assert.Equal(PilotPaletteCatalog.DefaultPrimaryHex, appearance.PrimaryColor);
        Assert.Equal(PilotPaletteCatalog.DefaultAccentHex, appearance.AccentColor);
        Assert.Equal(PilotPaletteCatalog.DefaultEyeHex, appearance.EyeColor);
        Assert.Equal("#12ABEF", appearance.BootColor);
        Assert.Equal(PilotPaletteCatalog.DefaultSuitHex, appearance.SuitColor);
        Assert.Equal(PilotCosmeticCatalog.HatNone, appearance.HatId);
        Assert.Equal(PilotCosmeticCatalog.GlassesNone, appearance.GlassesId);
        Assert.Equal(PilotCosmeticCatalog.MustacheNone, appearance.MustacheId);
        Assert.Equal(PilotCosmeticCatalog.AntennaNone, appearance.AntennaId);
        Assert.Equal("backpack_pack", appearance.BackpackId);
        Assert.Equal(PilotCosmeticCatalog.EmblemNone, appearance.EmblemId);
        Assert.Equal("cloak_long", appearance.CloakId);
        Assert.Equal(PilotOutfitKind.Suit, appearance.Outfit);
        Assert.Equal(PilotAppearance.MaxOutfitTier, appearance.OutfitTier);

        appearance.BodyScale = -100f;
        appearance.HeadScale = 100f;
        appearance.OutfitTier = -4;
        appearance.Normalize();
        Assert.Equal(PilotAppearance.MinBodyScale, appearance.BodyScale);
        Assert.Equal(PilotAppearance.MaxHeadScale, appearance.HeadScale);
        Assert.Equal(PilotAppearance.MinOutfitTier, appearance.OutfitTier);

        appearance.HeadScale = float.PositiveInfinity;
        appearance.BodyThickness = float.NegativeInfinity;
        appearance.Normalize();
        Assert.Equal(1.0f, appearance.HeadScale);
        Assert.Equal(1.0f, appearance.BodyThickness);
    }

    [Fact]
    public void Json_RoundTripsFullAppearance_WithCamelCase_UnderAnyCulture()
    {
        PilotAppearance source = PilotPresetCatalog.Create(PilotPresetId.OrderOfficer);
        source.BodyScale = 1.15f;
        source.BodyThickness = 0.85f;
        source.HeadScale = 1.20f;
        source.PrimaryColor = "#AB12EF";
        source.AccentColor = "#D9B44A";
        source.HatId = "hat_officer";
        source.GlassesId = "glasses_monocle";
        source.MustacheId = "mustache_handlebar";
        source.AntennaId = "antenna_twin";
        source.BackpackId = "backpack_tank";
        source.EmblemId = "emblem_star";
        source.CloakId = "cloak_long";
        source.Outfit = PilotOutfitKind.Armor;
        source.OutfitTier = 3;

        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            string json = source.ToJson();

            Assert.Contains("\"schemaVersion\"", json);
            Assert.Contains("\"bodyScale\": 1.15", json);
            Assert.Contains("\"hatId\": \"hat_officer\"", json);
            Assert.Contains("\"outfitTier\": 3", json);
            Assert.DoesNotContain("\"BodyScale\"", json);
            Assert.DoesNotContain("\"HatId\"", json);

            Assert.True(PilotAppearance.TryFromJson(json, out PilotAppearance parsed));
            Assert.True(PilotPresetCatalog.Matches(source, parsed));
            Assert.Equal(PilotAppearance.CurrentSchemaVersion, parsed.SchemaVersion);
            Assert.Equal(3, parsed.OutfitTier);
            Assert.Equal("emblem_star", parsed.EmblemId);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void Json_CorruptOrUnsupported_ReturnsFalseAndDefaultPilot()
    {
        string[] invalid =
        {
            null!,
            string.Empty,
            "   ",
            "{ not json",
            "[]",
            "null",
            "{\"schemaVersion\":0}",
            "{\"schemaVersion\":999,\"shape\":1}",
        };

        foreach (string json in invalid)
        {
            Assert.False(PilotAppearance.TryFromJson(json, out PilotAppearance appearance));
            Assert.NotNull(appearance);
            Assert.True(PilotPresetCatalog.Matches(PilotPresetCatalog.Create(PilotPresetId.Pilot), appearance));
        }

        Assert.True(PilotAppearance.TryFromJson("{}", out PilotAppearance emptyObject));
        Assert.True(PilotPresetCatalog.Matches(PilotPresetCatalog.Create(PilotPresetId.Pilot), emptyObject));
        Assert.True(PilotPresetCatalog.Matches(PilotAppearance.Default, new PilotAppearance()));
    }

    [Fact]
    public void Json_IgnoresUnknownFields_AndNormalizesBrokenValues()
    {
        const string json = "{\"schemaVersion\":1,\"futureField\":\"ignored\",\"shape\":77," +
            "\"bodyScale\":50,\"bodyThickness\":-2,\"headScale\":0.01," +
            "\"primaryColor\":\"red\",\"accentColor\":null,\"hatId\":\"hat_future\"," +
            "\"glassesId\":null,\"outfit\":42,\"outfitTier\":-9}";

        Assert.True(PilotAppearance.TryFromJson(json, out PilotAppearance parsed));
        Assert.Equal(PilotBodyShape.Round, parsed.Shape);
        Assert.Equal(PilotAppearance.MaxBodyScale, parsed.BodyScale);
        Assert.Equal(PilotAppearance.MinBodyThickness, parsed.BodyThickness);
        Assert.Equal(PilotAppearance.MinHeadScale, parsed.HeadScale);
        Assert.Equal(PilotPaletteCatalog.DefaultPrimaryHex, parsed.PrimaryColor);
        Assert.Equal(PilotPaletteCatalog.DefaultAccentHex, parsed.AccentColor);
        Assert.Equal(PilotCosmeticCatalog.HatNone, parsed.HatId);
        Assert.Equal(PilotCosmeticCatalog.GlassesNone, parsed.GlassesId);
        Assert.Equal(PilotOutfitKind.Suit, parsed.Outfit);
        Assert.Equal(PilotAppearance.MinOutfitTier, parsed.OutfitTier);
    }

    [Fact]
    public void Presets_AreSixDistinctValidCareers_WithUniqueIdsAndCodes()
    {
        IReadOnlyList<PilotPreset> presets = PilotPresetCatalog.All;
        Assert.InRange(presets.Count, 5, 8);

        var ids = new HashSet<PilotPresetId>();
        var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var titles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (PilotPreset preset in presets)
        {
            Assert.True(ids.Add(preset.Id), $"дубликат id пресета: {preset.Id}");
            Assert.True(codes.Add(preset.Code), $"дубликат кода пресета: {preset.Code}");
            Assert.True(titles.Add(preset.Title), $"дубликат названия пресета: {preset.Title}");
            Assert.False(string.IsNullOrWhiteSpace(preset.Description));
            Assert.Equal(preset.Id, PilotPresetCatalog.Get(preset.Id).Id);
            Assert.Equal(preset, PilotPresetCatalog.FindByCode(preset.Code));

            PilotAppearance created = PilotPresetCatalog.Create(preset.Id);
            Assert.Equal(preset.Id, PilotPresetCatalog.Detect(created));
            Assert.Equal(created.ToJson(), created.ToJson());
            created.Normalize();
            Assert.True(PilotPresetCatalog.Matches(preset.Appearance, created));
        }

        Assert.Equal(PilotPresetId.Pilot, PilotPresetCatalog.Get((PilotPresetId)999).Id);
        Assert.Null(PilotPresetCatalog.FindByCode("no-such-preset"));

        // Пресеты должны отличаться друг от друга, а не быть копиями.
        for (int i = 0; i < presets.Count; i++)
        {
            for (int j = i + 1; j < presets.Count; j++)
            {
                Assert.False(PilotPresetCatalog.Matches(presets[i].Appearance, presets[j].Appearance));
            }
        }

        // Все шесть ожидаемых образов присутствуют.
        Assert.Contains(presets, p => p.Id == PilotPresetId.Pilot);
        Assert.Contains(presets, p => p.Id == PilotPresetId.Pilgrim);
        Assert.Contains(presets, p => p.Id == PilotPresetId.Technician);
        Assert.Contains(presets, p => p.Id == PilotPresetId.Merchant);
        Assert.Contains(presets, p => p.Id == PilotPresetId.ArchitectFan);
        Assert.Contains(presets, p => p.Id == PilotPresetId.OrderOfficer);
        Assert.Contains(presets, p => p.Id == PilotPresetId.DptColor1);
        Assert.Contains(presets, p => p.Id == PilotPresetId.DptColor2);
    }

    [Fact]
    public void Preset_ApplyCycleAndDetect_RoundTripThroughManualMode()
    {
        var appearance = new PilotAppearance();
        PilotPresetCatalog.Apply(appearance, PilotPresetId.Merchant);
        Assert.Equal(PilotPresetId.Merchant, PilotPresetCatalog.Detect(appearance));

        Assert.Equal(PilotPresetId.ArchitectFan, PilotPresetCatalog.Cycle(PilotPresetId.Merchant, 1));
        Assert.Equal(PilotPresetId.Technician, PilotPresetCatalog.Cycle(PilotPresetId.Merchant, -1));
        Assert.Equal(PilotPresetId.DptColor1, PilotPresetCatalog.Cycle(PilotPresetId.OrderOfficer, 1));
        Assert.Equal(PilotPresetId.Pilot, PilotPresetCatalog.Cycle(PilotPresetId.DptColor2, 1));
        Assert.Equal(PilotPresetId.Pilot, PilotPresetCatalog.Cycle(null, 1));
        Assert.Equal(PilotPresetId.DptColor2, PilotPresetCatalog.Cycle(null, -1));

        Assert.True(PilotEditorCatalog.Adjust(appearance, PilotEditorParameter.Hat, 1));
        Assert.Null(PilotPresetCatalog.Detect(appearance));
        Assert.Equal(PilotPresetId.Pilot, PilotPresetCatalog.Cycle(PilotPresetCatalog.Detect(appearance), 1));

        var copy = new PilotAppearance();
        copy.CopyFrom(appearance);
        copy.Normalize();
        Assert.True(PilotPresetCatalog.Matches(appearance, copy));
        copy.HatId = PilotCosmeticCatalog.HatNone;
        Assert.False(PilotPresetCatalog.Matches(appearance, copy));
    }

    [Fact]
    public void RandomPreset_IsDeterministicFromSeed_WithoutSystemRandom()
    {
        for (int i = 0; i < 12; i++)
        {
            ulong seed = (ulong)(0x1234_5678 + (i * 9973));
            PilotAppearance first = PilotPresetCatalog.CreateRandom(seed);
            PilotAppearance second = PilotPresetCatalog.CreateRandom(seed);

            Assert.True(PilotPresetCatalog.Matches(first, second), $"сид {seed} дал разный результат");

            string json = first.ToJson();
            Assert.True(PilotAppearance.TryFromJson(json, out PilotAppearance parsed));
            Assert.True(PilotPresetCatalog.Matches(first, parsed));

            Assert.InRange(first.BodyScale, PilotAppearance.MinBodyScale, PilotAppearance.MaxBodyScale);
            Assert.InRange(first.BodyThickness, PilotAppearance.MinBodyThickness, PilotAppearance.MaxBodyThickness);
            Assert.InRange(first.HeadScale, PilotAppearance.MinHeadScale, PilotAppearance.MaxHeadScale);
            Assert.InRange(first.OutfitTier, PilotAppearance.MinOutfitTier, PilotAppearance.MaxOutfitTier);
            Assert.True(Enum.IsDefined(first.Shape));
            Assert.True(Enum.IsDefined(first.Outfit));
            Assert.True(PilotPaletteCatalog.TryParseHex(first.PrimaryColor, out _, out _, out _));
            Assert.True(PilotCosmeticCatalog.IsValid(PilotCosmeticSlot.Hat, first.HatId));
            Assert.True(PilotCosmeticCatalog.IsValid(PilotCosmeticSlot.Glasses, first.GlassesId));
            Assert.True(PilotCosmeticCatalog.IsValid(PilotCosmeticSlot.Emblem, first.EmblemId));
        }

        PilotAppearance baseline = PilotPresetCatalog.CreateRandom(42UL);
        int different = 0;
        for (ulong seed = 43UL; seed < 60UL; seed++)
        {
            if (!PilotPresetCatalog.Matches(baseline, PilotPresetCatalog.CreateRandom(seed)))
            {
                different++;
            }
        }

        Assert.True(different >= 12, $"разные сиды слишком часто совпадают: {different}/17");

        var target = new PilotAppearance();
        PilotPresetCatalog.ApplyRandom(target, 777UL);
        Assert.True(PilotPresetCatalog.Matches(target, PilotPresetCatalog.CreateRandom(777UL)));
    }

    [Fact]
    public void EditorCatalog_CoversSectionsAndChangesValuesWithinLimits()
    {
        var seen = new HashSet<PilotEditorParameter>();
        int total = 0;
        foreach (PilotEditorSection section in PilotEditorCatalog.Sections)
        {
            Assert.False(string.IsNullOrWhiteSpace(section.Title));
            Assert.NotEmpty(section.Parameters);
            foreach (PilotEditorParameter parameter in section.Parameters)
            {
                Assert.True(seen.Add(parameter), $"параметр в двух разделах: {parameter}");
                total++;
            }
        }

        Assert.Equal(total, PilotEditorCatalog.AllParameters.Count);
        Assert.Contains(PilotEditorParameter.Preset, seen);
        Assert.Contains(PilotEditorParameter.RandomPreset, seen);

        var appearance = PilotPresetCatalog.Create(PilotPresetId.Pilot);
        foreach (PilotEditorParameter parameter in PilotEditorCatalog.AllParameters)
        {
            Assert.False(string.IsNullOrWhiteSpace(PilotEditorCatalog.Label(parameter)));
            Assert.False(string.IsNullOrWhiteSpace(PilotEditorCatalog.ValueText(appearance, parameter)));
        }

        // Масштабы упираются в границы и не выходят за них.
        for (int i = 0; i < 40; i++)
        {
            PilotEditorCatalog.Adjust(appearance, PilotEditorParameter.BodyScale, 1);
            PilotEditorCatalog.Adjust(appearance, PilotEditorParameter.BodyThickness, 1);
            PilotEditorCatalog.Adjust(appearance, PilotEditorParameter.HeadScale, 1);
        }

        Assert.Equal(PilotAppearance.MaxBodyScale, appearance.BodyScale);
        Assert.Equal(PilotAppearance.MaxBodyThickness, appearance.BodyThickness);
        Assert.Equal(PilotAppearance.MaxHeadScale, appearance.HeadScale);

        for (int i = 0; i < 40; i++)
        {
            PilotEditorCatalog.Adjust(appearance, PilotEditorParameter.BodyScale, -1);
            PilotEditorCatalog.Adjust(appearance, PilotEditorParameter.BodyThickness, -1);
            PilotEditorCatalog.Adjust(appearance, PilotEditorParameter.HeadScale, -1);
        }

        Assert.Equal(PilotAppearance.MinBodyScale, appearance.BodyScale);
        Assert.Equal(PilotAppearance.MinBodyThickness, appearance.BodyThickness);
        Assert.Equal(PilotAppearance.MinHeadScale, appearance.HeadScale);

        Assert.False(PilotEditorCatalog.Adjust(appearance, PilotEditorParameter.RandomPreset, 1));

        // Пресет по кругу возвращается к исходному.
        var presetCycle = PilotPresetCatalog.Create(PilotPresetId.Pilot);
        for (int i = 0; i < PilotPresetCatalog.All.Count; i++)
        {
            Assert.True(PilotEditorCatalog.Adjust(presetCycle, PilotEditorParameter.Preset, 1));
        }

        Assert.Equal(PilotPresetId.Pilot, PilotPresetCatalog.Detect(presetCycle));

        // Строка «Случайный образ» детерминирована одним сидом.
        var left = PilotPresetCatalog.Create(PilotPresetId.Pilot);
        var right = PilotPresetCatalog.Create(PilotPresetId.Pilot);
        Assert.True(PilotEditorCatalog.Activate(left, PilotEditorParameter.RandomPreset, 20261216UL));
        Assert.True(PilotEditorCatalog.Activate(right, PilotEditorParameter.RandomPreset, 20261216UL));
        Assert.True(PilotPresetCatalog.Matches(left, right));

        // Тир отделки ходит по кругу 1..3.
        var tier = new PilotAppearance { OutfitTier = 1 };
        Assert.True(PilotEditorCatalog.Adjust(tier, PilotEditorParameter.OutfitTier, 1));
        Assert.Equal(2, tier.OutfitTier);
        Assert.True(PilotEditorCatalog.Adjust(tier, PilotEditorParameter.OutfitTier, 1));
        Assert.Equal(3, tier.OutfitTier);
        Assert.True(PilotEditorCatalog.Adjust(tier, PilotEditorParameter.OutfitTier, 1));
        Assert.Equal(1, tier.OutfitTier);
        Assert.True(PilotEditorCatalog.Adjust(tier, PilotEditorParameter.OutfitTier, -1));
        Assert.Equal(3, tier.OutfitTier);
    }

    [Fact]
    public void MustacheSlot_AdjustsRoundTripsAndPersists_ForEveryCatalogId()
    {
        // Регресс «усы/борода не применяются»: выбор слота обязан доезжать до профиля и обратно.
        IReadOnlyList<PilotCosmeticItem> items = PilotCosmeticCatalog.ItemsFor(PilotCosmeticSlot.Mustache);
        Assert.Equal(4, items.Count);

        var appearance = PilotPresetCatalog.Create(PilotPresetId.Pilot);
        Assert.Equal(PilotCosmeticCatalog.MustacheNone, appearance.MustacheId);

        for (int step = 1; step < items.Count; step++)
        {
            Assert.True(PilotEditorCatalog.Adjust(appearance, PilotEditorParameter.Mustache, 1));
            Assert.Equal(items[step].Id, appearance.MustacheId);
            Assert.Equal(items[step].Title, PilotEditorCatalog.ValueText(appearance, PilotEditorParameter.Mustache));

            string json = appearance.ToJson();
            Assert.Contains($"\"mustacheId\": \"{items[step].Id}\"", json, StringComparison.Ordinal);
            Assert.True(PilotAppearance.TryFromJson(json, out PilotAppearance parsed));
            Assert.Equal(items[step].Id, parsed.MustacheId);
            Assert.True(PilotPresetCatalog.Matches(appearance, parsed));
        }

        // Полный круг возвращает «без усов».
        Assert.True(PilotEditorCatalog.Adjust(appearance, PilotEditorParameter.Mustache, 1));
        Assert.Equal(PilotCosmeticCatalog.MustacheNone, appearance.MustacheId);

        // Шаг назад от «без усов» — последний предмет слота.
        Assert.True(PilotEditorCatalog.Adjust(appearance, PilotEditorParameter.Mustache, -1));
        Assert.Equal(items[items.Count - 1].Id, appearance.MustacheId);

        // Мусор в профиле и чужой id слота нормализуются в «без усов», известный id сохраняется.
        var garbage = new PilotAppearance { MustacheId = "mustache_dlc_locked" };
        garbage.Normalize();
        Assert.Equal(PilotCosmeticCatalog.MustacheNone, garbage.MustacheId);
        var foreign = new PilotAppearance { MustacheId = "hat_cap" };
        foreign.Normalize();
        Assert.Equal(PilotCosmeticCatalog.MustacheNone, foreign.MustacheId);
        var valid = new PilotAppearance { MustacheId = "MUSTACHE_BEARD" };
        valid.Normalize();
        Assert.Equal("mustache_beard", valid.MustacheId);
    }

    [Fact]
    public void MustacheSlot_SurvivesProfileFileStoreRoundTrip()
    {
        string path = Path.Combine(_directory, "player_profile_mustache.json");
        var store = new PilotProfileFileStore(path);
        store.Load();

        PilotAppearance edited = PilotPresetCatalog.Create(PilotPresetId.Merchant);
        edited.MustacheId = "mustache_beard";
        store.Replace(edited);
        Assert.True(store.SaveNow());

        var reopened = new PilotProfileFileStore(path);
        reopened.Load();
        Assert.Equal("mustache_beard", reopened.Current.MustacheId);
        Assert.Equal(PilotPresetId.Merchant, PilotPresetCatalog.Detect(PilotPresetCatalog.Create(PilotPresetId.Merchant)));
        // Смена усов уводит образ из готового пресета — профиль остаётся «ручным», но целым.
        Assert.Null(PilotPresetCatalog.Detect(edited));
        Assert.Null(PilotPresetCatalog.Detect(reopened.Current));
        Assert.True(PilotPresetCatalog.Matches(edited, reopened.Current));
        Assert.False(reopened.Dirty);
    }

    [Fact]
    public void FileStore_LoadsDefault_ThenSavesAtomicallyAfterDebounce()
    {
        string path = Path.Combine(_directory, "player_profile.json");
        var store = new PilotProfileFileStore(path);

        store.Load();
        Assert.True(store.Loaded);
        Assert.False(store.Dirty);
        Assert.Equal(0, store.SavedCount);
        Assert.Equal(PilotPresetId.Pilot, PilotPresetCatalog.Detect(store.Current));

        PilotAppearance edited = PilotPresetCatalog.Create(PilotPresetId.Technician);
        edited.BodyScale = 1.1f;
        store.Replace(edited);
        Assert.True(store.Dirty);
        Assert.False(File.Exists(path));

        store.Tick(0.1);
        Assert.True(store.Dirty);
        Assert.False(File.Exists(path));

        store.Tick(0.3);
        Assert.False(store.Dirty);
        Assert.True(File.Exists(path));
        Assert.False(File.Exists(path + ".tmp"));
        Assert.Equal(1, store.SavedCount);

        var reopened = new PilotProfileFileStore(path);
        reopened.Load();
        Assert.True(reopened.Loaded);
        Assert.Equal("hat_hardhat", reopened.Current.HatId);
        Assert.Equal("glasses_goggles", reopened.Current.GlassesId);
        Assert.Equal(1.1f, reopened.Current.BodyScale);
        Assert.Null(PilotPresetCatalog.Detect(reopened.Current));
        Assert.False(reopened.Dirty);
    }

    [Fact]
    public void FileStore_CorruptFile_LoadsDefaultAndCanBeOverwritten()
    {
        Directory.CreateDirectory(_directory);
        string path = Path.Combine(_directory, "player_profile.json");
        File.WriteAllText(path, "{ broken json");

        var store = new PilotProfileFileStore(path);
        store.Load();
        Assert.True(store.Loaded);
        Assert.False(store.Dirty);
        Assert.Equal(PilotPresetId.Pilot, PilotPresetCatalog.Detect(store.Current));

        store.ResetToDefault();
        Assert.True(store.Dirty);
        Assert.True(store.SaveNow());
        Assert.False(store.Dirty);

        var reopened = new PilotProfileFileStore(path);
        reopened.Load();
        Assert.Equal(PilotPresetId.Pilot, PilotPresetCatalog.Detect(reopened.Current));
    }

    [Fact]
    public void FileStore_SaveFailure_ReturnsFalseWithoutThrowing()
    {
        Directory.CreateDirectory(_directory);
        string blockedPath = Path.Combine(_directory, "blocked.json");
        Directory.CreateDirectory(blockedPath);

        var store = new PilotProfileFileStore(blockedPath);
        store.Load();
        store.Replace(PilotPresetCatalog.Create(PilotPresetId.Pilgrim));

        Assert.False(store.SaveNow());
        Assert.True(store.Dirty);
        Assert.Equal(0, store.SavedCount);
        Assert.False(File.Exists(blockedPath + ".tmp"));
    }
}
