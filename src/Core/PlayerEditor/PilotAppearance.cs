using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.PlayerEditor;

/// <summary>Форма тела колобка-пилота.</summary>
public enum PilotBodyShape
{
    /// <summary>Круглый классический колобок.</summary>
    Round = 0,

    /// <summary>Вытянутый вверх.</summary>
    Tall = 1,

    /// <summary>Приземистый и широкий.</summary>
    Squat = 2,

    /// <summary>Грушевидный: уже сверху, шире снизу.</summary>
    Pear = 3,
}

/// <summary>Тип одежды и амуниции пилота.</summary>
public enum PilotOutfitKind
{
    /// <summary>Скафандр.</summary>
    Suit = 0,

    /// <summary>Комбинезон.</summary>
    Jumpsuit = 1,

    /// <summary>Броня.</summary>
    Armor = 2,

    /// <summary>Роба и плащ.</summary>
    Robe = 3,
}

/// <summary>
/// Внешность колобка-пилота: форма и пропорции, цвета, косметика, одежда и тир отделки.
/// </summary>
/// <remarks>
/// <para>
/// Чистая модель без Godot-типов; пригодна для сохранения в JSON (<see cref="ToJson"/> /
/// <see cref="TryFromJson"/>), детерминированной генерации (<see cref="PilotPresetCatalog.CreateRandom"/>)
/// и будущего отображения в 3D-хабе, лобби, коопе и на скриншотах. Строковые поля всегда
/// нормализуются в <see cref="Normalize"/>: числа зажимаются в допустимые пределы, неизвестные
/// перечисления, цвета и id косметики заменяются безопасными значениями по умолчанию.
/// </para>
/// <para>
/// Все элементы косметики бесплатны и доступны сразу: тир одежды — только отделка (полоски,
/// кант, наплечники), он не влияет на характеристики и не требует покупок.
/// </para>
/// </remarks>
public sealed class PilotAppearance
{
    /// <summary>Текущая версия схемы JSON профиля.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Минимальный масштаб тела.</summary>
    public const float MinBodyScale = 0.80f;

    /// <summary>Максимальный масштаб тела.</summary>
    public const float MaxBodyScale = 1.25f;

    /// <summary>Минимальная толщина тела.</summary>
    public const float MinBodyThickness = 0.80f;

    /// <summary>Максимальная толщина тела.</summary>
    public const float MaxBodyThickness = 1.35f;

    /// <summary>Минимальный масштаб головы/лица.</summary>
    public const float MinHeadScale = 0.80f;

    /// <summary>Максимальный масштаб головы/лица.</summary>
    public const float MaxHeadScale = 1.30f;

    /// <summary>Минимальный тир отделки одежды.</summary>
    public const int MinOutfitTier = 1;

    /// <summary>Максимальный тир отделки одежды.</summary>
    public const int MaxOutfitTier = 3;

    /// <summary>Шаг изменения плавных параметров (масштаб/толщина/голова).</summary>
    public const float SizeStep = 0.05f;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Версия схемы JSON (сейчас <see cref="CurrentSchemaVersion"/>).</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Форма тела.</summary>
    public PilotBodyShape Shape { get; set; } = PilotBodyShape.Round;

    /// <summary>Общий масштаб тела (0.80..1.25).</summary>
    public float BodyScale { get; set; } = 1.0f;

    /// <summary>Толщина/ширина тела (0.80..1.35).</summary>
    public float BodyThickness { get; set; } = 1.0f;

    /// <summary>Масштаб головы и лица (0.80..1.30).</summary>
    public float HeadScale { get; set; } = 1.0f;

    /// <summary>Основной цвет колобка/комбинезона (<c>#RRGGBB</c>).</summary>
    public string PrimaryColor { get; set; } = PilotPaletteCatalog.DefaultPrimaryHex;

    /// <summary>Акцентный цвет: эмблема, кант, детали отделки (<c>#RRGGBB</c>).</summary>
    public string AccentColor { get; set; } = PilotPaletteCatalog.DefaultAccentHex;

