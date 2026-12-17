using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Accessibility;

/// <summary>Размер субтитров относительно базового кегля.</summary>
public enum SubtitleSize
{
    /// <summary>Мелкие субтитры (множитель 0.85).</summary>
    Small = 0,

    /// <summary>Средние субтитры (множитель 1.0).</summary>
    Medium = 1,

    /// <summary>Крупные субтитры (множитель 1.25).</summary>
    Large = 2,
}

/// <summary>Фон (подложка) субтитров.</summary>
public enum SubtitleBackground
{
    /// <summary>Без подложки (прозрачность 0).</summary>
    None = 0,

    /// <summary>Полупрозрачная тёмная подложка (прозрачность 0.55).</summary>
    Dim = 1,

    /// <summary>Плотная тёмная подложка (прозрачность 0.92).</summary>
    Solid = 2,
}

/// <summary>Стиль подтверждения опасных/длительных действий в подсказках.</summary>
public enum PromptStyle
{
    /// <summary>Удерживать кнопку (поведение по умолчанию).</summary>
    Hold = 0,

    /// <summary>Переключать нажатием без удержания.</summary>
    Toggle = 1,
}

/// <summary>Пресет чувствительности ввода (множитель к базовой чувствительности).</summary>
public enum InputSensitivityPreset
{
    /// <summary>Низкая чувствительность (множитель 0.75).</summary>
    Low = 0,

    /// <summary>Обычная чувствительность (множитель 1.0).</summary>
    Normal = 1,

    /// <summary>Высокая чувствительность (множитель 1.25).</summary>
    High = 2,
}

/// <summary>
/// Профиль доступности Phase 1: палитра для дальтонизма/высокого контраста, масштаб текста,
/// субтитры, снижение тряски/вспышек/движения, стиль подсказок (удержание/переключение),
/// автозапуск, звуковые подсказки и пресет чувствительности ввода.
/// </summary>
/// <remarks>
/// <para>
/// Чистая модель без Godot и без обращений к файловой системе: JSON-схема версии 1
/// (<see cref="CurrentSchemaVersion"/>), camelCase, инвариантная культура. <see cref="Normalize"/>
/// зажимает числа, чинит неизвестные enum/версию; <see cref="TryFromJson"/> дополнительно мигрирует
/// легаси-схему версии 0 (без <c>schemaVersion</c>, с плоскими полями вроде <c>textSize</c> и
/// <c>screenShake</c>). При повреждённом JSON возвращает <see langword="false"/> и дефолты.
/// </para>
/// <para>
/// Модель детерминирована: никаких случайностей, времени и хеш-кодов; одинаковый вход всегда даёт
/// одинаковый результат. Панель <c>AccessibilityPanel</c> и будущие потребители читают профиль
/// только на чтение и меняют его через явные сеттеры/шаги, а не через скрытое состояние.
/// </para>
/// </remarks>
public sealed class AccessibilityProfile
{
    /// <summary>Текущая версия схемы JSON.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Версия легаси-схемы (файл без <c>schemaVersion</c> или с нулём), подлежащая миграции.</summary>
    public const int LegacySchemaVersion = 0;

    /// <summary>Минимальный масштаб текста.</summary>
    public const float MinTextScale = 0.85f;

    /// <summary>Максимальный масштаб текста.</summary>
    public const float MaxTextScale = 1.5f;

    /// <summary>Масштаб текста по умолчанию.</summary>
    public const float DefaultTextScale = 1.0f;

    /// <summary>Шаг изменения масштаба текста в UI.</summary>
    public const float TextScaleStep = 0.05f;

    /// <summary>Минимальный множитель контраста субтитров.</summary>
    public const float MinSubtitleContrast = 1.0f;

    /// <summary>Максимальный множитель контраста субтитров.</summary>
    public const float MaxSubtitleContrast = 2.0f;

    /// <summary>Множитель контраста субтитров по умолчанию.</summary>
    public const float DefaultSubtitleContrast = 1.0f;

