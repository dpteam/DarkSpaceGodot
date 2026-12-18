using System;
using System.Collections.Generic;
using DarkSpace.Core.Cameras;

namespace DarkSpace.Core.Input;

/// <summary>
/// Настройки управления (чувствительность, мёртвые зоны, инверсия, вибрация, удержание,
/// раскладка подсказок и задел override-привязок). Сериализуются вложенным свойством
/// <c>controls</c> в <c>settings.json</c>; старый файл без секции даёт значения по умолчанию.
/// </summary>
public sealed class ControlsSettings
{
    public const float MinSensitivity = 0.5f;
    public const float MaxSensitivity = 2.0f;
    public const float DefaultSensitivity = 1.0f;
    public const float MinDeadzone = 0.0f;
    public const float MaxDeadzone = 0.35f;
    public const float DefaultDeadzone = 0.10f;
    public const float MinExponent = 1.0f;
    public const float MaxExponent = 3.0f;
    public const float DefaultExponent = 1.6f;
    public const float DefaultMouseSensitivity = 1.0f;
    public const float DefaultStickSensitivity = 1.0f;
    public const float DefaultLookSensitivity = 1.0f;

    /// <summary>Профиль новой игры из главного меню. В сетевой игре профиль задаёт хост.</summary>
    public FlightProfile FlightProfile { get; set; } = FlightProfile.ClassicElite;

    /// <summary>Раскладка подсказок/глифов: авто по последнему устройству, клавиатура, Xbox, PlayStation.</summary>
    public HintLayout HintLayout { get; set; } = HintLayout.Auto;

    /// <summary>Множитель чувствительности мыши в полёте (0.5..2.0).</summary>
    public float MouseSensitivity { get; set; } = DefaultMouseSensitivity;

    /// <summary>Множитель чувствительности стика в полёте (0.5..2.0).</summary>
    public float StickSensitivity { get; set; } = DefaultStickSensitivity;

    /// <summary>Пользовательская мёртвая зона стика (0..0.35).</summary>
    public float StickDeadzone { get; set; } = DefaultDeadzone;

    /// <summary>Экспонента стика (1.0..3.0).</summary>
    public float StickExponent { get; set; } = DefaultExponent;

    /// <summary>Множитель чувствительности обзора на станции (0.5..2.0).</summary>
    public float LookSensitivity { get; set; } = DefaultLookSensitivity;

    /// <summary>Инверсия тангажа стика/мыши в полёте.</summary>
    public bool InvertFlightY { get; set; }

    /// <summary>Инверсия вертикального обзора на станции.</summary>
    public bool InvertLookY { get; set; }

    /// <summary>Вибрация геймпада.</summary>
    public bool VibrationEnabled { get; set; } = true;

    /// <summary>Подтверждение удержанием (расторжение контракта, выход с корня на геймпаде).</summary>
    public bool HoldToConfirm { get; set; } = true;

    /// <summary>Требовать удержание Esc и для выхода с корня полёта/станции на клавиатуре (легаси: выкл).</summary>
    public bool HoldToExitKeyboard { get; set; }

    /// <summary>Показывать строку подсказок на HUD.</summary>
    public bool ShowHints { get; set; } = true;

    /// <summary>Схема стиков полёта (задел Phase 4).</summary>
    public FlightStickLayout StickLayout { get; set; } = FlightStickLayout.PitchYawRoll;

    /// <summary>Переопределения привязок (ключ — имя действия; пусто по умолчанию).</summary>
    public Dictionary<string, Binding[]> Bindings { get; set; } = new();

    /// <summary>
    /// Выбранный вид корабля в полёте (кабина/снаружи). Сохраняется в <c>settings.json</c>, чтобы
    /// выбор игрока пережил перезапуск; на снимки симуляции и golden-хеш не влияет.
    /// </summary>
    public FlightViewMode FlightView { get; set; } = FlightViewMode.Cockpit;

