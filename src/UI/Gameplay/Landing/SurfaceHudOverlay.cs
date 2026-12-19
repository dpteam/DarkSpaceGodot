using System.Collections.Generic;
using DarkSpace.Core.Atmosphere.Storms;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using DarkSpace.Core.UI;
using DarkSpace.UI.Gameplay;
using Godot;

namespace DarkSpace.UI.Gameplay.Landing;

/// <summary>
/// HUD прогулки по поверхности планеты (640×480, PS1): название планеты/координаты/гравитация/
/// температура/высота/скорость, таймер смены, счётчик находок, прицел, полоса опасностей среды
/// (жара/ожог/токсины/радиация и дозиметр), контекстный промпт взаимодействия
/// («[E] — Сесть в корабль»), всплывающее уведомление о находке и подсказка управления.
/// </summary>
/// <remarks>
/// Рисуется кодом шрифтом <see cref="ThemeDB.FallbackFont"/>, ввод не перехватывает. Строки
/// форматируются чистым <see cref="DarkSpace.Core.Surface.SurfaceHudFormatter"/>.
/// </remarks>
public partial class SurfaceHudOverlay : Control
{
    private static readonly Color ColCyan = new(0.15f, 0.89f, 1.0f);
    private static readonly Color ColCyanBright = new(0.74f, 0.99f, 1.0f);
    private static readonly Color ColAmber = new(1.0f, 0.74f, 0.30f);
    private static readonly Color ColHudText = new(0.80f, 0.88f, 0.95f);
    private static readonly Color ColTextDim = new(0.56f, 0.68f, 0.84f);
    private static readonly Color ColDanger = new(1.0f, 0.42f, 0.32f);
    private static readonly Color ColDark = new(0.012f, 0.016f, 0.035f);

    /// <summary>Активен ли HUD прогулки (в кокпите/полёте скрыт).</summary>
    public bool Active { get; set; }

    /// <summary>Снимок пилота и приборов скафандра.</summary>
    public ExpeditionSnapshot? Expedition { get; set; }

    /// <summary>Площадка для локатора доступных находок.</summary>
    public SurfaceLayout? Site { get; set; }

    /// <summary>Курс камеры в радианах, верх локатора совпадает с направлением взгляда.</summary>
    public double CameraYaw { get; set; }

    /// <summary>Клавиши рюкзака с учётом устройства ввода.</summary>
    public string PackHint { get; set; } = string.Empty;

    /// <summary>Строка состояния поверхности (планета, координаты, гравитация, температура, высота, скорость).</summary>
    public string StatusLine { get; set; } = string.Empty;

    /// <summary>Строка смены/находок в правом верхнем углу.</summary>
    public string ShiftLine { get; set; } = string.Empty;

    /// <summary>Строка событий неба (метеоры, корабли, сияние, буря) или пустая.</summary>
    public string SkyLine { get; set; } = string.Empty;

    /// <summary>Уровень опасности события неба 0..3 (цвет строки).</summary>
    public int SkyDanger { get; set; }

    /// <summary>Строка ближайшей руины/поселения (тип, дистанция, статус) или пустая.</summary>
    public string FeatureLine { get; set; } = string.Empty;

    /// <summary>Последняя запись журнала находок/контактов или пустая строка.</summary>
    public string JournalLine { get; set; } = string.Empty;

    /// <summary>Строка находок в правом верхнем углу.</summary>
    public string CollectedLine { get; set; } = string.Empty;

    /// <summary>Контекстный промпт взаимодействия (с глифом клавиши) или пустая строка.</summary>
    public string PromptLine { get; set; } = string.Empty;

    /// <summary>Текст всплывающего уведомления (находка/осмотр).</summary>
    public string Toast { get; set; } = string.Empty;

    /// <summary>Прозрачность уведомления 0..1.</summary>
    public float ToastAlpha { get; set; }

    /// <summary>Нижняя подсказка управления.</summary>
    public string HintLine { get; set; } = string.Empty;

    /// <summary>Строка режима обзора/скрытности («ВИД: 1-е лицо · КРАДЁШСЯ · шум 4 м · лёд»).</summary>
    public string StealthLine { get; set; } = string.Empty;

