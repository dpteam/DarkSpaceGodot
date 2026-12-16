using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.PlayerEditor;

/// <summary>Параметр редактора внешности пилота (строка левого списка).</summary>
public enum PilotEditorParameter
{
    /// <summary>Форма тела.</summary>
    Shape = 0,

    /// <summary>Общий масштаб тела.</summary>
    BodyScale = 1,

    /// <summary>Толщина/ширина тела.</summary>
    BodyThickness = 2,

    /// <summary>Масштаб головы и лица.</summary>
    HeadScale = 3,

    /// <summary>Основной цвет колобка/комбинезона.</summary>
    PrimaryColor = 4,

    /// <summary>Акцентный цвет.</summary>
    AccentColor = 5,

    /// <summary>Цвет глаз/визора.</summary>
    EyeColor = 6,

    /// <summary>Цвет обуви.</summary>
    BootColor = 7,

    /// <summary>Цвет скафандра/одежды.</summary>
    SuitColor = 8,

    /// <summary>Шляпа.</summary>
    Hat = 9,

    /// <summary>Очки/визор.</summary>
    Glasses = 10,

    /// <summary>Усы/борода.</summary>
    Mustache = 11,

    /// <summary>Антенна.</summary>
    Antenna = 12,

    /// <summary>Рюкзак.</summary>
    Backpack = 13,

    /// <summary>Эмблема-глиф.</summary>
    Emblem = 14,

    /// <summary>Плащ.</summary>
    Cloak = 15,

    /// <summary>Тип одежды/амуниции.</summary>
    Outfit = 16,

    /// <summary>Тир отделки одежды (1..3).</summary>
    OutfitTier = 17,

    /// <summary>Готовый пресет (циклическое применение).</summary>
    Preset = 18,

    /// <summary>Действие «случайный образ по сиду» (не имеет значения-перечисления).</summary>
    RandomPreset = 19,

    /// <summary>Тип нательного крестика (включая «Атеист» — без креста).</summary>
    Cross = 20,

    /// <summary>Найденный в мире секретный шлем/корона.</summary>
    SecretHelmet = 21,

    /// <summary>Найденный в мире секретный визор/очки.</summary>
    SecretGlasses = 22,

    /// <summary>Найденный в мире патч-нашёвка на груди.</summary>
    SecretPatch = 23,

    /// <summary>Найденный в мире набор цветов скафандра.</summary>
    SecretPalette = 24,

    /// <summary>Строка прогресса коллекции находок (не имеет значения-перечисления).</summary>
    SecretCollection = 25,
}

/// <summary>Раздел левого списка редактора: заголовок и параметры в порядке показа.</summary>
/// <param name="Title">Заголовок раздела (верхний регистр).</param>
/// <param name="Parameters">Параметры раздела сверху вниз.</param>
public sealed record PilotEditorSection(string Title, IReadOnlyList<PilotEditorParameter> Parameters);

/// <summary>
/// Чистый каталог строк редактора пилота: разделы, подписи, значения и изменение параметров.
/// </summary>
/// <remarks>
/// Используется панелью <c>PlayerEditorPanel</c> и покрыт unit-тестами без запуска движка.
/// Все методы детерминированы, не зависят от культуры (числа форматируются через
/// <see cref="CultureInfo.InvariantCulture"/>) и нормализуют внешность после каждого изменения.
/// </remarks>
public static class PilotEditorCatalog
{
    private static readonly PilotEditorSection[] SectionsInternal =
    {
        new("ФОРМА И ПРОПОРЦИИ", new[]
        {
            PilotEditorParameter.Shape,
            PilotEditorParameter.BodyScale,
            PilotEditorParameter.BodyThickness,
            PilotEditorParameter.HeadScale,
        }),
        new("ЦВЕТА", new[]
        {
            PilotEditorParameter.PrimaryColor,
            PilotEditorParameter.AccentColor,
            PilotEditorParameter.EyeColor,
            PilotEditorParameter.BootColor,
            PilotEditorParameter.SuitColor,
        }),
        new("КОСМЕТИКА", new[]
        {
            PilotEditorParameter.Hat,
            PilotEditorParameter.Glasses,
            PilotEditorParameter.Mustache,
            PilotEditorParameter.Antenna,
            PilotEditorParameter.Backpack,
            PilotEditorParameter.Emblem,
            PilotEditorParameter.Cross,
            PilotEditorParameter.Cloak,
        }),
        new("ОДЕЖДА И АМУНИЦИЯ", new[]
        {
            PilotEditorParameter.Outfit,
            PilotEditorParameter.OutfitTier,
        }),
        new("ПРЕСЕТЫ", new[]
        {
            PilotEditorParameter.Preset,
            PilotEditorParameter.RandomPreset,
        }),
        new("НАХОДКИ", new[]
        {
            PilotEditorParameter.SecretHelmet,
            PilotEditorParameter.SecretGlasses,
            PilotEditorParameter.SecretPatch,
            PilotEditorParameter.SecretPalette,
            PilotEditorParameter.SecretCollection,
        }),
    };

