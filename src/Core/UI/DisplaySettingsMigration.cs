using System;
using System.Globalization;
using System.Text.Json;

namespace DarkSpace.Core.UI;

/// <summary>
/// Терпимая к повреждениям (де)сериализация настроек экрана: вытаскивает секцию <c>display</c>
/// из общего <c>user://settings.json</c>, мигрирует старые файлы и не даёт одному битому полю
/// сбросить окно на значения по умолчанию.
/// </summary>
/// <remarks>
/// <para>
/// Чистая логика без Godot: покрыта unit-тестами. Используется
/// <see cref="DisplaySettings.TryFromJson"/>, <c>GameSettings.TryFromJson</c> (спасение секции
/// при повреждённом остальном файле) и <c>SettingsStore</c> (самовосстановление с диска).
/// </para>
/// <para>
/// Цена терпимости: неизвестные/некорректные поля просто не читаются, а <see cref="DisplaySettings.Normalize"/>
/// зажимает диапазоны. Поэтому ни строка вместо числа, ни имя enum вместо номера, ни
/// <c>"display": null</c> не ломают запуск.
/// </para>
/// </remarks>
public static class DisplaySettingsMigration
{
    /// <summary>Имя секции настроек экрана в <c>settings.json</c>.</summary>
    public const string DisplaySectionName = "display";

    /// <summary>Старое булево поле полноэкранного режима (до появления секции <c>display</c>).</summary>
    public const string LegacyFullscreenName = "fullscreen";

    private static readonly string[] DisplayFieldNames =
    {
        "windowMode",
        "windowWidth",
        "windowHeight",
        "windowX",
        "windowY",
        "stretchMode",
        "scaleMode",
        "stretchAxis",
        "aspect",
        "pixelPerfect",
        "vsync",
        "uiScale",
    };

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    /// <summary>
    /// Читает настройки экрана из полного документа <c>settings.json</c>: секция <c>display</c>
    /// имеет приоритет, при её отсутствии мигрирует старое поле <c>fullscreen</c>.
    /// </summary>
    /// <param name="json">Текст файла настроек (может быть <see langword="null"/> или битым).</param>
    /// <returns>Нормализованные настройки; при любой ошибке — безопасные значения по умолчанию.</returns>
    public static DisplaySettings FromSettingsJson(string? json)
        => TryFromSettingsJson(json, out DisplaySettings settings) ? settings : new DisplaySettings();

    /// <summary>
    /// Пытается прочитать настройки экрана из полного документа <c>settings.json</c> или из
    /// отдельного объекта секции <c>display</c>.
    /// </summary>
    /// <param name="json">Текст файла настроек или JSON секции.</param>
    /// <param name="settings">Результат: нормализованные настройки либо значения по умолчанию.</param>
    /// <returns><see langword="true"/>, если документ разобран как JSON-объект.</returns>
    public static bool TryFromSettingsJson(string? json, out DisplaySettings settings)
    {
        settings = new DisplaySettings();
        if (!TryParseDocument(json, out JsonDocument document))
        {
            return false;
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            JsonElement source = root;
            if (TryGetProperty(root, DisplaySectionName, out JsonElement section))
            {
                if (section.ValueKind != JsonValueKind.Object)
                {
                    // "display": null / строка / массив — файл валиден, но секции нет: безопасные дефолты.
                    settings.Normalize();
                    return true;
                }

                source = section;
            }
            else if (!LooksLikeDisplaySection(root))
            {
                // Полный settings.json без секции display: остаётся только старое поле fullscreen.
                if (TryGetProperty(root, LegacyFullscreenName, out JsonElement legacy)
                    && TryReadBool(legacy, out bool fullscreen))
                {
                    settings.WindowMode = fullscreen
                        ? DisplayWindowMode.Fullscreen
                        : DisplayWindowMode.Windowed;
                }

                settings.Normalize();
                return true;
            }

            ReadDisplay(source, settings);
            settings.Normalize();
            return true;
        }
    }