    /// <summary>Возвращает глубокую копию настроек управления.</summary>
    public ControlsSettings Clone()
    {
        var copy = new ControlsSettings
        {
            FlightProfile = FlightProfile,
            HintLayout = HintLayout,
            MouseSensitivity = MouseSensitivity,
            StickSensitivity = StickSensitivity,
            StickDeadzone = StickDeadzone,
            StickExponent = StickExponent,
            LookSensitivity = LookSensitivity,
            InvertFlightY = InvertFlightY,
            InvertLookY = InvertLookY,
            VibrationEnabled = VibrationEnabled,
            HoldToConfirm = HoldToConfirm,
            HoldToExitKeyboard = HoldToExitKeyboard,
            ShowHints = ShowHints,
            StickLayout = StickLayout,
            FlightView = FlightView,
            Bindings = new Dictionary<string, Binding[]>(StringComparer.OrdinalIgnoreCase),
        };

        if (Bindings is not null)
        {
            foreach (KeyValuePair<string, Binding[]> pair in Bindings)
            {
                if (pair.Value is null)
                {
                    continue;
                }

                var copyBindings = new Binding[pair.Value.Length];
                Array.Copy(pair.Value, copyBindings, pair.Value.Length);
                copy.Bindings[pair.Key] = copyBindings;
            }
        }

        return copy;
    }

    /// <summary>Сбрасывает настройки управления к значениям по умолчанию (не трогая звук/видео).</summary>
    public void ResetToDefaults()
    {
        FlightProfile = FlightProfile.ClassicElite;
        HintLayout = HintLayout.Auto;
        MouseSensitivity = DefaultMouseSensitivity;
        StickSensitivity = DefaultStickSensitivity;
        StickDeadzone = DefaultDeadzone;
        StickExponent = DefaultExponent;
        LookSensitivity = DefaultLookSensitivity;
        InvertFlightY = false;
        InvertLookY = false;
        VibrationEnabled = true;
        HoldToConfirm = true;
        HoldToExitKeyboard = false;
        ShowHints = true;
        StickLayout = FlightStickLayout.PitchYawRoll;
        FlightView = FlightViewMode.Cockpit;
        Bindings.Clear();
    }

    /// <summary>Клампит значения в допустимые диапазоны; NaN/∞ заменяются дефолтами.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(FlightProfile))
        {
            FlightProfile = FlightProfile.ClassicElite;
        }

        if (!Enum.IsDefined(HintLayout))
        {
            HintLayout = HintLayout.Auto;
        }

        if (!Enum.IsDefined(StickLayout))
        {
            StickLayout = FlightStickLayout.PitchYawRoll;
        }

        if (!Enum.IsDefined(FlightView))
        {
            FlightView = FlightViewMode.Cockpit;
        }

        MouseSensitivity = ClampFloat(MouseSensitivity, DefaultMouseSensitivity, MinSensitivity, MaxSensitivity);
        StickSensitivity = ClampFloat(StickSensitivity, DefaultStickSensitivity, MinSensitivity, MaxSensitivity);
        LookSensitivity = ClampFloat(LookSensitivity, DefaultLookSensitivity, MinSensitivity, MaxSensitivity);
        StickDeadzone = ClampFloat(StickDeadzone, DefaultDeadzone, MinDeadzone, MaxDeadzone);
        StickExponent = ClampFloat(StickExponent, DefaultExponent, MinExponent, MaxExponent);

        if (Bindings is null)
        {
            Bindings = new Dictionary<string, Binding[]>(StringComparer.OrdinalIgnoreCase);
        }
        else
        {
            var cleaned = new Dictionary<string, Binding[]>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, Binding[]> pair in Bindings)
            {
                if (pair.Value is not null && pair.Value.Length > 0 && InputActionNames.TryParseActionName(pair.Key, out _))
                {
                    cleaned[pair.Key] = pair.Value;
                }
            }

            Bindings = cleaned;
        }
    }

    private static float ClampFloat(float value, float fallback, float min, float max)
    {
        if (!float.IsFinite(value))
        {
            return fallback;
        }

        return Math.Clamp(value, min, max);
    }
}