    /// <summary>Цвет глаз/визора (<c>#RRGGBB</c>).</summary>
    public string EyeColor { get; set; } = PilotPaletteCatalog.DefaultEyeHex;

    /// <summary>Цвет обуви (<c>#RRGGBB</c>).</summary>
    public string BootColor { get; set; } = PilotPaletteCatalog.DefaultBootHex;

    /// <summary>Цвет скафандра/одежды (<c>#RRGGBB</c>).</summary>
    public string SuitColor { get; set; } = PilotPaletteCatalog.DefaultSuitHex;

    /// <summary>Основной цвет задан вручную (HEX-ввод или RGB-ползунки), а не выбран из палитры.</summary>
    public bool PrimaryColorCustom { get; set; }

    /// <summary>Акцентный цвет задан вручную (HEX-ввод или RGB-ползунки).</summary>
    public bool AccentColorCustom { get; set; }

    /// <summary>Цвет глаз задан вручную (HEX-ввод или RGB-ползунки).</summary>
    public bool EyeColorCustom { get; set; }

    /// <summary>Цвет обуви задан вручную (HEX-ввод или RGB-ползунки).</summary>
    public bool BootColorCustom { get; set; }

    /// <summary>Цвет скафандра задан вручную (HEX-ввод или RGB-ползунки).</summary>
    public bool SuitColorCustom { get; set; }

    /// <summary>Идентификатор нательного крестика из <see cref="PilotCrossCatalog"/> (по умолчанию «Атеист»).</summary>
    public string CrossId { get; set; } = PilotCrossCatalog.DefaultId;

    /// <summary>Идентификатор шляпы из <see cref="PilotCosmeticCatalog"/>.</summary>
    public string HatId { get; set; } = PilotCosmeticCatalog.HatNone;

    /// <summary>Идентификатор очков/визора из <see cref="PilotCosmeticCatalog"/>.</summary>
    public string GlassesId { get; set; } = PilotCosmeticCatalog.GlassesNone;

    /// <summary>Идентификатор усов/бороды из <see cref="PilotCosmeticCatalog"/>.</summary>
    public string MustacheId { get; set; } = PilotCosmeticCatalog.MustacheNone;

    /// <summary>Идентификатор антенны из <see cref="PilotCosmeticCatalog"/>.</summary>
    public string AntennaId { get; set; } = "antenna_short";

    /// <summary>Идентификатор рюкзака из <see cref="PilotCosmeticCatalog"/>.</summary>
    public string BackpackId { get; set; } = "backpack_pack";

    /// <summary>Идентификатор эмблемы из <see cref="PilotCosmeticCatalog"/>.</summary>
    public string EmblemId { get; set; } = PilotCosmeticCatalog.EmblemNone;

    /// <summary>Идентификатор плаща из <see cref="PilotCosmeticCatalog"/>.</summary>
    public string CloakId { get; set; } = PilotCosmeticCatalog.CloakNone;

    /// <summary>Тип одежды/амуниции.</summary>
    public PilotOutfitKind Outfit { get; set; } = PilotOutfitKind.Suit;

    /// <summary>Тир отделки одежды (1..3): полоски и кант, без влияния на силу.</summary>
    public int OutfitTier { get; set; } = 1;

    /// <summary>Внешность пилота по умолчанию (пресет «Пилот»).</summary>
    public static PilotAppearance Default => PilotPresetCatalog.Create(PilotPresetId.Pilot);

    /// <summary>Возвращает глубокую копию внешности.</summary>
    /// <returns>Новый экземпляр с теми же полями.</returns>
    public PilotAppearance Clone() => new()
    {
        SchemaVersion = SchemaVersion,
        Shape = Shape,
        BodyScale = BodyScale,
        BodyThickness = BodyThickness,
        HeadScale = HeadScale,
        PrimaryColor = PrimaryColor,
        AccentColor = AccentColor,
        EyeColor = EyeColor,
        BootColor = BootColor,
        SuitColor = SuitColor,
        PrimaryColorCustom = PrimaryColorCustom,
        AccentColorCustom = AccentColorCustom,
        EyeColorCustom = EyeColorCustom,
        BootColorCustom = BootColorCustom,
        SuitColorCustom = SuitColorCustom,
        CrossId = CrossId,
        HatId = HatId,
        GlassesId = GlassesId,
        MustacheId = MustacheId,
        AntennaId = AntennaId,
        BackpackId = BackpackId,
        EmblemId = EmblemId,
        CloakId = CloakId,
        Outfit = Outfit,
        OutfitTier = OutfitTier,
    };