    /// <summary>
    /// Читает отдельный JSON-объект настроек экрана (без обёртки <c>settings.json</c>).
    /// </summary>
    /// <param name="json">JSON секции <c>display</c>.</param>
    /// <param name="settings">Результат: нормализованные настройки либо значения по умолчанию.</param>
    /// <returns><see langword="true"/>, если документ разобран как JSON-объект.</returns>
    public static bool TryFromDisplayJson(string? json, out DisplaySettings settings)
        => TryFromSettingsJson(json, out settings);

    /// <summary>
    /// Решает, надо ли восстановить настройки экрана с диска: в памяти оказались дефолты, а
    /// на диске лежат пользовательские значения. Так выход в меню/пересоздание UI не «сбрасывает» окно.
    /// </summary>
    /// <param name="inMemory">Текущие настройки экрана в памяти (может быть <see langword="null"/>).</param>
    /// <param name="persisted">Настройки, прочитанные с диска (может быть <see langword="null"/>).</param>
    /// <returns><see langword="true"/>, если имеет смысл заменить значения в памяти диском.</returns>
    public static bool ShouldRestore(DisplaySettings? inMemory, DisplaySettings? persisted)
    {
        if (persisted is null)
        {
            return false;
        }

        if (inMemory is null)
        {
            return true;
        }

        // Если игрок сам вернул дефолты, на диске тоже дефолты — восстанавливать нечего.
        return inMemory.MatchesDefaults && !persisted.MatchesDefaults;
    }

    private static void ReadDisplay(JsonElement section, DisplaySettings settings)
    {
        if (TryGetProperty(section, "version", out JsonElement version) && TryReadInt(version, out int parsedVersion))
        {
            settings.Version = parsedVersion;
        }

        bool hasWindowMode = TryGetProperty(section, "windowMode", out JsonElement windowMode);
        if (hasWindowMode && TryReadEnum(windowMode, out DisplayWindowMode parsedWindowMode))
        {
            settings.WindowMode = parsedWindowMode;
        }
        else if (TryGetProperty(section, LegacyFullscreenName, out JsonElement sectionFullscreen)
            && TryReadBool(sectionFullscreen, out bool sectionFullscreenValue))
        {
            // Файл промежуточной версии: секция есть, но режим окна ещё булев.
            settings.WindowMode = sectionFullscreenValue ? DisplayWindowMode.Fullscreen : DisplayWindowMode.Windowed;
        }

        if (TryGetProperty(section, "windowWidth", out JsonElement width) && TryReadInt(width, out int parsedWidth))
        {
            settings.WindowWidth = parsedWidth;
        }

        if (TryGetProperty(section, "windowHeight", out JsonElement height) && TryReadInt(height, out int parsedHeight))
        {
            settings.WindowHeight = parsedHeight;
        }

        // Позиция — необязательная пара: старый settings.json её не имеет, и окно тогда
        // остаётся там, куда его поставила ОС (никаких «магических» координат по умолчанию).
        if (TryGetProperty(section, "windowX", out JsonElement windowX)
            && TryReadInt(windowX, out int parsedWindowX))
        {
            settings.WindowX = parsedWindowX;
        }

        if (TryGetProperty(section, "windowY", out JsonElement windowY)
            && TryReadInt(windowY, out int parsedWindowY))
        {
            settings.WindowY = parsedWindowY;
        }

        if (TryGetProperty(section, "stretchMode", out JsonElement stretch)
            && TryReadEnum(stretch, out DisplayStretchMode parsedStretch))
        {
            settings.StretchMode = parsedStretch;
        }

        if (TryGetProperty(section, "scaleMode", out JsonElement scaleMode)
            && TryReadEnum(scaleMode, out DisplayScaleMode parsedScaleMode))
        {
            settings.ScaleMode = parsedScaleMode;
        }

        if (TryGetProperty(section, "stretchAxis", out JsonElement stretchAxis)
            && TryReadEnum(stretchAxis, out DisplayStretchAxis parsedStretchAxis))
        {
            settings.StretchAxis = parsedStretchAxis;
        }

        if (TryGetProperty(section, "aspect", out JsonElement aspect)
            && TryReadEnum(aspect, out DisplayStretchAspect parsedAspect))
        {
            settings.Aspect = parsedAspect;
        }

        if (TryGetProperty(section, "pixelPerfect", out JsonElement pixelPerfect)
            && TryReadBool(pixelPerfect, out bool parsedPixelPerfect))
        {
            settings.PixelPerfect = parsedPixelPerfect;
        }

        if (TryGetProperty(section, "vsync", out JsonElement vsync) && TryReadBool(vsync, out bool parsedVsync))
        {
            settings.VSync = parsedVsync;
        }

        if (TryGetProperty(section, "uiScale", out JsonElement uiScale) && TryReadInt(uiScale, out int parsedUiScale))
        {
            settings.UiScale = parsedUiScale;
        }
    }