    /// <summary>Шаг изменения контраста субтитров в UI.</summary>
    public const float SubtitleContrastStep = 0.1f;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>Версия схемы JSON (всегда приводится к <see cref="CurrentSchemaVersion"/>).</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Режим цветового зрения/контраста палитры.</summary>
    public ColorVisionMode ColorVision { get; set; } = ColorVisionMode.None;

    /// <summary>Масштаб текста (0.85..1.5), по умолчанию 1.0.</summary>
    public float TextScale { get; set; } = DefaultTextScale;

    /// <summary>Показывать ли субтитры (по умолчанию включены).</summary>
    public bool SubtitlesEnabled { get; set; } = true;

    /// <summary>Размер субтитров (мелкий/средний/крупный).</summary>
    public SubtitleSize SubtitleSize { get; set; } = SubtitleSize.Medium;

    /// <summary>Фон (подложка) субтитров.</summary>
    public SubtitleBackground SubtitleBackground { get; set; } = SubtitleBackground.Dim;

    /// <summary>Множитель контраста текста субтитров (1.0..2.0), по умолчанию 1.0.</summary>
    public float SubtitleContrast { get; set; } = DefaultSubtitleContrast;

    /// <summary>Ослаблять ли тряску экрана (по умолчанию выключено).</summary>
    public bool ReduceScreenShake { get; set; }

    /// <summary>Ослаблять ли вспышки экрана (по умолчанию выключено).</summary>
    public bool ReduceFlash { get; set; }

    /// <summary>Уменьшать ли фоновое движение/анимации (по умолчанию выключено).</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Стиль подтверждения: удержание или переключение (по умолчанию удержание).</summary>
    public PromptStyle PromptStyle { get; set; } = PromptStyle.Hold;

    /// <summary>Разрешён ли автозапуск анимаций/последовательностей (по умолчанию включён).</summary>
    public bool AutoplayEnabled { get; set; } = true;

    /// <summary>Включены ли звуковые подсказки важных событий (по умолчанию включены).</summary>
    public bool AudioCuesEnabled { get; set; } = true;

    /// <summary>Пресет чувствительности ввода (по умолчанию обычный).</summary>
    public InputSensitivityPreset InputSensitivity { get; set; } = InputSensitivityPreset.Normal;

    /// <summary>Множитель размера субтитров, выведенный из <see cref="SubtitleSize"/>.</summary>
    [JsonIgnore]
    public float SubtitleScale => AccessibilityCatalog.SubtitleSizeScale(SubtitleSize);

    /// <summary>Прозрачность подложки субтитров, выведенная из <see cref="SubtitleBackground"/>.</summary>
    [JsonIgnore]
    public float SubtitleBackgroundAlpha => AccessibilityCatalog.SubtitleBackgroundAlpha(SubtitleBackground);

    /// <summary>Множитель чувствительности ввода, выведенный из <see cref="InputSensitivity"/>.</summary>
    [JsonIgnore]
    public float InputSensitivityMultiplier => AccessibilityCatalog.InputSensitivityMultiplier(InputSensitivity);

    /// <summary>Возвращает глубокую копию профиля.</summary>
    public AccessibilityProfile Clone() => new()
    {
        SchemaVersion = SchemaVersion,
        ColorVision = ColorVision,
        TextScale = TextScale,
        SubtitlesEnabled = SubtitlesEnabled,
        SubtitleSize = SubtitleSize,
        SubtitleBackground = SubtitleBackground,
        SubtitleContrast = SubtitleContrast,
        ReduceScreenShake = ReduceScreenShake,
        ReduceFlash = ReduceFlash,
        ReduceMotion = ReduceMotion,
        PromptStyle = PromptStyle,
        AutoplayEnabled = AutoplayEnabled,
        AudioCuesEnabled = AudioCuesEnabled,
        InputSensitivity = InputSensitivity,
    };