    /// <summary>
    /// Атмосферный паспорт планеты (состав/опасности/жара/радиация) для строк среды и предупреждений;
    /// <see langword="null"/> — строки не рисуются (старые снимки/локальный стенд без атмосферы).
    /// </summary>
    public LandingAtmosphereLook? Atmosphere { get; set; }

    /// <summary>
    /// Локальная опасность среды в точке (лава/кислота/жара/радиация) для полосы предупреждений;
    /// <see langword="null"/> — снимок без вылазки или старые данные.
    /// </summary>
    public SurfaceHazardState? Hazard { get; set; }

    /// <summary>Состояние грозы участка (профиль, вспышка, последний удар); <see langword="null"/> — грозы нет.</summary>
    public StormHudState? Storm { get; set; }

    /// <summary>
    /// Воздействие грозы на игрока (видимость/болтанка/разряды/укрытие); <see langword="null"/> — не
    /// считается (старые кадры/локальный стенд).
    /// </summary>
    public StormHazardSample? StormHazard { get; set; }

    /// <summary>Крадётся ли игрок (подсветка индикатора шума).</summary>
    public bool Sneaking { get; set; }

    /// <summary>Тяжесть дыхания 0..1 (при усталости индикатор становится тревожным).</summary>
    public float Breath01 { get; set; }

    /// <summary>Фаза пульсации прицела/промпта (секунды).</summary>
    public float PulseTime { get; set; }

    private const float AlarmMixRate = 22050.0f;
    private const float AlarmBeepSeconds = 0.09f;
    private const float AlarmBeepFrequency = 880.0f;
    private const float AlarmBeepAmplitude = 0.16f;
    private const double AlarmBeepIntervalSeconds = 1.1;
    private AudioStreamGeneratorPlayback? _alarmPlayback;
    private double _alarmCooldown;
    private int _alarmBeepSamples;
    private int _alarmBeepIndex;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        if (DisplayServer.GetName() == "headless")
        {
            // В headless аудио-драйвер заглушен: сигнал тревоги не создаём (и не держим playback).
            return;
        }