    private static bool TryParseDocument(string? json, out JsonDocument document)
    {
        document = null!;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            document = JsonDocument.Parse(json, DocumentOptions);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool LooksLikeDisplaySection(JsonElement element)
    {
        foreach (string name in DisplayFieldNames)
        {
            if (TryGetProperty(element, name, out _))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static bool TryReadInt(JsonElement element, out int value)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Number:
                if (element.TryGetInt32(out value))
                {
                    return true;
                }

                if (element.TryGetDouble(out double number) && double.IsFinite(number))
                {
                    value = ToInt32Saturating(number);
                    return true;
                }

                break;

            case JsonValueKind.String:
                string? text = element.GetString();
                if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                {
                    return true;
                }

                if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)
                    && double.IsFinite(parsed))
                {
                    value = ToInt32Saturating(parsed);
                    return true;
                }

                break;
        }

        value = 0;
        return false;
    }

    /// <summary>
    /// Округляет число до <see cref="int"/> с насыщением. Приведение не влезающего в int
    /// <see cref="double"/> в C# даёт «мусор» (обычно <see cref="int.MinValue"/>), из-за чего
    /// огромный <c>windowWidth</c> зажимался бы в минимум окна вместо максимума.
    /// </summary>
    private static int ToInt32Saturating(double number)
    {
        double rounded = Math.Round(number, MidpointRounding.AwayFromZero);
        if (rounded >= int.MaxValue)
        {
            return int.MaxValue;
        }

        if (rounded <= int.MinValue)
        {
            return int.MinValue;
        }

        return (int)rounded;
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

            case JsonValueKind.Number:
                if (TryReadInt(element, out int number))
                {
                    value = number != 0;
                    return true;
                }

                break;

            case JsonValueKind.String:
                string? text = element.GetString()?.Trim();
                if (bool.TryParse(text, out value))
                {
                    return true;
                }

                if (text is "1" || MatchesWord(text, "yes") || MatchesWord(text, "on") || MatchesWord(text, "да"))
                {
                    value = true;
                    return true;
                }

                if (text is "0" || MatchesWord(text, "no") || MatchesWord(text, "off") || MatchesWord(text, "нет"))
                {
                    value = false;
                    return true;
                }

                break;
        }

        value = false;
        return false;
    }

    private static bool TryReadEnum<TEnum>(JsonElement element, out TEnum value)
        where TEnum : struct, Enum
    {
        if (TryReadInt(element, out int number))
        {
            value = (TEnum)Enum.ToObject(typeof(TEnum), number);
            return true;
        }

        if (element.ValueKind == JsonValueKind.String)
        {
            string? text = element.GetString();
            if (!string.IsNullOrWhiteSpace(text) && Enum.TryParse(text, ignoreCase: true, out value))
            {
                return true;
            }
        }

        value = default;
        return false;
    }

    private static bool MatchesWord(string? text, string word)
        => string.Equals(text, word, StringComparison.OrdinalIgnoreCase);
}