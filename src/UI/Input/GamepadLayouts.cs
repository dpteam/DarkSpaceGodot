using System;
using DarkSpace.Core.Input;
using Godot;
using GodotInput = Godot.Input;

namespace DarkSpace.UI.Input;

/// <summary>Определение раскладки геймпада по имени устройства и выбор устройства подсказок.</summary>
public static class GamepadLayouts
{
    /// <summary>Распознаёт Xbox / PlayStation / Generic по имени устройства Godot/SDL; по умолчанию Xbox.</summary>
    public static InputDeviceKind Detect(int deviceId)
    {
        string name = string.Empty;
        try
        {
            name = GodotInput.GetJoyName(deviceId) ?? string.Empty;
        }
        catch (Exception)
        {
            name = string.Empty;
        }

        return DetectByName(name);
    }

    /// <summary>Распознаёт раскладку по строке имени (чистая функция для тестов).</summary>
    public static InputDeviceKind DetectByName(string? deviceName)
    {
        string name = (deviceName ?? string.Empty).ToLowerInvariant();
        if (name.Length == 0)
        {
            return InputDeviceKind.GamepadXbox;
        }

        if (name.Contains("dualsense", StringComparison.Ordinal)
            || name.Contains("dualshock", StringComparison.Ordinal)
            || name.Contains("playstation", StringComparison.Ordinal)
            || name.Contains("wireless controller", StringComparison.Ordinal)
            || name.Contains("ps4", StringComparison.Ordinal)
            || name.Contains("ps5", StringComparison.Ordinal))
        {
            return InputDeviceKind.GamepadPlayStation;
        }

        if (name.Contains("xbox", StringComparison.Ordinal) || name.Contains("xinput", StringComparison.Ordinal))
        {
            return InputDeviceKind.GamepadXbox;
        }

        return InputDeviceKind.GamepadGeneric;
    }

    /// <summary>Итоговое устройство подсказок с учётом пользовательской настройки раскладки.</summary>
    public static InputDeviceKind ResolveHintDevice(InputDeviceKind lastDevice, HintLayout layout) => layout switch
    {
        HintLayout.Keyboard => InputDeviceKind.KeyboardMouse,
        HintLayout.Xbox => InputDeviceKind.GamepadXbox,
        HintLayout.PlayStation => InputDeviceKind.GamepadPlayStation,
        _ => lastDevice,
    };

    /// <summary>Проверяет, есть ли в шрифте символы PlayStation-глифов (✕○□△); иначе используется ASCII-fallback.</summary>
    public static bool FallbackFontSupportsPsGlyphs()
    {
        try
        {
            Font? font = ThemeDB.FallbackFont;
            if (font is null)
            {
                return false;
            }

            return font.HasChar('✕') && font.HasChar('○') && font.HasChar('□') && font.HasChar('△');
        }
        catch (Exception)
        {
            return false;
        }
    }
}