    /// <summary>Сбрасывает все поля профиля к значениям по умолчанию.</summary>
    public void ResetToDefaults()
    {
        SchemaVersion = CurrentSchemaVersion;
        ColorVision = ColorVisionMode.None;
        TextScale = DefaultTextScale;
        SubtitlesEnabled = true;
        SubtitleSize = SubtitleSize.Medium;
        SubtitleBackground = SubtitleBackground.Dim;
        SubtitleContrast = DefaultSubtitleContrast;
        ReduceScreenShake = false;
        ReduceFlash = false;
        ReduceMotion = false;
        PromptStyle = PromptStyle.Hold;
        AutoplayEnabled = true;
        AudioCuesEnabled = true;
        InputSensitivity = InputSensitivityPreset.Normal;
    }

    /// <summary>
    /// Приводит значения к допустимым диапазонам: версия схемы сбрасывается на текущую,
    /// неизвестные enum-значения заменяются дефолтами, масштаб текста зажимается в [0.85; 1.5],
    /// контраст субтитров — в [1.0; 2.0]; NaN/∞ заменяются значениями по умолчанию.
    /// </summary>
    public void Normalize()
    {
        if (SchemaVersion != CurrentSchemaVersion)
        {
            SchemaVersion = CurrentSchemaVersion;
        }

        if (!Enum.IsDefined(ColorVision))
        {
            ColorVision = ColorVisionMode.None;
        }

        if (!Enum.IsDefined(SubtitleSize))
        {
            SubtitleSize = SubtitleSize.Medium;
        }

        if (!Enum.IsDefined(SubtitleBackground))
        {
            SubtitleBackground = SubtitleBackground.Dim;
        }

        if (!Enum.IsDefined(PromptStyle))
        {
            PromptStyle = PromptStyle.Hold;
        }

        if (!Enum.IsDefined(InputSensitivity))
        {
            InputSensitivity = InputSensitivityPreset.Normal;
        }

        TextScale = ClampFloat(TextScale, DefaultTextScale, MinTextScale, MaxTextScale);
        SubtitleContrast = ClampFloat(
            SubtitleContrast,
            DefaultSubtitleContrast,
            MinSubtitleContrast,
            MaxSubtitleContrast);
    }

    /// <summary>Увеличивает (direction &gt; 0) или уменьшает (direction &lt; 0) масштаб текста на шаг UI с зажимом.</summary>
    /// <param name="direction">Направление шага; 0 — без изменений.</param>
    public void StepTextScale(int direction)
        => TextScale = StepFloat(
            TextScale,
            DefaultTextScale,
            MinTextScale,
            MaxTextScale,
            TextScaleStep,
            direction);

    /// <summary>Увеличивает (direction &gt; 0) или уменьшает (direction &lt; 0) контраст субтитров на шаг UI с зажимом.</summary>
    /// <param name="direction">Направление шага; 0 — без изменений.</param>
    public void StepSubtitleContrast(int direction)
        => SubtitleContrast = StepFloat(
            SubtitleContrast,
            DefaultSubtitleContrast,
            MinSubtitleContrast,
            MaxSubtitleContrast,
            SubtitleContrastStep,
            direction);

