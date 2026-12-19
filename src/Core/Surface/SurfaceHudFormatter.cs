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

    /// <summary>Потолок отображаемого остатка, секунды (защита от переполнения счётчика).</summary>
    public const double MaxDisplaySeconds = 99_999_999.0;

    /// <summary>Форматирует оставшееся время смены: «07:42» (часы сворачиваются в минуты).</summary>
    /// <param name="remainingSeconds">Остаток, секунды (огромные значения ограничиваются потолком).</param>
    public static string TimeRemaining(double remainingSeconds)
    {
        // NaN/∞ уже отсечены; приведение к int переполнялось на больших остатках (уходило в минус),
        // поэтому считаем в long по значению, ограниченному разумным потолком отображения.
        double value = double.IsFinite(remainingSeconds) ? Math.Clamp(remainingSeconds, 0.0, MaxDisplaySeconds) : 0.0;
        long totalSeconds = (long)Math.Floor(value);
        long minutes = totalSeconds / 60;
        long seconds = totalSeconds % 60;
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

    /// <summary>
    /// Строка опасности среды для полосы HUD: статус, температура, близость лавы/кислоты и
    /// показания дозиметра (или «дозиметра нет», если прибор не куплен).
    /// </summary>
    /// <param name="hazard">Локальная опасность в точке.</param>
    public static string HazardStatusLine(in SurfaceHazardState hazard)
    {
        var builder = new System.Text.StringBuilder();
        builder.Append(HazardStatusLabel(hazard.Status));
        builder.Append(' ').Append(Temperature(hazard.TemperatureC));
        if (hazard.Liquid == SurfaceLiquid.Lava && hazard.LavaDistanceMeters < 12.0)
        {
            builder.Append(" · ЛАВА ").Append(Number(hazard.LavaDistanceMeters, "0.#")).Append(" м");
        }
        else if (hazard.Liquid == SurfaceLiquid.Acid && hazard.AcidProximity01 > 0.0)
        {
            builder.Append(" · КИСЛОТА").Append(hazard.AcidProximity01 >= 0.95 ? " ПОД НОГАМИ" : " РЯДОМ");
        }

        if (hazard.Gear.Dosimeter)
        {
            builder.Append(" · ДОЗИМЕТР ").Append(DoseRate(hazard.DoseRateMicroSvPerHour))
                .Append(" · ДОЗА ").Append(Dose(hazard.DoseMilliSv));
            string stage = SurfaceHazardModel.RadiationStageLabel(hazard.DoseMilliSv);
            if (!string.Equals(stage, "норма", StringComparison.Ordinal))
            {
                builder.Append(" (").Append(stage).Append(')');
            }
        }
        else
        {
            builder.Append(" · дозиметра нет");
        }

        return builder.ToString();
    }

    /// <summary>
    /// Строка урона и защиты для полосы HUD: «УРОН: ожог 8.0/с · ЗАЩИТА: охлаждение, фильтр».
    /// </summary>
    /// <param name="hazard">Локальная опасность в точке.</param>
    public static string HazardDetailLine(in SurfaceHazardState hazard)
    {
        var builder = new System.Text.StringBuilder("УРОН: ");
        bool any = false;
        AppendDamage(builder, ref any, "ожог", hazard.BurnDamagePerSecond);
        AppendDamage(builder, ref any, "жара", hazard.HeatSoakDamagePerSecond + hazard.HeatDamagePerSecond);
        AppendDamage(builder, ref any, "холод", hazard.ColdDamagePerSecond);
        AppendDamage(builder, ref any, "токсины", hazard.ToxicityDamagePerSecond);
        AppendDamage(builder, ref any, "радиация", hazard.RadiationDamagePerSecond);
        if (!any)
        {
            builder.Append("нет");
        }

        builder.Append(" · ").Append(GearSummary(hazard.Gear));
        return builder.ToString();
    }

    /// <summary>Короткое название статуса опасности («ОЖОГ», «ПЕРЕГРЕВ», «НОРМА» и т. д.).</summary>
    /// <param name="status">Статус локальной опасности.</param>
    public static string HazardStatusLabel(SurfaceHazardStatus status) => status switch
    {
        SurfaceHazardStatus.Burn => "ОЖОГ",
        SurfaceHazardStatus.Overheat => "ПЕРЕГРЕВ",
        SurfaceHazardStatus.Hot => "ЖАРКО",
        SurfaceHazardStatus.Hypothermia => "ПЕРЕОХЛАЖДЕНИЕ",
        SurfaceHazardStatus.Cold => "ХОЛОД",
        SurfaceHazardStatus.Toxicity => "ТОКСИНЫ",
        SurfaceHazardStatus.Radiation => "РАДИАЦИЯ",
        _ => "НОРМА",
    };

    /// <summary>Список установленных модулей защиты для HUD/инвентаря.</summary>
    /// <param name="gear">Модули и приборы скафандра.</param>
    public static string GearSummary(in SuitHazardGear gear)
    {
        var builder = new System.Text.StringBuilder("ЗАЩИТА: ");
        bool any = false;
        AppendGear(builder, ref any, gear.Cooler, "охлаждение");
        AppendGear(builder, ref any, gear.Heater, "обогрев");
        AppendGear(builder, ref any, gear.Filter, "фильтр");
        AppendGear(builder, ref any, gear.RadiationShield, "антирад");
        AppendGear(builder, ref any, gear.Dosimeter, "дозиметр");
        if (!any)
        {
            builder.Append("модулей нет");
        }

        return builder.ToString();
    }

    /// <summary>Показания мощности дозы: «840 мкЗв/ч» или «1.2 мЗв/ч».</summary>
    /// <param name="microSvPerHour">Мощность дозы, мкЗв/ч.</param>
    public static string DoseRate(double microSvPerHour)
    {
        double value = double.IsFinite(microSvPerHour) ? Math.Max(0.0, microSvPerHour) : 0.0;
        return value >= 1000.0
            ? Number(value / 1000.0, "0.#") + " мЗв/ч"
            : Number(value, "0") + " мкЗв/ч";
    }

    /// <summary>Накопленная доза: «124 мЗв» или «1.2 Зв».</summary>
    /// <param name="milliSv">Накопленная доза, мЗв.</param>
    public static string Dose(double milliSv)
    {
        double value = double.IsFinite(milliSv) ? Math.Max(0.0, milliSv) : 0.0;
        return value >= 1000.0
            ? Number(value / 1000.0, "0.##") + " Зв"
            : Number(value, "0") + " мЗв";
    }

    private static void AppendDamage(System.Text.StringBuilder builder, ref bool any, string label, double rate)
    {
        if (!double.IsFinite(rate) || rate < 0.01)
        {
            return;
        }

        if (any)
        {
            builder.Append(" · ");
        }

        builder.Append(label).Append(' ').Append(Number(rate, "0.0")).Append("/с");
        any = true;
    }

    private static void AppendGear(System.Text.StringBuilder builder, ref bool any, bool installed, string label)
    {
        if (!installed)
        {
            return;
        }

        if (any)
        {
            builder.Append(", ");
        }

        builder.Append(label);
        any = true;
    }

    private static string Number(double value, string format)
        => (double.IsFinite(value) ? value : 0.0).ToString(format, CultureInfo.InvariantCulture);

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