    /// <summary>Копирует все поля из другой внешности (с нормализацией источника копии).</summary>
    /// <param name="source">Источник значений.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="source"/> равен <see langword="null"/>.</exception>
    public void CopyFrom(PilotAppearance source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var normalized = source.Clone();
        normalized.Normalize();
        SchemaVersion = CurrentSchemaVersion;
        Shape = normalized.Shape;
        BodyScale = normalized.BodyScale;
        BodyThickness = normalized.BodyThickness;
        HeadScale = normalized.HeadScale;
        PrimaryColor = normalized.PrimaryColor;
        AccentColor = normalized.AccentColor;
        EyeColor = normalized.EyeColor;
        BootColor = normalized.BootColor;
        SuitColor = normalized.SuitColor;
        PrimaryColorCustom = normalized.PrimaryColorCustom;
        AccentColorCustom = normalized.AccentColorCustom;
        EyeColorCustom = normalized.EyeColorCustom;
        BootColorCustom = normalized.BootColorCustom;
        SuitColorCustom = normalized.SuitColorCustom;
        CrossId = normalized.CrossId;
        HatId = normalized.HatId;
        GlassesId = normalized.GlassesId;
        MustacheId = normalized.MustacheId;
        AntennaId = normalized.AntennaId;
        BackpackId = normalized.BackpackId;
        EmblemId = normalized.EmblemId;
        CloakId = normalized.CloakId;
        Outfit = normalized.Outfit;
        OutfitTier = normalized.OutfitTier;
    }

    /// <summary>
    /// Приводит поля к допустимым значениям: чинит <see langword="null"/>, NaN/∞, перечисления,
    /// цвета, id косметики и зажимает числа и тир в пределы.
    /// </summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;

        if (!Enum.IsDefined(Shape))
        {
            Shape = PilotBodyShape.Round;
        }

        if (!Enum.IsDefined(Outfit))
        {
            Outfit = PilotOutfitKind.Suit;
        }

        BodyScale = ClampSize(BodyScale, 1.0f, MinBodyScale, MaxBodyScale);
        BodyThickness = ClampSize(BodyThickness, 1.0f, MinBodyThickness, MaxBodyThickness);
        HeadScale = ClampSize(HeadScale, 1.0f, MinHeadScale, MaxHeadScale);

        PrimaryColorCustom = NormalizeColorFlag(PrimaryColor, PilotPaletteCatalog.DefaultPrimaryHex, PrimaryColorCustom, out string primary);
        PrimaryColor = primary;
        AccentColorCustom = NormalizeColorFlag(AccentColor, PilotPaletteCatalog.DefaultAccentHex, AccentColorCustom, out string accent);
        AccentColor = accent;
        EyeColorCustom = NormalizeColorFlag(EyeColor, PilotPaletteCatalog.DefaultEyeHex, EyeColorCustom, out string eye);
        EyeColor = eye;
        BootColorCustom = NormalizeColorFlag(BootColor, PilotPaletteCatalog.DefaultBootHex, BootColorCustom, out string boot);
        BootColor = boot;
        SuitColorCustom = NormalizeColorFlag(SuitColor, PilotPaletteCatalog.DefaultSuitHex, SuitColorCustom, out string suit);
        SuitColor = suit;

