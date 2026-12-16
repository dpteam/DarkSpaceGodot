using System;
using System.Globalization;
using DarkSpace.Core.Input;
using DarkSpace.Core.Landing;

namespace DarkSpace.Core.Surface;

/// <summary>Чистые культуронезависимые форматы HUD прогулки по поверхности.</summary>
public static class SurfaceHudFormatter
{
    /// <summary>Форматирует скорость в м/с: «3.4 м/с».</summary>
    /// <param name="metersPerSecond">Скорость, м/с.</param>
    public static string SpeedMetersPerSecond(double metersPerSecond)
    {
        double value = double.IsFinite(metersPerSecond) ? Math.Max(0.0, metersPerSecond) : 0.0;
        return value.ToString("0.0", CultureInfo.InvariantCulture) + " м/с";
    }

    /// <summary>Форматирует температуру поверхности: «+15°C», «-120°C».</summary>
    /// <param name="celsius">Температура, °C.</param>
    public static string Temperature(double celsius)
    {
        double value = double.IsFinite(celsius) ? celsius : 0.0;
        string number = value.ToString("0", CultureInfo.InvariantCulture);
        return (value >= 0.0 ? "+" : string.Empty) + number + "°C";
    }

    /// <summary>Форматирует счётчик находок: «Находки 2/5».</summary>
    /// <param name="collected">Собрано.</param>
    /// <param name="total">Всего коллекционных точек.</param>
    public static string Collected(int collected, int total)
        => "Находки " + Math.Clamp(collected, 0, Math.Max(0, total)).ToString(CultureInfo.InvariantCulture)
            + "/" + Math.Max(0, total).ToString(CultureInfo.InvariantCulture);

    /// <summary>Форматирует оставшееся время смены: «07:42» (часы сворачиваются в минуты).</summary>
    /// <param name="remainingSeconds">Остаток, секунды.</param>
    public static string TimeRemaining(double remainingSeconds)
    {
        double value = double.IsFinite(remainingSeconds) ? Math.Max(0.0, remainingSeconds) : 0.0;
        int totalSeconds = (int)Math.Floor(value);
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        return minutes.ToString("00", CultureInfo.InvariantCulture) + ":"
            + seconds.ToString("00", CultureInfo.InvariantCulture);
    }

    /// <summary>Строка взаимодействия с глифом действия: «[E] — Сесть в корабль» / «(A) — …».</summary>
    /// <param name="promptText">Текст действия без клавиши.</param>
    /// <param name="action">Действие ввода (обычно <see cref="InputAction.UiInteract"/>).</param>
    /// <param name="device">Устройство ввода.</param>
    /// <param name="asciiOnly">ASCII-глифы.</param>
    public static string Prompt(string promptText, InputAction action, InputDeviceKind device, bool asciiOnly)
        => PromptFormatter.Prompt(action, device, asciiOnly) + " — " + promptText;

    /// <summary>Короткая подсказка управления прогулкой под устройство ввода.</summary>
    /// <param name="device">Устройство ввода.</param>
    /// <param name="asciiOnly">ASCII-глифы.</param>
    public static string ControlsHint(InputDeviceKind device, bool asciiOnly)
    {
        if (device == InputDeviceKind.KeyboardMouse)
        {
            return "WASD — идти · Shift — бег · Ctrl — красться · Space — прыжок · Z — вид · E — действие · Esc — пауза";
        }

        return PromptFormatter.Format(
            "{move_forward} — идти · {sprint} — бег · {sneak} — красться · {interact} — взаимодействие · {view} — вид · {pause} — пауза",
            device,
            asciiOnly);
    }

    /// <summary>
    /// Строка режима обзора и скрытности: «ВИД: 1-е лицо · КРАДЁШСЯ · шум 4 м · лёд».
    /// </summary>
    /// <param name="firstPerson">Включено ли первое лицо.</param>
    /// <param name="sneaking">Крадётся ли игрок.</param>
    /// <param name="audibleRadiusMeters">Радиус слышимости шагов, метры.</param>
    /// <param name="ground">Тип грунта под ногами.</param>
    public static string StealthLine(bool firstPerson, bool sneaking, double audibleRadiusMeters, SurfaceGroundKind ground)
    {
        string view = firstPerson ? "ВИД: 1-е лицо" : "ВИД: 3-е лицо";
        string mode = sneaking ? "КРАДЁШЬСЯ" : "ИДЁШЬ";
        double radius = double.IsFinite(audibleRadiusMeters) ? Math.Max(0.0, audibleRadiusMeters) : 0.0;
        string noise = "шум " + radius.ToString("0", CultureInfo.InvariantCulture) + " м";
        return view + " · " + mode + " · " + noise + " · " + SurfaceGroundModel.Title(ground);
    }

    /// <summary>Строка состояния поверхности: планета, координаты, гравитация, температура, высота.</summary>
    /// <param name="planetName">Название планеты.</param>
    /// <param name="latitudeDeg">Широта площадки, градусы.</param>
    /// <param name="longitudeDeg">Долгота площадки, градусы.</param>
    /// <param name="gravityInEarthG">Гравитация в земных g.</param>
    /// <param name="temperatureCelsius">Температура, °C.</param>
    /// <param name="heightMeters">Высота колобка над уровнем площадки, метры.</param>
    /// <param name="speedMetersPerSecond">Горизонтальная скорость, м/с.</param>
    public static string StatusLine(
        string planetName,
        double latitudeDeg,
        double longitudeDeg,
        double gravityInEarthG,
        double temperatureCelsius,
        double heightMeters,
        double speedMetersPerSecond)
        => $"ПЛАНЕТА «{planetName}» · ПОВЕРХНОСТЬ\n"
            + LandingFormat.Coordinates(latitudeDeg, longitudeDeg)
            + " · " + LandingFormat.Gravity(gravityInEarthG) + "\n"
            + Temperature(temperatureCelsius) + " · высота " + LandingFormat.AltitudeMeters(heightMeters)
            + " · " + SpeedMetersPerSecond(speedMetersPerSecond);

    /// <summary>
    /// Строка ближайшей руины/поселения: «РУИНЫ: Заледеневшая руина · 62 м · не осмотрено».
    /// </summary>
    /// <param name="feature">Крупный объект участка.</param>
    /// <param name="walkerX">Координата X колобка, метры.</param>
    /// <param name="walkerZ">Координата Z колобка, метры.</param>
    /// <param name="status">Локальный статус осмотра.</param>
    public static string FeatureLine(
        SurfaceFeature feature,
        double walkerX,
        double walkerZ,
        SurfaceFeatureStatus status)
    {
        ArgumentNullException.ThrowIfNull(feature);
        string kind = feature.IsSettlement ? "ПОСЕЛЕНИЕ" : "РУИНЫ";
        double dx = feature.X - (double.IsFinite(walkerX) ? walkerX : feature.X);
        double dz = feature.Z - (double.IsFinite(walkerZ) ? walkerZ : feature.Z);
        double distance = Math.Sqrt((dx * dx) + (dz * dz));
        string distanceText = distance.ToString("0", CultureInfo.InvariantCulture) + " м";
        string statusText = status switch
        {
            SurfaceFeatureStatus.Looted => "разграблено",
            SurfaceFeatureStatus.Inspected or SurfaceFeatureStatus.Contacted => "осмотрено",
            _ => "не осмотрено",
        };
        return kind + ": " + feature.TypeTitle + " · " + distanceText + " · " + statusText;
    }
}
