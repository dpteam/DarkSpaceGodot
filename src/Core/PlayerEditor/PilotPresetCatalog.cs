using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.PlayerEditor;

/// <summary>Идентификаторы готовых пресетов внешности пилота.</summary>
public enum PilotPresetId
{
    /// <summary>Пилот: классический оранжевый колобок в скафандре.</summary>
    Pilot = 0,

    /// <summary>Пилигрим: шляпа, роба, борода и длинный плащ.</summary>
    Pilgrim = 1,

    /// <summary>Техник: каска, очки, комбинезон и ремонтный ранец.</summary>
    Technician = 2,

    /// <summary>Торговец: цилиндр, монокль, усы и грузовой короб.</summary>
    Merchant = 3,

    /// <summary>Фанат Архитектора: митра, визор, роба и знак Архитектора.</summary>
    ArchitectFan = 4,

    /// <summary>Офицер Ордена: фуражка, броня, крест и плащ.</summary>
    OrderOfficer = 5,

    /// <summary>Цвет DPT 1: фирменный синий <c>#0088FF</c> на теле и скафандре.</summary>
    DptColor1 = 6,

    /// <summary>Цвет DPT 2: фирменный синий <c>#0080FF</c> на теле и скафандре.</summary>
    DptColor2 = 7,
}

/// <summary>Готовый пресет внешности пилота.</summary>
/// <param name="Id">Идентификатор пресета.</param>
/// <param name="Code">Стабильный строковый код (латиница, kebab-case).</param>
/// <param name="Title">Название пресета для интерфейса.</param>
/// <param name="Description">Короткое описание образа.</param>
/// <param name="Appearance">Нормализованная внешность пресета.</param>
public sealed record PilotPreset(PilotPresetId Id, string Code, string Title, string Description, PilotAppearance Appearance);

/// <summary>
/// Каталог готовых пресетов пилота и детерминированная случайная генерация по сиду.
/// </summary>
/// <remarks>
/// Генерация случайного образа использует только <see cref="DeterministicRandom"/> и
/// <see cref="SeedHelper"/> (без стандартного ГПСЧ): один и тот же сид всегда даёт одинаковую
/// внешность независимо от платформы и рантайма. Все пресеты и косметика бесплатны и не требуют
/// прогресса.
/// </remarks>
public static class PilotPresetCatalog
{
    private const string RandomSalt = "player-editor-random";
    private const float SizeTolerance = 0.001f;

    private static readonly PilotPreset[] PresetsInternal = BuildPresets();

    /// <summary>Все пресеты в порядке интерфейса.</summary>
    public static IReadOnlyList<PilotPreset> All => PresetsInternal;

    /// <summary>
    /// Возвращает пресет по идентификатору (неизвестный id даёт «Пилот»).
    /// </summary>
    /// <param name="id">Идентификатор пресета.</param>
    /// <returns>Описание пресета.</returns>
    public static PilotPreset Get(PilotPresetId id)
    {
        foreach (PilotPreset preset in PresetsInternal)
        {
            if (preset.Id == id)
            {
                return preset;
            }
        }

        return PresetsInternal[0];
    }

    /// <summary>Ищет пресет по строковому коду (без учёта регистра).</summary>
    /// <param name="code">Код пресета, например <c>order-officer</c>.</param>
    /// <returns>Найденный пресет или <see langword="null"/>.</returns>
    public static PilotPreset? FindByCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        string trimmed = code.Trim();
        foreach (PilotPreset preset in PresetsInternal)
        {
            if (string.Equals(preset.Code, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return preset;
            }
        }

        return null;
    }

    /// <summary>Создаёт копию внешности пресета (нормализована).</summary>
    /// <param name="id">Идентификатор пресета.</param>
    /// <returns>Новый экземпляр <see cref="PilotAppearance"/>.</returns>
    public static PilotAppearance Create(PilotPresetId id) => Get(id).Appearance.Clone();

    /// <summary>Применяет пресет к существующей внешности (мутирует объект).</summary>
    /// <param name="target">Изменяемая внешность.</param>
    /// <param name="id">Идентификатор пресета.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="target"/> равен <see langword="null"/>.</exception>
    public static void Apply(PilotAppearance target, PilotPresetId id)
    {
        ArgumentNullException.ThrowIfNull(target);
        target.CopyFrom(Get(id).Appearance);
    }

