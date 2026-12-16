using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.PlayerEditor;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты секретных находок: каталог, детерминированная раскладка по мирам, выдача и
/// дубликаты-осколки, над/снятие по слотам, JSON/профиль, строки редактора и запрещённые API.
/// </summary>
public sealed class SecretCosmeticsTests : IDisposable
{
    private readonly string _directory;

    public SecretCosmeticsTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "darkspace-secret-cosmetics-" + Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void Catalog_HasAtLeastTwelveUniqueItemsWithSlotsRarityAndRumors()
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var slots = new HashSet<SecretCosmeticSlot>();
        var rarities = new HashSet<SecretCosmeticRarity>();
        var sources = new HashSet<SecretCosmeticSource>();

        foreach (SecretCosmeticItem item in SecretCosmeticsCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Key));
            Assert.StartsWith("secret_", item.Key, StringComparison.Ordinal);
            Assert.True(keys.Add(item.Key), $"дубликат ключа находки: {item.Key}");
            Assert.False(string.IsNullOrWhiteSpace(item.Title));
            Assert.False(string.IsNullOrWhiteSpace(item.Rumor));
            Assert.True(item.ShardValue > 0, $"осколки за дубликат должны быть > 0: {item.Key}");
            Assert.Equal(item.Key, SecretCosmeticsCatalog.NormalizeKey(item.Key.ToUpperInvariant()));
            slots.Add(item.Slot);
            rarities.Add(item.Rarity);
            sources.Add(item.Source);
        }

        Assert.True(SecretCosmeticsCatalog.Count >= 12, "нужно минимум 12 секретных предметов");
        Assert.Equal(SecretCosmeticsCatalog.Count, keys.Count);
        Assert.Equal(4, slots.Count);
        Assert.Equal(4, rarities.Count);
        Assert.True(sources.Count >= 5, "источники должны покрывать руины, аномалии, тайники, сирот и награды");

        // Каждый слот непустой и содержит хотя бы 2 предмета.
        foreach (SecretCosmeticSlot slot in SecretCosmeticsCatalog.Slots)
        {
            Assert.True(SecretCosmeticsCatalog.ItemsFor(slot).Count >= 2, $"мало находок в слоте {slot}");
        }
    }

    [Fact]
    public void Catalog_PalettesHaveValidColors_AndOtherSlotsHaveNone()
    {
        foreach (SecretCosmeticItem item in SecretCosmeticsCatalog.ItemsFor(SecretCosmeticSlot.Palette))
        {
            Assert.True(PilotPaletteCatalog.TryParseHex(item.SuitHex, out _, out _, out _), item.Key);
            Assert.True(PilotPaletteCatalog.TryParseHex(item.AccentHex, out _, out _, out _), item.Key);
            Assert.True(PilotPaletteCatalog.TryParseHex(item.BootHex, out _, out _, out _), item.Key);
        }

        foreach (SecretCosmeticItem item in SecretCosmeticsCatalog.All)
        {
            if (item.Slot == SecretCosmeticSlot.Palette)
            {
                continue;
            }

            Assert.Equal(string.Empty, item.SuitHex);
            Assert.Equal(string.Empty, item.AccentHex);
            Assert.Equal(string.Empty, item.BootHex);
        }
    }

    [Fact]
    public void Catalog_RarityLabelsAndShardValuesAreMonotonic()
    {
        Assert.Equal("обычный", SecretCosmeticsCatalog.RarityTitle(SecretCosmeticRarity.Common));
        Assert.Equal("легендарный", SecretCosmeticsCatalog.RarityTitle(SecretCosmeticRarity.Legendary));

        int commonMax = 0;
        int legendaryMin = int.MaxValue;
        foreach (SecretCosmeticItem item in SecretCosmeticsCatalog.All)
        {
            if (item.Rarity == SecretCosmeticRarity.Common)
            {
                commonMax = Math.Max(commonMax, item.ShardValue);
            }
            else if (item.Rarity == SecretCosmeticRarity.Legendary)
            {
                legendaryMin = Math.Min(legendaryMin, item.ShardValue);
            }
        }

        Assert.True(legendaryMin > commonMax, "легендарные находки должны стоить дороже обычных");
        Assert.Equal(SecretCosmeticsCatalog.ShardValueOf("secret_helm_ash_crown"), SecretCosmeticsCatalog.Find("secret_helm_ash_crown")!.ShardValue);
        Assert.Equal(0, SecretCosmeticsCatalog.ShardValueOf("нет-такого"));
    }

    [Fact]
    public void Layout_IsDeterministicAndSitesAreUnique()
    {
        const ulong seed = 20261216UL;
        IReadOnlyList<SecretCosmeticPlacement> first = SecretCosmeticsCatalog.Layout(seed);
        IReadOnlyList<SecretCosmeticPlacement> second = SecretCosmeticsCatalog.Layout(seed);
        Assert.Equal(first.Count, second.Count);
        var sites = new HashSet<(int, int)>();
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i].Item.Key, second[i].Item.Key);
            Assert.Equal(first[i].Site.SystemIndex, second[i].Site.SystemIndex);
            Assert.Equal(first[i].Site.BodyIndex, second[i].Site.BodyIndex);
            Assert.Equal(first[i].Site.SiteSeed, second[i].Site.SiteSeed);
            Assert.InRange(first[i].Site.SystemIndex, 0, SecretCosmeticsCatalog.SystemSpan - 1);
            Assert.InRange(first[i].Site.BodyIndex, 0, SecretCosmeticsCatalog.BodySpan - 1);
            Assert.True(sites.Add((first[i].Site.SystemIndex, first[i].Site.BodyIndex)), "места находок не должны совпадать");
        }

        Assert.Equal(SecretCosmeticsCatalog.Count, sites.Count);

        // Другой мир — другая карта находок (хотя бы одно место отличается).
        IReadOnlyList<SecretCosmeticPlacement> other = SecretCosmeticsCatalog.Layout(seed + 1);
        bool differs = false;
        for (int i = 0; i < first.Count; i++)
        {
            if (first[i].Site.SystemIndex != other[i].Site.SystemIndex || first[i].Site.BodyIndex != other[i].Site.BodyIndex)
            {
                differs = true;
                break;
            }
        }

        Assert.True(differs, "раскладка должна зависеть от мирового сида");
    }

    [Fact]
    public void SiteLookup_AnswersWhatCanBeFoundHere()
    {
        const ulong seed = 777UL;
        foreach (SecretCosmeticPlacement placement in SecretCosmeticsCatalog.Layout(seed))
        {
            SecretCosmeticItem? found = SecretCosmeticsCatalog.ItemAt(seed, placement.Site.SystemIndex, placement.Site.BodyIndex);
            Assert.NotNull(found);
            Assert.Equal(placement.Item.Key, found!.Key);

            SecretCosmeticPlacement? exact = SecretCosmeticsCatalog.PlacementAt(seed, placement.Site.SystemIndex, placement.Site.BodyIndex);
            Assert.NotNull(exact);
            Assert.Equal(placement.Item.Key, exact!.Item.Key);

            SecretCosmeticPlacement? byKey = SecretCosmeticsCatalog.PlacementOf(seed, placement.Item.Key);
            Assert.NotNull(byKey);
            Assert.Equal(placement.Site, byKey!.Site);
            Assert.Equal(placement.Site, SecretCosmeticsCatalog.SiteOf(seed, placement.Item.Key));
        }

        Assert.Null(SecretCosmeticsCatalog.ItemAt(seed, -1, 0));
        Assert.Null(SecretCosmeticsCatalog.ItemAt(seed, SecretCosmeticsCatalog.SystemSpan, 0));
        Assert.Null(SecretCosmeticsCatalog.ItemAt(seed, 0, SecretCosmeticsCatalog.BodySpan));
        Assert.Null(SecretCosmeticsCatalog.PlacementOf(seed, "secret_missing"));
        Assert.Null(SecretCosmeticsCatalog.PlacementOf(seed, null));
    }

    [Fact]
    public void SectorHint_IsDeterministicAndHasNoExactCoordinates()
    {
        const ulong seed = 4242UL;
        string first = SecretCosmeticsCatalog.SectorHint(seed, "secret_helm_diver");
        string second = SecretCosmeticsCatalog.SectorHint(seed, "secret_helm_diver");
        Assert.Equal(first, second);
        Assert.Contains("СЕКТОР", first, StringComparison.Ordinal);
        Assert.Contains("пиратские тайники", first, StringComparison.Ordinal);

        // Подсказка не содержит индексов системы/тела в виде «система N» и не раскрывает планету.
        Assert.DoesNotContain("тело", first, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("планета №", first, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("слухов нет", SecretCosmeticsCatalog.SectorHint(seed, "secret_missing"));
    }

    [Fact]
    public void Acquire_FirstTimeAddsItem_DuplicateGivesShards()
    {
        var state = new SecretCosmeticsState();
        SecretCosmeticItem item = SecretCosmeticsCatalog.Find("secret_helm_ash_crown")!;

        Assert.Equal(SecretAcquireResult.Acquired, state.TryAcquire(item.Key));
        Assert.True(state.IsOwned(item.Key));
        Assert.Equal(1, state.FoundCount);
        Assert.Equal(0, state.Shards);

        Assert.Equal(SecretAcquireResult.Duplicate, state.TryAcquire(item.Key));
        Assert.Equal(item.ShardValue, state.Shards);
        Assert.Equal(1, state.FoundCount);

        Assert.Equal(SecretAcquireResult.Unknown, state.TryAcquire("secret_missing"));
        Assert.Equal(SecretAcquireResult.Unknown, state.TryAcquire(null));
        Assert.Equal(1, state.FoundCount);

        Assert.True(state.TrySpendShards(item.ShardValue));
        Assert.Equal(0, state.Shards);
        Assert.False(state.TrySpendShards(1));
        Assert.False(state.TrySpendShards(-1));
    }

    [Fact]
    public void Wear_RequiresOwnershipAndCorrectSlot()
    {
        var state = new SecretCosmeticsState();
        SecretCosmeticItem helmet = SecretCosmeticsCatalog.Find("secret_helm_diver")!;
        SecretCosmeticItem glasses = SecretCosmeticsCatalog.Find("secret_visor_ghost")!;

        Assert.False(state.SetWorn(SecretCosmeticSlot.Helmet, helmet.Key));
        Assert.Equal(string.Empty, state.Helmet);

        state.TryAcquire(helmet.Key);
        state.TryAcquire(glasses.Key);

        Assert.True(state.SetWorn(SecretCosmeticSlot.Helmet, helmet.Key));
        Assert.Equal(helmet.Key, state.Helmet);
        Assert.Equal(helmet.Key, state.WornFor(SecretCosmeticSlot.Helmet));
        Assert.Equal(1, state.WornCount);
        Assert.False(state.SetWorn(SecretCosmeticSlot.Helmet, helmet.Key));

        // Предмет из другого слота не надевается в чужой слот.
        Assert.False(state.SetWorn(SecretCosmeticSlot.Glasses, helmet.Key));
        Assert.Equal(string.Empty, state.Glasses);

        Assert.True(state.SetWorn(SecretCosmeticSlot.Glasses, glasses.Key.ToUpperInvariant()));
        Assert.Equal(glasses.Key, state.Glasses);

        Assert.True(state.Unwear(SecretCosmeticSlot.Helmet));
        Assert.Equal(string.Empty, state.Helmet);
        Assert.False(state.Unwear(SecretCosmeticSlot.Helmet));

        SecretCosmeticsLook look = SecretCosmeticsCatalog.Resolve(state);
        Assert.Null(look.Helmet);
        Assert.NotNull(look.Glasses);
        Assert.Null(look.Patch);
        Assert.False(look.IsEmpty);
        Assert.True(SecretCosmeticsCatalog.Resolve(null).IsEmpty);
    }

    [Fact]
    public void NextWornKey_CyclesOnlyOwnedItemsAndEmptyStateBothDirections()
    {
        var state = new SecretCosmeticsState();
        foreach (SecretCosmeticItem item in SecretCosmeticsCatalog.ItemsFor(SecretCosmeticSlot.Patch))
        {
            state.TryAcquire(item.Key);
        }

        IReadOnlyList<SecretCosmeticItem> owned = state.OwnedItemsFor(SecretCosmeticSlot.Patch);
        Assert.Equal(0, state.WornFor(SecretCosmeticSlot.Patch).Length);

        string key = string.Empty;
        for (int i = 0; i < owned.Count; i++)
        {
            key = state.NextWornKey(SecretCosmeticSlot.Patch, 1);
            Assert.Equal(owned[i].Key, key);
            state.SetWorn(SecretCosmeticSlot.Patch, key);
        }

        Assert.Equal(string.Empty, state.NextWornKey(SecretCosmeticSlot.Patch, 1));
        Assert.True(state.SetWorn(SecretCosmeticSlot.Patch, string.Empty));
        Assert.Equal(owned[owned.Count - 1].Key, state.NextWornKey(SecretCosmeticSlot.Patch, -1));

        // Пустой слот: перебор ничего не меняет, кроме «надеть/снять» самого себя.
        Assert.Equal(string.Empty, state.NextWornKey(SecretCosmeticSlot.Helmet, 1));
        Assert.Equal(state.WornFor(SecretCosmeticSlot.Patch), state.NextWornKey(SecretCosmeticSlot.Patch, 0));
    }

    [Fact]
    public void Normalize_DropsUnknownKeysUnownedWearablesAndClampsShards()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "owned": ["secret_helm_diver", "secret_helm_diver", "secret_broken_key", "HAT_CAP"],
          "helmet": "secret_helm_void_horn",
          "glasses": "secret_helm_diver",
          "patch": "",
          "palette": "SECRET_PALETTE_RUST",
          "shards": -50
        }
        """;

        Assert.True(SecretCosmeticsState.TryFromJson(json, out SecretCosmeticsState state));
        state.Normalize();

        Assert.Equal(1, state.FoundCount);
        Assert.True(state.IsOwned("secret_helm_diver"));
        Assert.False(state.IsOwned("hat_cap"));
        Assert.Equal(string.Empty, state.Helmet); // не найден и чужой слот
        Assert.Equal(string.Empty, state.Glasses);
        Assert.Equal(string.Empty, state.Palette); // не найден
        Assert.Equal(0, state.Shards);

        // Идемпотентность: повторная нормализация ничего не меняет.
        string before = state.ToJson();
        state.Normalize();
        Assert.Equal(before, state.ToJson());
    }

    [Fact]
    public void Json_RoundTripsInTurkishCultureWithCamelCaseAndSchemaVersion()
    {
        var state = new SecretCosmeticsState();
        state.TryAcquire("secret_helm_ash_crown");
        state.TryAcquire("secret_palette_toxic");
        state.TryAcquire("secret_patch_null");
        state.TryAcquire("secret_helm_ash_crown");
        state.SetWorn(SecretCosmeticSlot.Helmet, "secret_helm_ash_crown");
        state.SetWorn(SecretCosmeticSlot.Palette, "secret_palette_toxic");

        CultureInfo previous = CultureInfo.CurrentCulture;
        string json;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            json = state.ToJson();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"owned\"", json, StringComparison.Ordinal);
        Assert.Contains("\"helmet\"", json, StringComparison.Ordinal);
        Assert.Contains("\"secret_helm_ash_crown\"", json, StringComparison.Ordinal);
        Assert.True(SecretCosmeticsState.TryFromJson(json, out SecretCosmeticsState parsed));
        Assert.Equal(state.FoundCount, parsed.FoundCount);
        Assert.Equal(state.Shards, parsed.Shards);
        Assert.Equal(state.Helmet, parsed.Helmet);
        Assert.Equal(state.Palette, parsed.Palette);
        Assert.Equal(state.WornSignature, parsed.WornSignature);
        Assert.Equal("secret_helm_ash_crown", parsed.OwnedKeys[0]);
    }

    [Fact]
    public void Json_RejectsBrokenDataAndUnsupportedSchema()
    {
        Assert.False(SecretCosmeticsState.TryFromJson(null, out SecretCosmeticsState empty));
        Assert.Equal(0, empty.FoundCount);
        Assert.False(SecretCosmeticsState.TryFromJson("   ", out _));
        Assert.False(SecretCosmeticsState.TryFromJson("{ broken", out _));
        Assert.False(SecretCosmeticsState.TryFromJson("null", out _));
        Assert.False(SecretCosmeticsState.TryFromJson("{\"schemaVersion\":0,\"owned\":[]}", out _));
        Assert.False(SecretCosmeticsState.TryFromJson("{\"schemaVersion\":99,\"owned\":[]}", out _));

        // Неизвестные поля и мусорные типы не ломают разбор.
        const string noisy = """
        {
          "schemaVersion": 1,
          "owned": ["secret_patch_oracle", 42, null],
          "helmet": 7,
          "glasses": null,
          "unknownField": {"nested": [1, 2, 3]},
          "shards": "3"
        }
        """;
        Assert.True(SecretCosmeticsState.TryFromJson(noisy, out SecretCosmeticsState state));
        Assert.True(state.IsOwned("secret_patch_oracle"));
        Assert.Equal(string.Empty, state.Helmet);
        Assert.Equal(3, state.Shards);
    }

    [Fact]
    public void ProfileJson_ComposeKeepsAppearanceSchemaAndSecretsAdditive()
    {
        PilotAppearance appearance = PilotPresetCatalog.Create(PilotPresetId.Merchant);
        var secrets = new SecretCosmeticsState();
        secrets.TryAcquire("secret_visor_moth");
        secrets.SetWorn(SecretCosmeticSlot.Glasses, "secret_visor_moth");

        string profile = PlayerProfileJson.Compose(appearance.ToJson(), secrets.ToJson());
        Assert.True(PilotAppearance.TryFromJson(profile, out PilotAppearance parsedAppearance));
        Assert.Equal("hat_tophat", parsedAppearance.HatId);
        Assert.Equal(1, parsedAppearance.SchemaVersion);

        string? block = PlayerProfileJson.ExtractProperty(profile, PlayerProfileJson.SecretsPropertyName);
        Assert.NotNull(block);
        Assert.True(SecretCosmeticsState.TryFromJson(block, out SecretCosmeticsState parsedSecrets));
        Assert.True(parsedSecrets.IsOwned("secret_visor_moth"));
        Assert.Equal("secret_visor_moth", parsedSecrets.Glasses);

        // Без блока находок профиль остаётся прежним форматом.
        Assert.Equal(appearance.ToJson(), PlayerProfileJson.Compose(appearance.ToJson(), null));
        Assert.Equal(appearance.ToJson(), PlayerProfileJson.Compose(appearance.ToJson(), "  "));
        Assert.Null(PlayerProfileJson.ExtractProperty(appearance.ToJson(), PlayerProfileJson.SecretsPropertyName));
        Assert.Null(PlayerProfileJson.ExtractProperty("{ broken", PlayerProfileJson.SecretsPropertyName));
        Assert.Null(PlayerProfileJson.ExtractProperty(null, PlayerProfileJson.SecretsPropertyName));
    }

    [Fact]
    public void LegacyProfileWithoutSecrets_LoadsAsBefore_AndNewSaveKeepsBothParts()
    {
        Directory.CreateDirectory(_directory);
        string path = Path.Combine(_directory, "player_profile.json");

        // Профиль «старой» сборки: только внешность, без блока находок.
        var legacy = new PilotAppearance { HatId = "hat_wide", BodyScale = 1.15f, SuitColor = "#123456", SuitColorCustom = true };
        File.WriteAllText(path, legacy.ToJson());

        var store = new PilotProfileFileStore(path);
        store.Load();
        Assert.True(store.Loaded);
        Assert.Equal("hat_wide", store.Current.HatId);
        Assert.Equal(1.15f, store.Current.BodyScale);
        Assert.Equal(0, store.Secrets.FoundCount);
        Assert.Equal(0, store.Secrets.Shards);
        Assert.False(store.Dirty);

        Assert.Equal(SecretAcquireResult.Acquired, store.AcquireSecret("secret_palette_rust"));
        Assert.Equal(SecretAcquireResult.Duplicate, store.AcquireSecret("secret_palette_rust"));
        Assert.True(store.SetSecretWorn(SecretCosmeticSlot.Palette, "secret_palette_rust"));
        Assert.True(store.Dirty);
        Assert.True(store.SaveNow());

        string written = File.ReadAllText(path);
        Assert.Contains("secretCosmetics", written, StringComparison.Ordinal);
        Assert.True(PilotAppearance.TryFromJson(written, out PilotAppearance fromDisk));
        Assert.Equal("hat_wide", fromDisk.HatId);

        var reopened = new PilotProfileFileStore(path);
        reopened.Load();
        Assert.Equal("hat_wide", reopened.Current.HatId);
        Assert.True(reopened.Secrets.IsOwned("secret_palette_rust"));
        Assert.Equal(SecretCosmeticsCatalog.ShardValueOf("secret_palette_rust"), reopened.Secrets.Shards);
        Assert.Equal("secret_palette_rust", reopened.Secrets.Palette);
    }

    [Fact]
    public void CorruptSecretsBlock_DoesNotBreakAppearanceLoading()
    {
        Directory.CreateDirectory(_directory);
        string path = Path.Combine(_directory, "player_profile.json");
        var appearance = new PilotAppearance { GlassesId = "glasses_monocle" };
        string profile = appearance.ToJson().TrimEnd();
        Assert.EndsWith("}", profile, StringComparison.Ordinal);
        profile = profile[..^1].TrimEnd();
        profile += ",\n  \"secretCosmetics\": { \"schemaVersion\": \"мусор\", \"owned\": 5 }\n}";
        File.WriteAllText(path, profile);

        var store = new PilotProfileFileStore(path);
        store.Load();
        Assert.Equal("glasses_monocle", store.Current.GlassesId);
        Assert.Equal(0, store.Secrets.FoundCount);
        Assert.False(store.Dirty);

        // Внешность после этого сохраняется в обычном формате без порчи.
        store.ResetToDefault();
        Assert.True(store.SaveNow());
        var reopened = new PilotProfileFileStore(path);
        reopened.Load();
        Assert.Equal(PilotPresetId.Pilot, PilotPresetCatalog.Detect(reopened.Current));
        Assert.Equal(0, reopened.Secrets.FoundCount);
    }

    [Fact]
    public void ResetAppearance_KeepsFoundCollection()
    {
        Directory.CreateDirectory(_directory);
        string path = Path.Combine(_directory, "player_profile.json");
        var store = new PilotProfileFileStore(path);
        store.Load();
        store.AcquireSecret("secret_patch_rat");
        store.SetSecretWorn(SecretCosmeticSlot.Patch, "secret_patch_rat");
        store.Replace(PilotPresetCatalog.Create(PilotPresetId.OrderOfficer));

        store.ResetToDefault();
        Assert.Equal(PilotPresetId.Pilot, PilotPresetCatalog.Detect(store.Current));
        Assert.True(store.Secrets.IsOwned("secret_patch_rat"));
        Assert.Equal("secret_patch_rat", store.Secrets.Patch);
    }

    [Fact]
    public void EditorCatalog_SecretSectionListsSlotsAndCollection()
    {
        PilotEditorSection? section = null;
        foreach (PilotEditorSection candidate in PilotEditorCatalog.Sections)
        {
            if (candidate.Title == "НАХОДКИ")
            {
                section = candidate;
                break;
            }
        }

        Assert.NotNull(section);
        Assert.Equal(5, section!.Parameters.Count);
        Assert.Contains(PilotEditorParameter.SecretHelmet, section.Parameters);
        Assert.Contains(PilotEditorParameter.SecretCollection, section.Parameters);

        foreach (PilotEditorParameter parameter in PilotEditorCatalog.AllParameters)
        {
            Assert.False(string.IsNullOrWhiteSpace(PilotEditorCatalog.Label(parameter)));
            Assert.False(string.IsNullOrWhiteSpace(PilotEditorCatalog.ValueText(new PilotAppearance(), parameter)));
        }

        // Строка находки не ломает и не меняет внешность.
        var appearance = PilotPresetCatalog.Create(PilotPresetId.Pilot);
        Assert.False(PilotEditorCatalog.Adjust(appearance, PilotEditorParameter.SecretHelmet, 1));
        Assert.Equal(PilotPresetId.Pilot, PilotPresetCatalog.Detect(appearance));
        Assert.False(PilotEditorCatalog.TryGetColorSlot(PilotEditorParameter.SecretPatch, out _));

        foreach (PilotEditorParameter parameter in new[]
                 {
                     PilotEditorParameter.SecretHelmet,
                     PilotEditorParameter.SecretGlasses,
                     PilotEditorParameter.SecretPatch,
                     PilotEditorParameter.SecretPalette,
                     PilotEditorParameter.SecretCollection,
                 })
        {
            Assert.True(SecretCosmeticsEditor.IsSecretParameter(parameter));
        }

        Assert.False(SecretCosmeticsEditor.IsSecretParameter(PilotEditorParameter.Hat));
    }

    [Fact]
    public void EditorStrings_ShowProgressWornItemsAndHints()
    {
        var secrets = new SecretCosmeticsState();
        const ulong seed = 99UL;

        Assert.Equal("—", SecretCosmeticsEditor.ValueText(secrets, PilotEditorParameter.SecretHelmet));
        Assert.Equal($"0 / {SecretCosmeticsCatalog.Count}", SecretCosmeticsEditor.ValueText(secrets, PilotEditorParameter.SecretCollection));
        Assert.Contains("НАХОДКИ 0 /", SecretCosmeticsEditor.ProgressLine(secrets), StringComparison.Ordinal);
        Assert.Contains("ОСКОЛКИ 0", SecretCosmeticsEditor.ProgressLine(secrets), StringComparison.Ordinal);

        string? hint = SecretCosmeticsEditor.HintLine(secrets, seed, PilotEditorParameter.SecretHelmet);
        Assert.NotNull(hint);
        Assert.Contains("СЛУХ:", hint!, StringComparison.Ordinal);
        Assert.Contains(SecretCosmeticsCatalog.SourceTitle(SecretCosmeticSource.Ruins), hint!, StringComparison.Ordinal);

        secrets.TryAcquire("secret_helm_ash_crown");
        secrets.SetWorn(SecretCosmeticSlot.Helmet, "secret_helm_ash_crown");
        Assert.Equal("Пепельная корона", SecretCosmeticsEditor.ValueText(secrets, PilotEditorParameter.SecretHelmet));
        Assert.Contains("ШЛЕМ 1 /", SecretCosmeticsEditor.SlotLine(secrets, PilotEditorParameter.SecretHelmet), StringComparison.Ordinal);
        Assert.Contains("Пепельная корона", SecretCosmeticsEditor.FoundTitles(secrets, SecretCosmeticSlot.Helmet), StringComparison.Ordinal);
        Assert.Contains("редкий", SecretCosmeticsEditor.CardLine("secret_helm_ash_crown"), StringComparison.Ordinal);
        Assert.Equal(string.Empty, SecretCosmeticsEditor.CardLine(null));

        // Подсказка теперь про другой ненайденный шлем, а не про надетый.
        string? nextHint = SecretCosmeticsEditor.HintLine(secrets, seed, PilotEditorParameter.SecretHelmet);
        Assert.NotNull(nextHint);
        Assert.DoesNotContain("Пепельная корона", nextHint!, StringComparison.Ordinal);

        // Когда слот собран полностью, подсказки нет.
        foreach (SecretCosmeticItem item in SecretCosmeticsCatalog.ItemsFor(SecretCosmeticSlot.Helmet))
        {
            secrets.TryAcquire(item.Key);
        }

        Assert.Null(SecretCosmeticsEditor.HintLine(secrets, seed, PilotEditorParameter.SecretHelmet));
    }

    [Fact]
    public void PaletteOverride_ChangesOnlyRenderingCopy()
    {
        var appearance = PilotPresetCatalog.Create(PilotPresetId.Pilot);
        string originalSuit = appearance.SuitColor;
        SecretCosmeticItem palette = SecretCosmeticsCatalog.Find("secret_palette_toxic")!;
        SecretCosmeticItem helmet = SecretCosmeticsCatalog.Find("secret_helm_diver")!;

        Assert.False(SecretCosmeticsCatalog.ApplyPalette(appearance, null));
        Assert.False(SecretCosmeticsCatalog.ApplyPalette(appearance, helmet));
        Assert.Equal(originalSuit, appearance.SuitColor);

        // Отрисовка работает с копией: сам профиль не перекрашивается.
        var copy = appearance.Clone();
        Assert.True(SecretCosmeticsCatalog.ApplyPalette(copy, palette));
        Assert.Equal(palette.SuitHex, copy.SuitColor);
        Assert.Equal(palette.AccentHex, copy.AccentColor);
        Assert.Equal(palette.BootHex, copy.BootColor);
        Assert.True(copy.SuitColorCustom);
        Assert.Equal(originalSuit, appearance.SuitColor);
    }

    [Fact]
    public void Highlight_TitlesAndSourceLabelsAreReadable()
    {
        Assert.Equal("—", SecretCosmeticsCatalog.TitleOf(null));
        Assert.Equal("—", SecretCosmeticsCatalog.TitleOf("secret_missing"));
        Assert.False(string.IsNullOrWhiteSpace(SecretCosmeticsCatalog.TitleOf("secret_visor_ghost")));
        Assert.Equal("шлем", SecretCosmeticsCatalog.SlotTitle(SecretCosmeticSlot.Helmet));
        Assert.Equal("визор", SecretCosmeticsCatalog.SlotTitle(SecretCosmeticSlot.Glasses));
        Assert.Equal("патч", SecretCosmeticsCatalog.SlotTitle(SecretCosmeticSlot.Patch));
        Assert.Equal("цвета", SecretCosmeticsCatalog.SlotTitle(SecretCosmeticSlot.Palette));

        foreach (SecretCosmeticSource source in Enum.GetValues<SecretCosmeticSource>())
        {
            Assert.False(string.IsNullOrWhiteSpace(SecretCosmeticsCatalog.SourceTitle(source)));
        }
    }

    [Fact]
    public void CoreSecretSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string dir = Path.Combine(root!, "src", "Core", "PlayerEditor");
        string[] files =
        {
            Path.Combine(dir, "SecretCosmetics.cs"),
            Path.Combine(dir, "SecretCosmeticsState.cs"),
            Path.Combine(dir, "SecretCosmeticsEditor.cs"),
            Path.Combine(dir, "PlayerProfileJson.cs"),
        };

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
        };

        foreach (string file in files)
        {
            Assert.True(File.Exists(file), $"нет файла: {file}");
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static string? FindRepoRoot()
    {
        string? directory = AppContext.BaseDirectory;
        for (int i = 0; i < 10 && !string.IsNullOrEmpty(directory); i++)
        {
            if (File.Exists(Path.Combine(directory, "DarkSpace.sln")))
            {
                return directory;
            }

            directory = Path.GetDirectoryName(directory);
        }

        return null;
    }
}