        CrossId = PilotCrossCatalog.NormalizeId(CrossId);
        HatId = PilotCosmeticCatalog.NormalizeId(PilotCosmeticSlot.Hat, HatId);
        GlassesId = PilotCosmeticCatalog.NormalizeId(PilotCosmeticSlot.Glasses, GlassesId);
        MustacheId = PilotCosmeticCatalog.NormalizeId(PilotCosmeticSlot.Mustache, MustacheId);
        AntennaId = PilotCosmeticCatalog.NormalizeId(PilotCosmeticSlot.Antenna, AntennaId);
        BackpackId = PilotCosmeticCatalog.NormalizeId(PilotCosmeticSlot.Backpack, BackpackId);
        EmblemId = PilotCosmeticCatalog.NormalizeId(PilotCosmeticSlot.Emblem, EmblemId);
        CloakId = PilotCosmeticCatalog.NormalizeId(PilotCosmeticSlot.Cloak, CloakId);

        OutfitTier = Math.Clamp(OutfitTier, MinOutfitTier, MaxOutfitTier);
    }

    /// <summary>Цвет по умолчанию для указанного компонента внешности.</summary>
    /// <param name="slot">Компонент цвета.</param>
    /// <returns>HEX-цвет по умолчанию.</returns>
    public static string DefaultHex(PilotColorSlot slot) => slot switch
    {
        PilotColorSlot.Primary => PilotPaletteCatalog.DefaultPrimaryHex,
        PilotColorSlot.Accent => PilotPaletteCatalog.DefaultAccentHex,
        PilotColorSlot.Eye => PilotPaletteCatalog.DefaultEyeHex,
        PilotColorSlot.Boot => PilotPaletteCatalog.DefaultBootHex,
        _ => PilotPaletteCatalog.DefaultSuitHex,
    };

    /// <summary>Возвращает HEX-цвет компонента (нормализованный; для мусора — цвет по умолчанию).</summary>
    /// <param name="slot">Компонент цвета.</param>
    /// <returns>Цвет в формате <c>#RRGGBB</c>.</returns>
    public string GetColorHex(PilotColorSlot slot) => slot switch
    {
        PilotColorSlot.Primary => PilotPaletteCatalog.NormalizeHex(PrimaryColor, PilotPaletteCatalog.DefaultPrimaryHex),
        PilotColorSlot.Accent => PilotPaletteCatalog.NormalizeHex(AccentColor, PilotPaletteCatalog.DefaultAccentHex),
        PilotColorSlot.Eye => PilotPaletteCatalog.NormalizeHex(EyeColor, PilotPaletteCatalog.DefaultEyeHex),
        PilotColorSlot.Boot => PilotPaletteCatalog.NormalizeHex(BootColor, PilotPaletteCatalog.DefaultBootHex),
        _ => PilotPaletteCatalog.NormalizeHex(SuitColor, PilotPaletteCatalog.DefaultSuitHex),
    };

    /// <summary>Возвращает произвольный RGB-цвет компонента вместе с признаком «свой цвет».</summary>
    /// <param name="slot">Компонент цвета.</param>
    /// <returns>Значение цвета (для битого HEX — цвет по умолчанию).</returns>
    public PilotColorValue GetColor(PilotColorSlot slot)
    {
        string hex = GetColorHex(slot);
        PilotPaletteCatalog.TryParseHex(hex, out byte r, out byte g, out byte b);
        return new PilotColorValue(r, g, b, IsCustomColor(slot));
    }

    /// <summary>
    /// Задаёт произвольный RGB-цвет компонента (без немедленной полной нормализации внешности).
    /// </summary>
    /// <param name="slot">Компонент цвета.</param>
    /// <param name="color">Новое значение цвета (RGB 0..255 и признак «свой цвет»).</param>
    public void SetColor(PilotColorSlot slot, PilotColorValue color)
    {
        string hex = color.Hex;
        bool custom = color.IsCustom || PilotPaletteCatalog.FindByHex(hex) is null;
        switch (slot)
        {
            case PilotColorSlot.Primary:
                PrimaryColor = hex;
                PrimaryColorCustom = custom;
                break;
            case PilotColorSlot.Accent:
                AccentColor = hex;
                AccentColorCustom = custom;
                break;
            case PilotColorSlot.Eye:
                EyeColor = hex;
                EyeColorCustom = custom;
                break;
            case PilotColorSlot.Boot:
                BootColor = hex;
                BootColorCustom = custom;
                break;
            default:
                SuitColor = hex;
                SuitColorCustom = custom;
                break;
        }
    }

    /// <summary>
    /// Задаёт HEX-цвет компонента; битая строка отклоняется без изменения внешности.
    /// </summary>
    /// <param name="slot">Компонент цвета.</param>
    /// <param name="hex">Строка <c>#RRGGBB</c> или <c>RRGGBB</c>.</param>
    /// <param name="isCustom">Признак «свой цвет» (палитра передаёт <see langword="false"/>).</param>
    /// <returns><see langword="true"/>, если цвет корректен и применён.</returns>
    public bool SetColorHex(PilotColorSlot slot, string? hex, bool isCustom = true)
    {
        if (!PilotPaletteCatalog.TryParseHex(hex, out byte r, out byte g, out byte b))
        {
            return false;
        }

        string normalized = PilotPaletteCatalog.ToHex(r, g, b);
        SetColor(slot, new PilotColorValue(r, g, b, isCustom || PilotPaletteCatalog.FindByHex(normalized) is null));
        return true;
    }

    /// <summary>Выбран ли для компонента «свой цвет» (флаг или HEX вне палитры).</summary>
    /// <param name="slot">Компонент цвета.</param>
    /// <returns><see langword="true"/>, если цвет не является свотчем палитры.</returns>
    public bool IsCustomColor(PilotColorSlot slot) => slot switch
    {
        PilotColorSlot.Primary => PrimaryColorCustom || PilotPaletteCatalog.FindByHex(PrimaryColor) is null,
        PilotColorSlot.Accent => AccentColorCustom || PilotPaletteCatalog.FindByHex(AccentColor) is null,
        PilotColorSlot.Eye => EyeColorCustom || PilotPaletteCatalog.FindByHex(EyeColor) is null,
        PilotColorSlot.Boot => BootColorCustom || PilotPaletteCatalog.FindByHex(BootColor) is null,
        _ => SuitColorCustom || PilotPaletteCatalog.FindByHex(SuitColor) is null,
    };

    /// <summary>Сериализует внешность в отформатированный JSON (camelCase, инвариантная культура).</summary>
    /// <returns>Текст JSON профиля.</returns>
    public string ToJson()
    {
        Normalize();
        return JsonSerializer.Serialize(this, JsonOptions);
    }

    /// <summary>
    /// Разбирает JSON профиля и нормализует поля. Битый JSON или несовместимая версия схемы
    /// возвращают <see langword="false"/> и внешность по умолчанию.
    /// </summary>
    /// <param name="json">Текст JSON.</param>
    /// <param name="appearance">Разобранная нормализованная внешность (при ошибке — пресет «Пилот»).</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран и прошёл проверку схемы.</returns>
    public static bool TryFromJson(string? json, out PilotAppearance appearance)
    {
        appearance = PilotPresetCatalog.Create(PilotPresetId.Pilot);
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            PilotAppearance? parsed = JsonSerializer.Deserialize<PilotAppearance>(json, JsonOptions);
            if (parsed is null
                || parsed.SchemaVersion < 1
                || parsed.SchemaVersion > CurrentSchemaVersion)
            {
                return false;
            }

            parsed.Normalize();
            appearance = parsed;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            return false;
        }
    }

    private static bool NormalizeColorFlag(string? raw, string fallbackHex, bool custom, out string normalized)
    {
        if (!PilotPaletteCatalog.TryParseHex(raw, out byte r, out byte g, out byte b))
        {
            normalized = PilotPaletteCatalog.NormalizeHex(raw, fallbackHex);
            return false;
        }

        normalized = PilotPaletteCatalog.ToHex(r, g, b);
        // Цвет вне каталога палитры всегда считается «своим», даже если флаг пришёл из старого JSON без него.
        return custom || PilotPaletteCatalog.FindByHex(normalized) is null;
    }

    private static float ClampSize(float value, float fallback, float min, float max)
    {
        float safe = float.IsFinite(value) ? value : fallback;
        float clamped = Math.Clamp(safe, min, max);
        return (float)Math.Round(clamped, 2, MidpointRounding.AwayFromZero);
    }
}