    /// <summary>Следующий идентификатор пресета по кругу.</summary>
    /// <param name="current">Текущий идентификатор (или <see langword="null"/> для ручного режима).</param>
    /// <param name="direction">Шаг: положительный — вперёд, отрицательный — назад.</param>
    /// <returns>Идентификатор выбранного пресета.</returns>
    public static PilotPresetId Cycle(PilotPresetId? current, int direction)
    {
        int count = PresetsInternal.Length;
        if (current is null)
        {
            return direction >= 0 ? PresetsInternal[0].Id : PresetsInternal[count - 1].Id;
        }

        int index = 0;
        for (int i = 0; i < count; i++)
        {
            if (PresetsInternal[i].Id == current.Value)
            {
                index = i;
                break;
            }
        }

        int next = ((index + direction) % count + count) % count;
        return PresetsInternal[next].Id;
    }

    /// <summary>
    /// Определяет, какой пресет совпадает с внешностью (с допуском на округление размеров).
    /// </summary>
    /// <param name="appearance">Проверяемая внешность.</param>
    /// <returns>Идентификатор совпавшего пресета либо <see langword="null"/> для ручной настройки.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="appearance"/> равен <see langword="null"/>.</exception>
    public static PilotPresetId? Detect(PilotAppearance appearance)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        var normalized = appearance.Clone();
        normalized.Normalize();
        foreach (PilotPreset preset in PresetsInternal)
        {
            if (Matches(normalized, preset.Appearance))
            {
                return preset.Id;
            }
        }