        // Процедурный сигнал тревоги среды: короткий тон 880 Гц без ассетов.
        var generator = new AudioStreamGenerator { MixRate = AlarmMixRate, BufferLength = 0.2f };
        var player = new AudioStreamPlayer { Name = "HazardAlarm", Stream = generator, VolumeDb = -10.0f };
        AddChild(player);
        player.Play();
        _alarmPlayback = player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_alarmPlayback is null)
        {
            return;
        }

        bool alarm = Active && Hazard is { } hazard && hazard.IsAlarm;
        if (!alarm)
        {
            _alarmCooldown = 0.0;
            _alarmBeepSamples = 0;
            return;
        }

        _alarmCooldown -= delta;
        if (_alarmCooldown <= 0.0 && _alarmBeepSamples <= 0)
        {
            _alarmCooldown = AlarmBeepIntervalSeconds;
            _alarmBeepSamples = (int)(AlarmMixRate * AlarmBeepSeconds);
            _alarmBeepIndex = 0;
        }

        int available = _alarmPlayback.GetFramesAvailable();
        while (_alarmBeepSamples > 0 && available > 0)
        {
            float phase = Mathf.Tau * AlarmBeepFrequency * _alarmBeepIndex / AlarmMixRate;
            float sample = Mathf.Sin(phase) * AlarmBeepAmplitude;
            _alarmPlayback.PushFrame(new Vector2(sample, sample));
            _alarmBeepIndex++;
            _alarmBeepSamples--;
            available--;
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!Active)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            return;
        }

        float scale = Mathf.Min(size.X / 640.0f, size.Y / 480.0f);
        if (scale <= 0.0001f)
        {
            return;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (640.0f * scale)) * 0.5f),
            Mathf.Round((size.Y - (480.0f * scale)) * 0.5f));
        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));
        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawStormFlash();
        DrawStatus(font);
        DrawStealth(font);
        DrawAtmosphere(font);
        DrawTopRight(font);
        DrawFeatures(font);
        if (Expedition is { Outside: true } expedition && Site is not null)
        {
            DrawHazard(font);
            DrawSuit(font, expedition);
            DrawLocator(font, Site, expedition);
        }
        DrawCrosshair(font);
        DrawPrompt(font);
        DrawToast(font);
        DrawHint(font);
    }

    private void DrawStatus(Font font)
    {
        if (string.IsNullOrEmpty(StatusLine))
        {
            return;
        }

        string[] lines = StatusLine.Split('\n');
        float width = 0.0f;
        for (int i = 0; i < lines.Length; i++)
        {
            float lineWidth = font.GetStringSize(lines[i], HorizontalAlignment.Left, -1.0f, i == 0 ? 11 : 8).X;
            width = Mathf.Max(width, lineWidth);
        }

        HudRect zone = HudLayoutZones.SurfaceStatus;
        float boxW = Mathf.Min(zone.Width, Mathf.Ceil((width + 20.0f) * 0.5f) * 2.0f);
        DrawRect(new Rect2(zone.X, zone.Y, boxW, zone.Height), new Color(0.012f, 0.02f, 0.045f, 0.62f));
        DrawRect(new Rect2(zone.X, zone.Y, boxW, 1.0f), WithA(ColCyan, 0.45f));
        for (int i = 0; i < lines.Length && i < 3; i++)
        {
            int fontSize = i == 0 ? 11 : 8;
            Color color = i == 0 ? ColCyanBright : ColHudText;
            DrawText(font, zone.X + 8.0f, zone.Y + 16.0f + (i * 13.0f), lines[i], fontSize, color);
        }
    }

    private void DrawTopRight(Font font)
    {
        HudRect zone = HudLayoutZones.SurfaceTopRight;
        float right = zone.Right - 2.0f;
        if (!string.IsNullOrEmpty(ShiftLine))
        {
            DrawTextRight(font, right, zone.Y + 13.0f, RunUiFormat.FitSingleLine(font, ShiftLine, zone.Width, 9), 9, ColAmber);
        }

        if (!string.IsNullOrEmpty(CollectedLine))
        {
            DrawTextRight(font, right, zone.Y + 27.0f, RunUiFormat.FitSingleLine(font, CollectedLine, zone.Width, 9), 9, ColCyanBright);
        }

        if (!string.IsNullOrEmpty(SkyLine))
        {
            // Небо: спокойные явления — циан, опасные (пираты, бури, радиация) — амбра.
            Color color = SkyDanger >= 2 ? ColAmber : ColTextDim;
            DrawTextRight(font, right, zone.Y + 41.0f, RunUiFormat.FitSingleLine(font, SkyLine, zone.Width, 9), 9, color);
        }
    }

    /// <summary>
    /// Строка ближайшей руины/поселения и последняя запись журнала. Строка объекта рисуется
    /// слева от локатора, чтобы не перекрывать его; журнал — над нижней подсказкой.
    /// </summary>
    private void DrawFeatures(Font font)
    {
        if (!string.IsNullOrEmpty(FeatureLine))
        {
            HudRect zone = HudLayoutZones.SurfaceFeature;
            DrawTextRight(font, zone.Right, zone.Y + 10.0f, RunUiFormat.FitSingleLine(font, FeatureLine, zone.Width, 8), 8, ColCyanBright);
        }

        if (!string.IsNullOrEmpty(JournalLine))
        {
            HudRect zone = HudLayoutZones.SurfaceJournal;
            DrawTextCentered(font, zone.CenterX, zone.Y + 9.0f, RunUiFormat.FitSingleLine(font, JournalLine, zone.Width - 16.0f, 8), 8, WithA(ColTextDim, 0.94f));
        }
    }

    /// <summary>
    /// Индикатор режима: вид (1-е/3-е лицо), «крадёшься», радиус слышимости шагов и грунт.
    /// При усталости полоса шума краснеет — игрок слышит собственное дыхание.
    /// </summary>
    private void DrawStealth(Font font)
    {
        if (string.IsNullOrEmpty(StealthLine))
        {
            return;
        }

        HudRect zone = HudLayoutZones.SurfaceStealth;
        string fitted = RunUiFormat.FitSingleLine(font, StealthLine, zone.Width - 16.0f, 8);
        float width = font.GetStringSize(fitted, HorizontalAlignment.Left, -1.0f, 8).X;
        float boxW = Mathf.Min(zone.Width, Mathf.Ceil((width + 16.0f) * 0.5f) * 2.0f);
        float breath = Mathf.Clamp(Breath01, 0.0f, 1.0f);
        Color accent = Sneaking ? ColCyanBright : ColAmber;
        Color border = Sneaking ? WithA(ColCyan, 0.55f) : WithA(ColAmber, 0.45f);
        DrawRect(new Rect2(zone.X, zone.Y, boxW, 15.0f), new Color(0.012f, 0.02f, 0.045f, 0.60f));
        DrawRect(new Rect2(zone.X, zone.Y, boxW, 1.0f), border);
        DrawText(font, zone.X + 7.0f, zone.Y + 11.0f, fitted, 8, Sneaking ? accent : ColHudText);
        if (breath > 0.35f)
        {
            // Дыхание: короткая полоса под индикатором, только когда действительно выдохся.
            float fill = boxW * Mathf.Clamp((breath - 0.35f) / 0.65f, 0.0f, 1.0f);
            DrawRect(new Rect2(zone.X, zone.Bottom - 2.0f, boxW, 2.0f), WithA(ColAmber, 0.20f));
            DrawRect(new Rect2(zone.X, zone.Bottom - 2.0f, fill, 2.0f), WithA(ColAmber, 0.85f));
        }
    }

    /// <summary>
    /// Строки среды/опасностей: состав и давление, класс токсичности и индексы, требования к фильтрам
    /// и «Конвертеру воздуха», температура/парник, радиационный фон и погода. Все значения — из
    /// чистого <see cref="LandingAtmosphereLook"/> (без изменения снимка мира), форматирование —
    /// <see cref="LandingAtmosphereHud"/>. Длинные строки переносятся по ширине, чтобы не залезать
    /// под локатор находок.
    /// </summary>
    private void DrawAtmosphere(Font font)
    {
        if (Atmosphere is not { } atmosphere)
        {
            return;
        }

        bool danger = LandingAtmosphereHud.IsDangerous(atmosphere);
        var logical = new List<string>
        {
            LandingAtmosphereHud.EnvironmentLine(atmosphere),
            LandingAtmosphereHud.HazardLine(atmosphere),
            LandingAtmosphereHud.RequirementsLine(atmosphere),
            LandingAtmosphereHud.ThermalLine(atmosphere),
            atmosphere.HasAtmosphere
                ? LandingAtmosphereHud.RadiationLine(atmosphere) + " · " + LandingAtmosphereHud.WeatherLine(atmosphere)
                : LandingAtmosphereHud.RadiationLine(atmosphere),
        };
        var palette = new List<Color>
        {
            ColCyanBright,
            danger ? ColDanger : ColHudText,
            danger ? ColAmber : ColTextDim,
            atmosphere.IsHot ? ColAmber : ColHudText,
            ColTextDim,
        };
        if (Storm is { HasStorm: true } storm)
        {
            // Гроза: отдельная строка с типом/частотой ударов; свежий удар рядом — красным.
            string stormText = StormHud.StormLine(storm.Profile);
            if (storm.IsNearStrike)
            {
                stormText = stormText + " · " + StormHud.NearWarning(storm);
            }

            logical.Add(stormText);
            palette.Add(storm.IsNearStrike || StormHud.IsDangerous(storm.Profile) ? ColDanger : ColAmber);
        }

        if (StormHazard is { IsActive: true } hazard && Storm is { } hazardStorm)
        {
            // Влияние грозы: видимость/болтанка/ветер/удар одной строкой (бюджет высоты панели).
            string situation = StormHazardHud.SituationLine(hazard, hazardStorm.Profile);
            if (!string.IsNullOrEmpty(situation))
            {
                logical.Add(situation);
                palette.Add(hazard.Warning >= StormWarningLevel.Warning ? ColDanger : ColAmber);
            }
        }

        HudRect zone = HudLayoutZones.SurfaceAtmosphere;
        float left = zone.X;
        float top = zone.Y;
        float maxWidth = zone.Width;
        const int fontSize = 8;
        const float lineHeight = 10.0f;
        var lines = new List<string>();
        var colors = new List<Color>();
        for (int i = 0; i < logical.Count; i++)
        {
            foreach (string wrapped in WrapAtmosphereText(font, logical[i], fontSize, maxWidth - 14.0f))
            {
                lines.Add(wrapped);
                colors.Add(palette[i]);
            }
        }

        if (lines.Count == 0)
        {
            return;
        }

        float boxWidth = 0.0f;
        for (int i = 0; i < lines.Count; i++)
        {
            boxWidth = Mathf.Max(boxWidth, font.GetStringSize(lines[i], HorizontalAlignment.Left, -1.0f, fontSize).X);
        }

        boxWidth = Mathf.Ceil((Mathf.Min(boxWidth, maxWidth - 14.0f) + 14.0f) * 0.5f) * 2.0f;
        float boxHeight = Mathf.Min(zone.Height, (lines.Count * lineHeight) + 7.0f);
        DrawRect(new Rect2(left, top, boxWidth, boxHeight), new Color(0.012f, 0.02f, 0.045f, 0.58f));
        Color border = danger ? WithA(ColDanger, 0.55f) : WithA(ColCyan, 0.38f);
        DrawRect(new Rect2(left, top, boxWidth, 1.0f), border);
        for (int i = 0; i < lines.Count; i++)
        {
            DrawText(font, left + 7.0f, top + 10.5f + (i * lineHeight), lines[i], fontSize, colors[i]);
        }
    }

    /// <summary>
    /// Кратковременная засветка кадра вспышкой молнии (рисуется под строками HUD, чтобы текст
    /// оставался читаемым). Цвет — из профиля грозы, яркость — из <see cref="StormHudState.Flash01"/>.
    /// </summary>
    private void DrawStormFlash()
    {
        if (Storm is not { } storm || storm.Flash01 <= 0.01f || storm.Profile.Kind == StormKind.None)
        {
            return;
        }

        Core.Landing.RgbColor tint = storm.Profile.FlashColor;
        float alpha = Mathf.Clamp(storm.Flash01, 0.0f, 1.0f) * 0.20f;
        DrawRect(new Rect2(0.0f, 0.0f, 640.0f, 480.0f), new Color(tint.R, tint.G, tint.B, alpha));
    }

    private static List<string> WrapAtmosphereText(Font font, string text, int fontSize, float maxWidth)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(text))
        {
            return result;
        }

        string[] words = text.Split(' ');
        string current = string.Empty;
        for (int i = 0; i < words.Length; i++)
        {
            string candidate = current.Length == 0 ? words[i] : current + " " + words[i];
            if (current.Length > 0 && font.GetStringSize(candidate, HorizontalAlignment.Left, -1.0f, fontSize).X > maxWidth)
            {
                result.Add(current);
                current = words[i];
            }
            else
            {
                current = candidate;
            }
        }

        if (current.Length > 0)
        {
            result.Add(current);
        }

        return result;
    }

    /// <summary>
    /// Полоса опасностей среды над панелью приборов: «ОЖОГ +812°C · ЛАВА 1 м · ДОЗИМЕТР …» и
    /// «УРОН: ожог 8.0/с · ЗАЩИТА: охлаждение». При опасности рамка и текст мигают красным.
    /// Числа и строки приходят из чистых <see cref="SurfaceHazardModel"/>/<see cref="SurfaceHudFormatter"/>.
    /// </summary>
    private void DrawHazard(Font font)
    {
        if (Hazard is not { } hazard)
        {
            return;
        }

        HudRect zone = HudLayoutZones.SurfaceHazard;
        string status = SurfaceHudFormatter.HazardStatusLine(hazard);
        string detail = SurfaceHudFormatter.HazardDetailLine(hazard);
        if (Expedition is { } expedition)
        {
            string cargo = SurvivalChemistry.CargoScanLine(
                expedition.Personal.Slots, expedition.Environment?.RadiationLevel ?? hazard.RadiationLevel);
            if (cargo.Length > 0)
            {
                detail += " · " + cargo;
            }
        }

        bool alarm = hazard.IsAlarm;
        float pulse = alarm
            ? 0.55f + (0.45f * Mathf.Abs(Mathf.Sin(PulseTime * 6.0f)))
            : 1.0f;
        Color accent = alarm ? WithA(ColDanger, pulse) : WithA(ColTextDim, 0.9f);
        DrawRect(new Rect2(zone.X, zone.Y, zone.Width, zone.Height), WithA(ColDark, 0.78f));
        DrawRect(new Rect2(zone.X, zone.Y, zone.Width, 1.0f), alarm ? accent : WithA(ColCyan, 0.35f));
        DrawText(font, zone.X + 7.0f, zone.Y + 11.0f, RunUiFormat.FitSingleLine(font, status, zone.Width - 14.0f, 9), 9, alarm ? accent : ColCyanBright);
        DrawText(font, zone.X + 7.0f, zone.Y + 22.0f, RunUiFormat.FitSingleLine(font, detail, zone.Width - 14.0f, 8), 8, alarm ? WithA(ColAmber, pulse) : ColTextDim);
    }

    private void DrawSuit(Font font, ExpeditionSnapshot expedition)
    {
        SurvivalSnapshot suit = expedition.Survival;
        ContainerSnapshot pack = expedition.Personal;
        HudRect zone = HudLayoutZones.SurfaceSuit;
        DrawRect(new Rect2(zone.X, zone.Y, zone.Width, zone.Height), WithA(ColDark, 0.84f));
        DrawMeter(font, 18, "ЗДОРОВЬЕ", $"{suit.Health:0}", suit.Health / SurvivalState.MaxHealthValue);
        DrawMeter(font, 170, suit.AirConverterActive ? "КОНВЕРТОР" : "O2  БАЛЛОН",
            SurfaceHudFormatter.TimeRemaining(suit.OxygenSeconds), suit.OxygenSeconds / suit.MaxOxygenSeconds);
        DrawMeter(font, 322, "ЭНЕРГИЯ", $"{suit.SuitEnergy:0}", suit.SuitEnergy / suit.MaxSuitEnergy);
        DrawMeter(font, 474, "РЮКЗАК", $"{pack.WeightKg:0.#}/{pack.MaxWeightKg:0.#} кг",
            pack.WeightKg / pack.MaxWeightKg, load: true);
        DrawText(font, 18, 442, PackHint, 10, ColCyanBright);
        if (expedition.Environment is { } env)
        {
            string weather = env.Weather switch
            {
                WeatherKind.DustStorm => "Пыльная буря",
                WeatherKind.Snowstorm => "Метель",
                WeatherKind.Rain => "Дождь",
                WeatherKind.AcidRain => "Кислотный дождь",
                WeatherKind.AshFall => "Пеплопад",
                WeatherKind.ToxicFog => "Ядовитый туман",
                WeatherKind.RadiationBurst => "Радиационная буря",
                WeatherKind.ExoticAnomaly => "Аномалия",
                _ => "Ясно",
            };
            bool danger = env.ToxicityLevel > 0 || suit.RadiationDose > SurvivalSystem.RadiationDoseDamageThreshold;
            string exposure = $"{weather}  ·  {env.PressureKPa:0.#} кПа  ·  Токсины {env.ToxicityLevel:P0}  ·  Доза {suit.RadiationDose:0.#}";
            DrawTextRight(font, 620, 442, exposure, 9, danger ? ColAmber : ColHudText);
        }
    }

    private void DrawMeter(Font font, int x, string name, string value, double fraction, bool load = false)
    {
        const int width = 138;
        float fill = Mathf.Clamp((float)fraction, 0, 1);
        bool warning = load ? fill >= 0.9f : fill <= 0.2f;
        Color color = warning ? ColAmber : ColCyan;
        DrawText(font, x, 405, name, 9, ColHudText);
        DrawTextRight(font, x + width, 405, value, 10, warning ? ColAmber : ColCyanBright);
        DrawRect(new Rect2(x, 412, width, 4), WithA(color, 0.18f));
        DrawRect(new Rect2(x, 412, width * fill, 4), color);
    }

    private void DrawLocator(Font font, SurfaceLayout site, ExpeditionSnapshot expedition)
    {
        const float radius = 44f;
        const float rangeMeters = 80f;
        HudRect zone = HudLayoutZones.SurfaceLocator;
        var center = new Vector2(zone.CenterX, zone.Y + 46f);
        WalkerSnapshot walker = expedition.Walker;
        DrawCircle(center, radius, WithA(ColDark, 0.75f));
        DrawArc(center, radius, 0, Mathf.Tau, 48, WithA(ColCyan, 0.64f));
        DrawArc(center, radius / 2, 0, Mathf.Tau, 32, WithA(ColCyan, 0.22f));
        DrawLine(center, center + Vector2.Up * radius, WithA(ColCyan, 0.3f));

        Vector2 Blip(double x, double z)
        {
            var delta = new Vector2((float)(x - walker.X), (float)(z - walker.Z));
            return center + (delta.Rotated((float)CameraYaw) * (radius / rangeMeters)).LimitLength(radius - 3);
        }

        for (int i = 0; i < site.Points.Count; i++)
        {
            SurfacePointOfInterest point = site.Points[i];
            if (point.Collectible && (expedition.CollectedMask & (1UL << i)) == 0)
            {
                Vector2 pos = Blip(point.X, point.Z);
                if (point.Kind == SurfacePoiKind.Crate)
                {
                    DrawRect(new Rect2(pos - Vector2.One * 3, Vector2.One * 6), ColAmber, false);
                }
                else
                {
                    DrawCircle(pos, 2, ColAmber);
                }
            }
        }

        for (int i = 0; i < site.Features.Count; i++)
        {
            SurfaceFeature feature = site.Features[i];
            Vector2 pos = Blip(feature.X, feature.Z);
            Color color = feature.IsSettlement ? ColCyanBright : ColAmber;
            DrawLine(pos + (Vector2.Up * 3), pos + (Vector2.Right * 3), color, 1.0f);
            DrawLine(pos + (Vector2.Right * 3), pos + (Vector2.Down * 3), color, 1.0f);
            DrawLine(pos + (Vector2.Down * 3), pos + (Vector2.Left * 3), color, 1.0f);
            DrawLine(pos + (Vector2.Left * 3), pos + (Vector2.Up * 3), color, 1.0f);
        }

        Vector2 ship = Blip(site.HatchX, site.HatchZ);
        DrawRect(new Rect2(ship - Vector2.One * 4, Vector2.One * 8), ColCyan, false, 2f);
        DrawCircle(center, 2, Colors.White);
        double distance = Math.Sqrt(Math.Pow(site.HatchX - walker.X, 2) + Math.Pow(site.HatchZ - walker.Z, 2));
        DrawTextCentered(font, center.X, zone.Y + 100f, $"Корабль  {distance:0} м", 10, ColCyanBright);
        DrawTextCentered(font, center.X, zone.Y + 113f, "Добыча  ·  □ ящик", 9, ColAmber);
        DrawTextCentered(font, center.X, zone.Y + 126f, "◇ руина/поселение", 8, ColTextDim);
    }

    private void DrawCrosshair(Font font)
    {
        float pulse = 0.72f + (0.28f * Mathf.Sin(PulseTime * 4.0f));
        Color color = WithA(ColCyanBright, 0.55f + (0.25f * pulse));
        DrawRect(new Rect2(317.0f, 239.0f, 6.0f, 1.0f), color);
        DrawRect(new Rect2(319.5f, 236.5f, 1.0f, 6.0f), color);
    }

    private void DrawPrompt(Font font)
    {
        if (string.IsNullOrEmpty(PromptLine))
        {
            return;
        }

        HudRect zone = HudLayoutZones.SurfacePrompt;
        const int fontSize = 11;
        string fitted = RunUiFormat.FitSingleLine(font, PromptLine, zone.Width - 34.0f, fontSize);
        float textWidth = font.GetStringSize(fitted, HorizontalAlignment.Left, -1.0f, fontSize).X;
        float boxW = Mathf.Min(zone.Width, Mathf.Ceil((textWidth + 34.0f) * 0.5f) * 2.0f);
        float x = Mathf.Round(zone.CenterX - (boxW * 0.5f));
        float y = zone.Y;
        float h = zone.Height;
        float pulse = 0.7f + (0.3f * Mathf.Sin(PulseTime * 5.0f));
        DrawRect(new Rect2(x, y, boxW, h), new Color(0.012f, 0.02f, 0.045f, 0.78f));
        DrawRect(new Rect2(x, y, boxW, 1.0f), WithA(ColAmber, 0.85f * pulse));
        DrawRect(new Rect2(x, y + h - 1.0f, boxW, 1.0f), WithA(ColAmber, 0.4f * pulse));
        DrawTextCentered(font, zone.CenterX, y + 20.0f, fitted, fontSize, ColAmber.Lerp(Colors.White, 0.25f));
    }

    private void DrawToast(Font font)
    {
        if (string.IsNullOrEmpty(Toast) || ToastAlpha <= 0.02f)
        {
            return;
        }

        HudRect zone = HudLayoutZones.SurfaceToast;
        const int fontSize = 9;
        float maxWidth = zone.Width - 20.0f;
        List<string> lines = WrapText(font, Toast, fontSize, maxWidth);
        float height = Mathf.Min(zone.Height, 10.0f + (lines.Count * 12.0f));
        float y = zone.Y;
        Color border = WithA(ColCyan, 0.55f * ToastAlpha);
        DrawRect(new Rect2(zone.X, y, zone.Width, height), new Color(0.012f, 0.02f, 0.045f, 0.72f * ToastAlpha));
        DrawRect(new Rect2(zone.X, y, zone.Width, 1.0f), border);
        DrawRect(new Rect2(zone.X, y + height - 1.0f, zone.Width, 1.0f), WithA(ColCyan, 0.28f * ToastAlpha));
        Color color = WithA(ColHudText, ToastAlpha);
        for (int i = 0; i < lines.Count && i < 3; i++)
        {
            DrawTextCentered(font, zone.CenterX, y + 14.0f + (i * 12.0f), lines[i], fontSize, color);
        }
    }

    private void DrawHint(Font font)
    {
        if (string.IsNullOrEmpty(HintLine))
        {
            return;
        }

        HudRect zone = HudLayoutZones.SurfaceHint;
        DrawTextCentered(font, zone.CenterX, zone.Y + 9.0f, RunUiFormat.FitSingleLine(font, HintLine, zone.Width - 16.0f, 8), 8, WithA(ColTextDim, 0.92f));
    }

    private static List<string> WrapText(Font font, string text, int fontSize, float maxWidth)
    {
        var lines = new List<string>();
        string[] words = text.Split(' ');
        string current = string.Empty;
        for (int i = 0; i < words.Length; i++)
        {
            string candidate = current.Length == 0 ? words[i] : current + " " + words[i];
            if (current.Length > 0 && font.GetStringSize(candidate, HorizontalAlignment.Left, -1.0f, fontSize).X > maxWidth)
            {
                lines.Add(current);
                current = words[i];
            }
            else
            {
                current = candidate;
            }
        }

        if (current.Length > 0)
        {
            lines.Add(current);
        }

        return lines;
    }

    private void DrawText(Font font, float x, float baseline, string text, int fontSize, Color color)
    {
        DrawString(font, new Vector2(x + 1.0f, baseline + 1.0f), text, HorizontalAlignment.Left, -1.0f, fontSize, new Color(0.0f, 0.0f, 0.0f, 0.9f * color.A));
        DrawString(font, new Vector2(x, baseline), text, HorizontalAlignment.Left, -1.0f, fontSize, color);
    }

    private void DrawTextCentered(Font font, float centerX, float baseline, string text, int fontSize, Color color)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X;
        float x = Mathf.Round(centerX - (width * 0.5f));
        DrawText(font, x, baseline, text, fontSize, color);
    }

    private void DrawTextRight(Font font, float rightX, float baseline, string text, int fontSize, Color color)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        float width = font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X;
        DrawText(font, Mathf.Round(rightX - width), baseline, text, fontSize, color);
    }

    private static Color WithA(Color color, float alpha) => new(color.R, color.G, color.B, Mathf.Clamp(alpha, 0.0f, 1.0f));
}