    private static readonly PilotEditorParameter[] AllParametersInternal = BuildAllParameters();

    /// <summary>Разделы редактора в порядке отображения.</summary>
    public static IReadOnlyList<PilotEditorSection> Sections => SectionsInternal;

    /// <summary>Все интерактивные параметры в порядке списка.</summary>
    public static IReadOnlyList<PilotEditorParameter> AllParameters => AllParametersInternal;

    /// <summary>Подпись параметра для левого списка.</summary>
    /// <param name="parameter">Параметр редактора.</param>
    /// <returns>Русская подпись.</returns>
    public static string Label(PilotEditorParameter parameter) => parameter switch
    {
        PilotEditorParameter.Shape => "Форма",
        PilotEditorParameter.BodyScale => "Размер",
        PilotEditorParameter.BodyThickness => "Толщина",
        PilotEditorParameter.HeadScale => "Голова",
        PilotEditorParameter.PrimaryColor => "Цвет тела",
        PilotEditorParameter.AccentColor => "Цвет акцента",
        PilotEditorParameter.EyeColor => "Цвет глаз",
        PilotEditorParameter.BootColor => "Цвет обуви",
        PilotEditorParameter.SuitColor => "Цвет скафандра",
        PilotEditorParameter.Hat => "Шляпа",
        PilotEditorParameter.Glasses => "Очки",
        PilotEditorParameter.Mustache => "Усы",
        PilotEditorParameter.Antenna => "Антенна",
        PilotEditorParameter.Backpack => "Рюкзак",
        PilotEditorParameter.Emblem => "Эмблема",
        PilotEditorParameter.Cross => "Крестик",
        PilotEditorParameter.Cloak => "Плащ",
        PilotEditorParameter.Outfit => "Одежда",
        PilotEditorParameter.OutfitTier => "Тир отделки",
        PilotEditorParameter.Preset => "Пресет",
        PilotEditorParameter.RandomPreset => "Случайный образ",
        PilotEditorParameter.SecretHelmet => "Секретный шлем",
        PilotEditorParameter.SecretGlasses => "Секретный визор",
        PilotEditorParameter.SecretPatch => "Секретный патч",
        PilotEditorParameter.SecretPalette => "Набор цветов",
        PilotEditorParameter.SecretCollection => "Коллекция находок",
        _ => parameter.ToString(),
    };