    /// <summary>Сериализует профиль в отформатированный JSON (camelCase, инвариантная культура).</summary>
    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    /// <summary>
    /// Разбирает JSON профиля доступности. Поддерживает схему версии 1 и мигрирует легаси-схему
    /// версии 0 (без <c>schemaVersion</c> или с нулём): плоские поля <c>colorBlindMode</c>,
    /// <c>textSize</c> (проценты), <c>screenShake</c>, <c>screenFlash</c>, <c>motion</c>,
    /// <c>subtitles</c>, <c>holdPrompts</c>, <c>autoplay</c>, <c>audioCues</c>, <c>sensitivity</c>.
    /// Новые поля имеют приоритет над легаси-дублями. При ошибке разбора возвращает
    /// <see langword="false"/> и профиль по умолчанию.
    /// </summary>
    /// <param name="json">Текст JSON.</param>
    /// <param name="profile">Результат (нормализованный) либо новый профиль по умолчанию при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out AccessibilityProfile profile)
    {
        profile = new AccessibilityProfile();
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(json, DocumentOptions);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            AccessibilityProfile? parsed = JsonSerializer.Deserialize<AccessibilityProfile>(json, JsonOptions);
            if (parsed is null)
            {
                return false;
            }

            int schemaVersion = ReadSchemaVersion(root);
            if (schemaVersion <= LegacySchemaVersion)
            {
                MigrateLegacyV0(root, parsed);
            }

            parsed.Normalize();
            profile = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    private static float ClampFloat(float value, float fallback, float min, float max)
        => float.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;

    private static float StepFloat(float value, float fallback, float min, float max, float step, int direction)
    {
        if (direction == 0)
        {
            return ClampFloat(value, fallback, min, max);
        }

        float current = ClampFloat(value, fallback, min, max);
        float raw = current + (Math.Sign(direction) * step);
        float snapped = MathF.Round(raw / step, MidpointRounding.AwayFromZero) * step;
        float clamped = Math.Clamp(snapped, min, max);
        return MathF.Round(clamped, 2, MidpointRounding.AwayFromZero);
    }

    private static int ReadSchemaVersion(JsonElement root)
    {
        if (!TryFindProperty(root, out JsonElement element, "schemaVersion"))
        {
            return LegacySchemaVersion;
        }

        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out int number))
        {
            return number;
        }

        if (element.ValueKind == JsonValueKind.String
            && int.TryParse(element.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
        {
            return parsed;
        }

        return LegacySchemaVersion;
    }

    /// <summary>
    /// Мигрирует легаси-схему версии 0: читает старые плоские ключи и заполняет только те новые
    /// поля, которых нет в JSON явно (новые поля имеют приоритет).
    /// </summary>
    private static void MigrateLegacyV0(JsonElement root, AccessibilityProfile parsed)
    {
        parsed.SchemaVersion = CurrentSchemaVersion;

        if (!root.TryGetProperty("colorVision", out _)
            && TryFindProperty(root, out JsonElement colorElement, "colorBlindMode", "colorblindMode")
            && TryParseLegacyColorVision(colorElement, out ColorVisionMode mode))
        {
            parsed.ColorVision = mode;
        }

        if (!root.TryGetProperty("textScale", out _)
            && TryFindProperty(root, out JsonElement textElement, "textSize")
            && TryReadDouble(textElement, out double percent)
            && double.IsFinite(percent)
            && percent > 0.0)
        {
            // В легаси-схеме размер текста хранился в процентах (100 = 1.0x).
            parsed.TextScale = (float)(percent / 100.0);
        }

        if (!root.TryGetProperty("subtitlesEnabled", out _)
            && TryFindProperty(root, out JsonElement subtitlesElement, "subtitles")
            && TryReadBool(subtitlesElement, out bool subtitles))
        {
            parsed.SubtitlesEnabled = subtitles;
        }

        if (!root.TryGetProperty("reduceScreenShake", out _)
            && TryFindProperty(root, out JsonElement shakeElement, "screenShake")
            && TryReadBool(shakeElement, out bool screenShake))
        {
            parsed.ReduceScreenShake = !screenShake;
        }

        if (!root.TryGetProperty("reduceFlash", out _)
            && TryFindProperty(root, out JsonElement flashElement, "screenFlash")
            && TryReadBool(flashElement, out bool screenFlash))
        {
            parsed.ReduceFlash = !screenFlash;
        }

        if (!root.TryGetProperty("reduceMotion", out _)
            && TryFindProperty(root, out JsonElement motionElement, "motion")
            && TryReadBool(motionElement, out bool motion))
        {
            parsed.ReduceMotion = !motion;
        }

        if (!root.TryGetProperty("promptStyle", out _)
            && TryFindProperty(root, out JsonElement holdElement, "holdPrompts")
            && TryReadBool(holdElement, out bool holdPrompts))
        {
            parsed.PromptStyle = holdPrompts ? PromptStyle.Hold : PromptStyle.Toggle;
        }

        if (!root.TryGetProperty("autoplayEnabled", out _)
            && TryFindProperty(root, out JsonElement autoplayElement, "autoplay")
            && TryReadBool(autoplayElement, out bool autoplay))
        {
            parsed.AutoplayEnabled = autoplay;
        }

        if (!root.TryGetProperty("audioCuesEnabled", out _)
            && TryFindProperty(root, out JsonElement cuesElement, "audioCues")
            && TryReadBool(cuesElement, out bool audioCues))
        {
            parsed.AudioCuesEnabled = audioCues;
        }

        if (!root.TryGetProperty("inputSensitivity", out _)
            && TryFindProperty(root, out JsonElement sensitivityElement, "sensitivity")
            && TryParseLegacySensitivity(sensitivityElement, out InputSensitivityPreset sensitivity))
        {
            parsed.InputSensitivity = sensitivity;
        }
    }

    private static bool TryFindProperty(JsonElement root, out JsonElement element, params string[] names)
    {
        for (int i = 0; i < names.Length; i++)
        {
            if (root.TryGetProperty(names[i], out element))
            {
                return true;
            }
        }

        foreach (JsonProperty property in root.EnumerateObject())
        {
            for (int i = 0; i < names.Length; i++)
            {
                if (string.Equals(property.Name, names[i], StringComparison.OrdinalIgnoreCase))
                {
                    element = property.Value;
                    return true;
                }
            }
        }

        element = default;
        return false;
    }

    private static bool TryReadBool(JsonElement element, out bool value)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.True:
                value = true;
                return true;
            case JsonValueKind.False:
                value = false;
                return true;
            case JsonValueKind.String:
                string? text = element.GetString()?.Trim();
                if (bool.TryParse(text, out bool parsed))
                {
                    value = parsed;
                    return true;
                }

                break;
        }