        return null;
    }

    /// <summary>
    /// Строит детерминированную случайную внешность от сида (без стандартного ГПСЧ).
    /// Одинаковый сид всегда даёт одинаковый результат; параметры нормализованы каталогом.
    /// </summary>
    /// <param name="seed">Корневой сид (например, мировой сид и счётчик нажатий).</param>
    /// <returns>Новая нормализованная внешность в пределах допустимых значений.</returns>
    public static PilotAppearance CreateRandom(ulong seed)
    {
        var rng = new DeterministicRandom(SeedHelper.Combine(seed, RandomSalt));
        var appearance = new PilotAppearance
        {
            Shape = (PilotBodyShape)rng.NextInt(4),
            BodyScale = RandomSize(rng, PilotAppearance.MinBodyScale, PilotAppearance.MaxBodyScale),
            BodyThickness = RandomSize(rng, PilotAppearance.MinBodyThickness, PilotAppearance.MaxBodyThickness),
            HeadScale = RandomSize(rng, PilotAppearance.MinHeadScale, PilotAppearance.MaxHeadScale),
            PrimaryColor = PickSwatch(rng),
            AccentColor = PickSwatch(rng),
            EyeColor = PickSwatch(rng),
            BootColor = PickSwatch(rng),
            SuitColor = PickSwatch(rng),
            CrossId = PickCross(rng),
            HatId = PickCosmetic(rng, PilotCosmeticSlot.Hat, 0.28),
            GlassesId = PickCosmetic(rng, PilotCosmeticSlot.Glasses, 0.30),
            MustacheId = PickCosmetic(rng, PilotCosmeticSlot.Mustache, 0.55),
            AntennaId = PickCosmetic(rng, PilotCosmeticSlot.Antenna, 0.35),
            BackpackId = PickCosmetic(rng, PilotCosmeticSlot.Backpack, 0.35),
            EmblemId = PickCosmetic(rng, PilotCosmeticSlot.Emblem, 0.30),
            CloakId = PickCosmetic(rng, PilotCosmeticSlot.Cloak, 0.45),
            Outfit = (PilotOutfitKind)rng.NextInt(4),
            OutfitTier = rng.NextInt(PilotAppearance.MinOutfitTier, PilotAppearance.MaxOutfitTier + 1),
        };
        appearance.Normalize();
        return appearance;
    }

    /// <summary>Применяет детерминированную случайную внешность к существующему объекту.</summary>
    /// <param name="target">Изменяемая внешность.</param>
    /// <param name="seed">Корневой сид.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="target"/> равен <see langword="null"/>.</exception>
    public static void ApplyRandom(PilotAppearance target, ulong seed)
    {
        ArgumentNullException.ThrowIfNull(target);
        target.CopyFrom(CreateRandom(seed));
    }

    /// <summary>Сравнивает две нормализованные внешности по всем полям.</summary>
    /// <param name="left">Первая внешность.</param>
    /// <param name="right">Вторая внешность.</param>
    /// <returns><see langword="true"/>, если все поля совпадают (размеры — с допуском 0.001).</returns>
    public static bool Matches(PilotAppearance left, PilotAppearance right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return left.Shape == right.Shape
            && MathF.Abs(left.BodyScale - right.BodyScale) <= SizeTolerance
            && MathF.Abs(left.BodyThickness - right.BodyThickness) <= SizeTolerance
            && MathF.Abs(left.HeadScale - right.HeadScale) <= SizeTolerance
            && string.Equals(left.PrimaryColor, right.PrimaryColor, StringComparison.OrdinalIgnoreCase)
            && string.Equals(left.AccentColor, right.AccentColor, StringComparison.OrdinalIgnoreCase)
            && string.Equals(left.EyeColor, right.EyeColor, StringComparison.OrdinalIgnoreCase)
            && string.Equals(left.BootColor, right.BootColor, StringComparison.OrdinalIgnoreCase)
            && string.Equals(left.SuitColor, right.SuitColor, StringComparison.OrdinalIgnoreCase)
            && left.PrimaryColorCustom == right.PrimaryColorCustom
            && left.AccentColorCustom == right.AccentColorCustom
            && left.EyeColorCustom == right.EyeColorCustom
            && left.BootColorCustom == right.BootColorCustom
            && left.SuitColorCustom == right.SuitColorCustom
            && string.Equals(left.CrossId, right.CrossId, StringComparison.Ordinal)
            && string.Equals(left.HatId, right.HatId, StringComparison.Ordinal)
            && string.Equals(left.GlassesId, right.GlassesId, StringComparison.Ordinal)
            && string.Equals(left.MustacheId, right.MustacheId, StringComparison.Ordinal)
            && string.Equals(left.AntennaId, right.AntennaId, StringComparison.Ordinal)
            && string.Equals(left.BackpackId, right.BackpackId, StringComparison.Ordinal)
            && string.Equals(left.EmblemId, right.EmblemId, StringComparison.Ordinal)
            && string.Equals(left.CloakId, right.CloakId, StringComparison.Ordinal)
            && left.Outfit == right.Outfit
            && left.OutfitTier == right.OutfitTier;
    }

    private static PilotPreset[] BuildPresets()
    {
        var presets = new[]
        {
            MakePreset(
                PilotPresetId.Pilot,
                "pilot",
                "Пилот",
                "Классический оранжевый колобок-пилот в скафандре с короткой антенной и рюкзаком.",
                new PilotAppearance
                {
                    Shape = PilotBodyShape.Round,
                    BodyScale = 1.00f,
                    BodyThickness = 1.00f,
                    HeadScale = 1.00f,
                    PrimaryColor = "#FFC773",
                    AccentColor = "#26E3FF",
                    EyeColor = "#E8EEF2",
                    BootColor = "#273142",
                    SuitColor = "#FF9433",
                    HatId = PilotCosmeticCatalog.HatNone,
                    GlassesId = PilotCosmeticCatalog.GlassesNone,
                    MustacheId = PilotCosmeticCatalog.MustacheNone,
                    AntennaId = "antenna_short",
                    BackpackId = "backpack_pack",
                    EmblemId = PilotCosmeticCatalog.EmblemNone,
                    CloakId = PilotCosmeticCatalog.CloakNone,
                    CrossId = PilotCrossCatalog.Atheist,
                    Outfit = PilotOutfitKind.Suit,
                    OutfitTier = 1,
                }),
            MakePreset(
                PilotPresetId.Pilgrim,
                "pilgrim",
                "Пилигрим",
                "Странник в робе и широкополой шляпе: борода, православный крест, знак Архитектора и длинный плащ.",
                new PilotAppearance
                {
                    Shape = PilotBodyShape.Tall,
                    BodyScale = 1.05f,
                    BodyThickness = 0.95f,
                    HeadScale = 1.00f,
                    PrimaryColor = "#D9A066",
                    AccentColor = "#D9B44A",
                    EyeColor = "#9FE8FF",
                    BootColor = "#8A5A36",
                    SuitColor = "#8A5A36",
                    HatId = "hat_wide",
                    GlassesId = PilotCosmeticCatalog.GlassesNone,
                    MustacheId = "mustache_beard",
                    AntennaId = PilotCosmeticCatalog.AntennaNone,
                    BackpackId = "backpack_pack",
                    EmblemId = "emblem_arch",
                    CloakId = "cloak_long",
                    CrossId = PilotCrossCatalog.Orthodox,
                    Outfit = PilotOutfitKind.Robe,
                    OutfitTier = 2,
                }),
            MakePreset(
                PilotPresetId.Technician,
                "technician",
                "Техник",
                "Приземистый мастер в каске и очках, с ремонтным ранцем и шестернёй на груди.",
                new PilotAppearance
                {
                    Shape = PilotBodyShape.Squat,
                    BodyScale = 0.95f,
                    BodyThickness = 1.10f,
                    HeadScale = 1.05f,
                    PrimaryColor = "#FFC34D",
                    AccentColor = "#F0E05A",
                    EyeColor = "#9FE8FF",
                    BootColor = "#273142",
                    SuitColor = "#2CC9B8",
                    HatId = "hat_hardhat",
                    GlassesId = "glasses_goggles",
                    MustacheId = "mustache_thin",
                    AntennaId = "antenna_twin",
                    BackpackId = "backpack_tool",
                    EmblemId = "emblem_gear",
                    CloakId = PilotCosmeticCatalog.CloakNone,
                    CrossId = PilotCrossCatalog.Atheist,
                    Outfit = PilotOutfitKind.Jumpsuit,
                    OutfitTier = 2,
                }),
            MakePreset(
                PilotPresetId.Merchant,
                "merchant",
                "Торговец",
                "Господин в цилиндре и монокле: пышные усы, зелёный костюм и грузовой короб за спиной.",
                new PilotAppearance
                {
                    Shape = PilotBodyShape.Round,
                    BodyScale = 1.02f,
                    BodyThickness = 1.08f,
                    HeadScale = 0.95f,
                    PrimaryColor = "#D9A066",
                    AccentColor = "#D9B44A",
                    EyeColor = "#F0E05A",
                    BootColor = "#8A5A36",
                    SuitColor = "#3FA65C",
                    HatId = "hat_tophat",
                    GlassesId = "glasses_monocle",
                    MustacheId = "mustache_handlebar",
                    AntennaId = PilotCosmeticCatalog.AntennaNone,
                    BackpackId = "backpack_crate",
                    EmblemId = "emblem_coin",
                    CloakId = PilotCosmeticCatalog.CloakNone,
                    CrossId = PilotCrossCatalog.Atheist,
                    Outfit = PilotOutfitKind.Jumpsuit,
                    OutfitTier = 3,
                }),
            MakePreset(
                PilotPresetId.ArchitectFan,
                "architect-fan",
                "Фанат Архитектора",
                "Восторг Архитектора-16: митра, визор, роба, архитекторский крест и знак Архитектора на груди.",
                new PilotAppearance
                {
                    Shape = PilotBodyShape.Round,
                    BodyScale = 1.00f,
                    BodyThickness = 1.00f,
                    HeadScale = 1.05f,
                    PrimaryColor = "#FFC34D",
                    AccentColor = "#26E3FF",
                    EyeColor = "#26E3FF",
                    BootColor = "#273142",
                    SuitColor = "#FF9433",
                    HatId = "hat_miter",
                    GlassesId = "glasses_visor",
                    MustacheId = PilotCosmeticCatalog.MustacheNone,
                    AntennaId = "antenna_short",
                    BackpackId = "backpack_pack",
                    EmblemId = "emblem_arch",
                    CloakId = "cloak_short",
                    CrossId = PilotCrossCatalog.Architect,
                    Outfit = PilotOutfitKind.Robe,
                    OutfitTier = 2,
                }),
            MakePreset(
                PilotPresetId.OrderOfficer,
                "order-officer",
                "Офицер Ордена",
                "Строгий офицер в тёмно-синей броне, фуражке с кокардой, орденском кресте и плаще с крестом Ордена.",
                new PilotAppearance
                {
                    Shape = PilotBodyShape.Tall,
                    BodyScale = 1.08f,
                    BodyThickness = 1.00f,
                    HeadScale = 1.00f,
                    PrimaryColor = "#E8EEF2",
                    AccentColor = "#D9B44A",
                    EyeColor = "#9FE8FF",
                    BootColor = "#273142",
                    SuitColor = "#1F3A6E",
                    HatId = "hat_officer",
                    GlassesId = PilotCosmeticCatalog.GlassesNone,
                    MustacheId = "mustache_thin",
                    AntennaId = PilotCosmeticCatalog.AntennaNone,
                    BackpackId = PilotCosmeticCatalog.BackpackNone,
                    EmblemId = "emblem_cross",
                    CloakId = "cloak_tattered",
                    CrossId = PilotCrossCatalog.Order,
                    Outfit = PilotOutfitKind.Armor,
                    OutfitTier = 3,
                }),
            MakePreset(
                PilotPresetId.DptColor1,
                "dpt-color-1",
                "Цвет DPT 1",
                "Фирменный синий DPT 1 (#0088FF): тело и скафандр пилота в точном цвете #0088FF.",
                new PilotAppearance
                {
                    Shape = PilotBodyShape.Round,
                    BodyScale = 1.00f,
                    BodyThickness = 1.00f,
                    HeadScale = 1.00f,
                    PrimaryColor = PilotPaletteCatalog.DptColor1Hex,
                    AccentColor = PilotPaletteCatalog.DefaultEyeHex,
                    EyeColor = PilotPaletteCatalog.DefaultEyeHex,
                    BootColor = PilotPaletteCatalog.DefaultBootHex,
                    SuitColor = PilotPaletteCatalog.DptColor1Hex,
                    HatId = PilotCosmeticCatalog.HatNone,
                    GlassesId = PilotCosmeticCatalog.GlassesNone,
                    MustacheId = PilotCosmeticCatalog.MustacheNone,
                    AntennaId = "antenna_short",
                    BackpackId = "backpack_pack",
                    EmblemId = PilotCosmeticCatalog.EmblemNone,
                    CloakId = PilotCosmeticCatalog.CloakNone,
                    CrossId = PilotCrossCatalog.Atheist,
                    Outfit = PilotOutfitKind.Suit,
                    OutfitTier = 1,
                }),
            MakePreset(
                PilotPresetId.DptColor2,
                "dpt-color-2",
                "Цвет DPT 2",
                "Фирменный синий DPT 2 (#0080FF): тело и скафандр пилота в точном цвете #0080FF.",
                new PilotAppearance
                {
                    Shape = PilotBodyShape.Round,
                    BodyScale = 1.00f,
                    BodyThickness = 1.00f,
                    HeadScale = 1.00f,
                    PrimaryColor = PilotPaletteCatalog.DptColor2Hex,
                    AccentColor = PilotPaletteCatalog.DefaultEyeHex,
                    EyeColor = PilotPaletteCatalog.DefaultEyeHex,
                    BootColor = PilotPaletteCatalog.DefaultBootHex,
                    SuitColor = PilotPaletteCatalog.DptColor2Hex,
                    HatId = PilotCosmeticCatalog.HatNone,
                    GlassesId = PilotCosmeticCatalog.GlassesNone,
                    MustacheId = PilotCosmeticCatalog.MustacheNone,
                    AntennaId = "antenna_short",
                    BackpackId = "backpack_pack",
                    EmblemId = PilotCosmeticCatalog.EmblemNone,
                    CloakId = PilotCosmeticCatalog.CloakNone,
                    CrossId = PilotCrossCatalog.Atheist,
                    Outfit = PilotOutfitKind.Suit,
                    OutfitTier = 1,
                }),
        };

        foreach (PilotPreset preset in presets)
        {
            preset.Appearance.Normalize();
        }

        return presets;
    }

    private static PilotPreset MakePreset(
        PilotPresetId id,
        string code,
        string title,
        string description,
        PilotAppearance appearance)
        => new(id, code, title, description, appearance);

    private static float RandomSize(DeterministicRandom rng, float min, float max)
    {
        int steps = (int)MathF.Round((max - min) / PilotAppearance.SizeStep);
        int k = rng.NextInt(steps + 1);
        return min + (k * PilotAppearance.SizeStep);
    }

    private static string PickSwatch(DeterministicRandom rng)
    {
        IReadOnlyList<PilotColorSwatch> swatches = PilotPaletteCatalog.Swatches;
        return swatches[rng.NextInt(swatches.Count)].Hex;
    }

    private static string PickCross(DeterministicRandom rng)
    {
        if (rng.NextDouble() < 0.35)
        {
            return PilotCrossCatalog.Atheist;
        }

        int count = PilotCrossCatalog.All.Count;
        int index = rng.NextInt(count - 1);
        return PilotCrossCatalog.All[index].Id;
    }

    private static string PickCosmetic(DeterministicRandom rng, PilotCosmeticSlot slot, double noneChance)
    {
        if (rng.NextDouble() < noneChance)
        {
            return PilotCosmeticCatalog.DefaultId(slot);
        }

        IReadOnlyList<PilotCosmeticItem> items = PilotCosmeticCatalog.ItemsFor(slot);
        if (items.Count <= 1)
        {
            return PilotCosmeticCatalog.DefaultId(slot);
        }

        // Первый элемент каждого слота — «пустой», поэтому выбираем из остальных.
        int index = 1 + rng.NextInt(items.Count - 1);
        return items[index].Id;
    }
}