    /// <summary>Отображаемое значение параметра для текущей внешности.</summary>
    /// <param name="appearance">Внешность пилота (не меняется).</param>
    /// <param name="parameter">Параметр редактора.</param>
    /// <returns>Короткая строка значения для правой части строки.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="appearance"/> равен <see langword="null"/>.</exception>
    public static string ValueText(PilotAppearance appearance, PilotEditorParameter parameter)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        var normalized = appearance.Clone();
        normalized.Normalize();
        switch (parameter)
        {
            case PilotEditorParameter.Shape:
                return ShapeTitle(normalized.Shape);
            case PilotEditorParameter.BodyScale:
                return FormatSize(normalized.BodyScale);
            case PilotEditorParameter.BodyThickness:
                return FormatSize(normalized.BodyThickness);
            case PilotEditorParameter.HeadScale:
                return FormatSize(normalized.HeadScale);
            case PilotEditorParameter.PrimaryColor:
                return ColorText(normalized.PrimaryColor, normalized.PrimaryColorCustom);
            case PilotEditorParameter.AccentColor:
                return ColorText(normalized.AccentColor, normalized.AccentColorCustom);
            case PilotEditorParameter.EyeColor:
                return ColorText(normalized.EyeColor, normalized.EyeColorCustom);
            case PilotEditorParameter.BootColor:
                return ColorText(normalized.BootColor, normalized.BootColorCustom);
            case PilotEditorParameter.SuitColor:
                return ColorText(normalized.SuitColor, normalized.SuitColorCustom);
            case PilotEditorParameter.Hat:
                return PilotCosmeticCatalog.TitleOf(PilotCosmeticSlot.Hat, normalized.HatId);
            case PilotEditorParameter.Glasses:
                return PilotCosmeticCatalog.TitleOf(PilotCosmeticSlot.Glasses, normalized.GlassesId);
            case PilotEditorParameter.Mustache:
                return PilotCosmeticCatalog.TitleOf(PilotCosmeticSlot.Mustache, normalized.MustacheId);
            case PilotEditorParameter.Antenna:
                return PilotCosmeticCatalog.TitleOf(PilotCosmeticSlot.Antenna, normalized.AntennaId);
            case PilotEditorParameter.Backpack:
                return PilotCosmeticCatalog.TitleOf(PilotCosmeticSlot.Backpack, normalized.BackpackId);
            case PilotEditorParameter.Emblem:
                return PilotCosmeticCatalog.TitleOf(PilotCosmeticSlot.Emblem, normalized.EmblemId);
            case PilotEditorParameter.Cross:
                return PilotCrossCatalog.TitleOf(normalized.CrossId);
            case PilotEditorParameter.Cloak:
                return PilotCosmeticCatalog.TitleOf(PilotCosmeticSlot.Cloak, normalized.CloakId);
            case PilotEditorParameter.Outfit:
                return OutfitTitle(normalized.Outfit);
            case PilotEditorParameter.OutfitTier:
                return TierTitle(normalized.OutfitTier);
            case PilotEditorParameter.Preset:
                PilotPresetId? detected = PilotPresetCatalog.Detect(normalized);
                return detected is null
                    ? "Вручную"
                    : $"Пресет «{PilotPresetCatalog.Get(detected.Value).Title}»";
            case PilotEditorParameter.RandomPreset:
                return "Случайный по сиду";
            case PilotEditorParameter.SecretHelmet:
            case PilotEditorParameter.SecretGlasses:
            case PilotEditorParameter.SecretPatch:
            case PilotEditorParameter.SecretPalette:
                // Внешность не знает о находках: значение показывает панель по профилю.
                return SecretCosmeticsCatalog.EmptyTitle;
            case PilotEditorParameter.SecretCollection:
                return "Прогресс в профиле";
            default:
                return string.Empty;
        }
    }

    /// <summary>
    /// Изменяет значение параметра на шаг (влево/вправо, LB/RB). Для пресета — сразу применяет
    /// следующий/предыдущий пресет (из ручного режима — первый или последний).
    /// </summary>
    /// <param name="appearance">Изменяемая внешность (мутирует и нормализует объект).</param>
    /// <param name="parameter">Параметр редактора.</param>
    /// <param name="direction">Направление: положительное — вперёд/больше, отрицательное — назад/меньше.</param>
    /// <returns><see langword="true"/>, если значение изменилось.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="appearance"/> равен <see langword="null"/>.</exception>
    public static bool Adjust(PilotAppearance appearance, PilotEditorParameter parameter, int direction)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        if (direction == 0 || parameter == PilotEditorParameter.RandomPreset)
        {
            return false;
        }

        appearance.Normalize();
        var before = appearance.Clone();
        switch (parameter)
        {
            case PilotEditorParameter.Shape:
                appearance.Shape = CycleEnum(appearance.Shape, direction);
                break;
            case PilotEditorParameter.BodyScale:
                appearance.BodyScale = ClampStep(
                    appearance.BodyScale + (direction * PilotAppearance.SizeStep),
                    PilotAppearance.MinBodyScale,
                    PilotAppearance.MaxBodyScale);
                break;
            case PilotEditorParameter.BodyThickness:
                appearance.BodyThickness = ClampStep(
                    appearance.BodyThickness + (direction * PilotAppearance.SizeStep),
                    PilotAppearance.MinBodyThickness,
                    PilotAppearance.MaxBodyThickness);
                break;
            case PilotEditorParameter.HeadScale:
                appearance.HeadScale = ClampStep(
                    appearance.HeadScale + (direction * PilotAppearance.SizeStep),
                    PilotAppearance.MinHeadScale,
                    PilotAppearance.MaxHeadScale);
                break;
            case PilotEditorParameter.PrimaryColor:
                appearance.SetColorHex(PilotColorSlot.Primary, PilotPaletteCatalog.CycleHex(appearance.PrimaryColor, direction), isCustom: false);
                break;
            case PilotEditorParameter.AccentColor:
                appearance.SetColorHex(PilotColorSlot.Accent, PilotPaletteCatalog.CycleHex(appearance.AccentColor, direction), isCustom: false);
                break;
            case PilotEditorParameter.EyeColor:
                appearance.SetColorHex(PilotColorSlot.Eye, PilotPaletteCatalog.CycleHex(appearance.EyeColor, direction), isCustom: false);
                break;
            case PilotEditorParameter.BootColor:
                appearance.SetColorHex(PilotColorSlot.Boot, PilotPaletteCatalog.CycleHex(appearance.BootColor, direction), isCustom: false);
                break;
            case PilotEditorParameter.SuitColor:
                appearance.SetColorHex(PilotColorSlot.Suit, PilotPaletteCatalog.CycleHex(appearance.SuitColor, direction), isCustom: false);
                break;
            case PilotEditorParameter.Hat:
                appearance.HatId = PilotCosmeticCatalog.CycleId(PilotCosmeticSlot.Hat, appearance.HatId, direction);
                break;
            case PilotEditorParameter.Glasses:
                appearance.GlassesId = PilotCosmeticCatalog.CycleId(PilotCosmeticSlot.Glasses, appearance.GlassesId, direction);
                break;
            case PilotEditorParameter.Mustache:
                appearance.MustacheId = PilotCosmeticCatalog.CycleId(PilotCosmeticSlot.Mustache, appearance.MustacheId, direction);
                break;
            case PilotEditorParameter.Antenna:
                appearance.AntennaId = PilotCosmeticCatalog.CycleId(PilotCosmeticSlot.Antenna, appearance.AntennaId, direction);
                break;
            case PilotEditorParameter.Backpack:
                appearance.BackpackId = PilotCosmeticCatalog.CycleId(PilotCosmeticSlot.Backpack, appearance.BackpackId, direction);
                break;
            case PilotEditorParameter.Emblem:
                appearance.EmblemId = PilotCosmeticCatalog.CycleId(PilotCosmeticSlot.Emblem, appearance.EmblemId, direction);
                break;
            case PilotEditorParameter.Cross:
                appearance.CrossId = PilotCrossCatalog.CycleId(appearance.CrossId, direction);
                break;
            case PilotEditorParameter.Cloak:
                appearance.CloakId = PilotCosmeticCatalog.CycleId(PilotCosmeticSlot.Cloak, appearance.CloakId, direction);
                break;
            case PilotEditorParameter.Outfit:
                appearance.Outfit = CycleEnum(appearance.Outfit, direction);
                break;
            case PilotEditorParameter.OutfitTier:
                appearance.OutfitTier = WrapTier(appearance.OutfitTier, direction);
                break;
            case PilotEditorParameter.Preset:
                PilotPresetId? detected = PilotPresetCatalog.Detect(appearance);
                PilotPresetCatalog.Apply(appearance, PilotPresetCatalog.Cycle(detected, direction));
                break;
        }

        appearance.Normalize();
        return !PilotPresetCatalog.Matches(before, appearance);
    }

    /// <summary>
    /// Действие Enter/Space/A для выбранной строки: применяет пресет/следующее значение,
    /// а для строки «Случайный образ» — детерминированно генерирует внешность от сида.
    /// </summary>
    /// <param name="appearance">Изменяемая внешность.</param>
    /// <param name="parameter">Выбранный параметр.</param>
    /// <param name="randomSeed">Сид для случайного образа (используется только для <see cref="PilotEditorParameter.RandomPreset"/>).</param>
    /// <returns><see langword="true"/>, если внешность изменилась.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="appearance"/> равен <see langword="null"/>.</exception>
    public static bool Activate(PilotAppearance appearance, PilotEditorParameter parameter, ulong randomSeed)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        if (parameter == PilotEditorParameter.RandomPreset)
        {
            appearance.Normalize();
            var before = appearance.Clone();
            PilotPresetCatalog.ApplyRandom(appearance, randomSeed);
            return !PilotPresetCatalog.Matches(before, appearance);
        }

        return Adjust(appearance, parameter, 1);
    }

    /// <summary>Название формы тела.</summary>
    /// <param name="shape">Форма тела.</param>
    /// <returns>Русское название.</returns>
    public static string ShapeTitle(PilotBodyShape shape) => shape switch
    {
        PilotBodyShape.Round => "Круглый",
        PilotBodyShape.Tall => "Вытянутый",
        PilotBodyShape.Squat => "Приземистый",
        PilotBodyShape.Pear => "Грушевидный",
        _ => "Круглый",
    };

    /// <summary>Название типа одежды.</summary>
    /// <param name="outfit">Тип одежды.</param>
    /// <returns>Русское название.</returns>
    public static string OutfitTitle(PilotOutfitKind outfit) => outfit switch
    {
        PilotOutfitKind.Suit => "Скафандр",
        PilotOutfitKind.Jumpsuit => "Комбинезон",
        PilotOutfitKind.Armor => "Броня",
        PilotOutfitKind.Robe => "Роба-плащ",
        _ => "Скафандр",
    };

    /// <summary>Название тира отделки одежды.</summary>
    /// <param name="tier">Тир 1..3.</param>
    /// <returns>Русское название с пояснением.</returns>
    public static string TierTitle(int tier) => Math.Clamp(tier, PilotAppearance.MinOutfitTier, PilotAppearance.MaxOutfitTier) switch
    {
        1 => "Тир 1 · базовый",
        2 => "Тир 2 · с кантом",
        _ => "Тир 3 · парадный",
    };

    private static string FormatSize(float value)
        => value.ToString("0.00", CultureInfo.InvariantCulture) + "×";

    /// <summary>
    /// Сопоставляет параметр-цвет редактора с цветовым слотом внешности.
    /// </summary>
    /// <param name="parameter">Параметр редактора.</param>
    /// <param name="slot">Слот цвета при успехе.</param>
    /// <returns><see langword="true"/>, если параметр является одним из пяти цветов.</returns>
    public static bool TryGetColorSlot(PilotEditorParameter parameter, out PilotColorSlot slot)
    {
        switch (parameter)
        {
            case PilotEditorParameter.PrimaryColor:
                slot = PilotColorSlot.Primary;
                return true;
            case PilotEditorParameter.AccentColor:
                slot = PilotColorSlot.Accent;
                return true;
            case PilotEditorParameter.EyeColor:
                slot = PilotColorSlot.Eye;
                return true;
            case PilotEditorParameter.BootColor:
                slot = PilotColorSlot.Boot;
                return true;
            case PilotEditorParameter.SuitColor:
                slot = PilotColorSlot.Suit;
                return true;
            default:
                slot = PilotColorSlot.Primary;
                return false;
        }
    }

    private static string ColorText(string hex, bool isCustom)
    {
        PilotColorSwatch? swatch = PilotPaletteCatalog.FindByHex(hex);
        if (isCustom || swatch is null)
        {
            return $"Свой {hex}";
        }

        return $"{swatch.Title} {hex}";
    }

    private static TEnum CycleEnum<TEnum>(TEnum value, int direction)
        where TEnum : struct, Enum
    {
        Array values = Enum.GetValues(typeof(TEnum));
        int count = values.Length;
        int index = Math.Clamp(Convert.ToInt32(value, CultureInfo.InvariantCulture), 0, count - 1);
        int next = ((index + direction) % count + count) % count;
        return (TEnum)values.GetValue(next)!;
    }

    private static int WrapTier(int tier, int direction)
    {
        int min = PilotAppearance.MinOutfitTier;
        int max = PilotAppearance.MaxOutfitTier;
        int count = max - min + 1;
        int index = Math.Clamp(tier, min, max) - min;
        int next = ((index + direction) % count + count) % count;
        return min + next;
    }

    private static float ClampStep(float value, float min, float max)
    {
        float safe = float.IsFinite(value) ? value : min;
        float clamped = Math.Clamp(safe, min, max);
        return (float)Math.Round(clamped, 2, MidpointRounding.AwayFromZero);
    }

    private static PilotEditorParameter[] BuildAllParameters()
    {
        var list = new List<PilotEditorParameter>();
        foreach (PilotEditorSection section in SectionsInternal)
        {
            foreach (PilotEditorParameter parameter in section.Parameters)
            {
                list.Add(parameter);
            }
        }

        return list.ToArray();
    }
}