        value = false;
        return false;
    }

    private static bool TryReadDouble(JsonElement element, out double value)
    {
        if (element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out value))
        {
            return true;
        }

        if (element.ValueKind == JsonValueKind.String
            && double.TryParse(
                element.GetString()?.Trim(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out value))
        {
            return true;
        }

        value = 0.0;
        return false;
    }

    private static bool TryParseLegacyColorVision(JsonElement element, out ColorVisionMode mode)
    {
        mode = ColorVisionMode.None;
        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out int number))
        {
            if (number >= (int)ColorVisionMode.None && number <= (int)ColorVisionMode.HighContrast)
            {
                mode = (ColorVisionMode)number;
                return true;
            }

            return false;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        string normalized = NormalizeLegacyKey(element.GetString());
        switch (normalized)
        {
            case "none":
            case "normal":
            case "off":
                mode = ColorVisionMode.None;
                return true;
            case "protanopia":
            case "protan":
                mode = ColorVisionMode.Protanopia;
                return true;
            case "deuteranopia":
            case "deutan":
                mode = ColorVisionMode.Deuteranopia;
                return true;
            case "tritanopia":
            case "tritan":
                mode = ColorVisionMode.Tritanopia;
                return true;
            case "highcontrast":
            case "contrast":
                mode = ColorVisionMode.HighContrast;
                return true;
            default:
                return false;
        }
    }

    private static bool TryParseLegacySensitivity(JsonElement element, out InputSensitivityPreset preset)
    {
        preset = InputSensitivityPreset.Normal;
        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out int number))
        {
            if (number >= (int)InputSensitivityPreset.Low && number <= (int)InputSensitivityPreset.High)
            {
                preset = (InputSensitivityPreset)number;
                return true;
            }

            return false;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        switch (NormalizeLegacyKey(element.GetString()))
        {
            case "low":
            case "slow":
                preset = InputSensitivityPreset.Low;
                return true;
            case "normal":
            case "default":
                preset = InputSensitivityPreset.Normal;
                return true;
            case "high":
            case "fast":
                preset = InputSensitivityPreset.High;
                return true;
            default:
                return false;
        }
    }

    private static string NormalizeLegacyKey(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        return text.Trim()
            .Replace("-", string.Empty)
            .Replace("_", string.Empty)
            .Replace(" ", string.Empty)
            .ToLowerInvariant();
    }
}
