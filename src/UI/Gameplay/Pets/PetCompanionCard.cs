using System;
using System.Globalization;
using DarkSpace.Core.Pets;
using DarkSpace.Core.UI;
using DarkSpace.UI.Gameplay.Hub;
using Godot;

namespace DarkSpace.UI.Gameplay.Pets;

/// <summary>
/// Компактная HUD-карточка компаньона: имя, настроение, режим, здоровье, кулдаун особой
/// способности, запас еды и горячие клавиши. Рисуется кодом в логической сетке 640×480.
/// </summary>
/// <remarks>
/// <para>
/// Карточка живёт в свободной колонке хаба/поверхности (геометрия — в
/// <see cref="PetCompanionHudLayout"/>, раскладка проверяется юнит-тестом), не перехватывает
/// ввод и не хранит игровое состояние — только отображает снимок <c>PetRuntime</c>.
/// </para>
/// <para>
/// Строки разведены по рядам: статус («ОСОБАЯ · ЕДА»), горячие клавиши и сообщение команды
/// рисуются отдельно, поэтому «F11 питомник» не обрезается до «F11 пит…». Слой карточки —
/// <see cref="HudLayerOrder.WorldHudCard"/>: любая модалка (аркада, диалог, рынок, карта,
/// пауза, настройки, путеводитель, фото, инвентарь) рисуется выше и перекрывает карточку.
/// </para>
/// </remarks>
public partial class PetCompanionCard : Control
{
    private const int TitleFont = PetCompanionHudLayout.TitleFont;
    private const int BodyFont = PetCompanionHudLayout.BodyFont;
    private const int SmallFont = PetCompanionHudLayout.SmallFont;

    private string _signature = string.Empty;
    private string _name = string.Empty;
    private string _mood = string.Empty;
    private string _mode = string.Empty;
    private string _hints = string.Empty;
    private string _hotkeys = string.Empty;
    private string _message = string.Empty;
    private float _health01;
    private float _mood01;
    private float _special01;
    private bool _specialReady;
    private bool _summoned;
    private int _food;
    private bool _visible;
    private PetHudPlacement _placement = PetHudPlacement.Station;

    /// <summary>Видимость карточки (выставляет <c>PetCompanionHost</c>).</summary>
    public bool CardVisible => _visible;

    /// <summary>Место карточки в HUD: хаб станции или поверхность планеты.</summary>
    public PetHudPlacement Placement
    {
        get => _placement;
        set
        {
            if (_placement == value)
            {
                return;
            }

            _placement = value;
            _signature = string.Empty;
            QueueRedraw();
        }
    }

    /// <summary>Рамка карточки в логической сетке (для тестов и отладки).</summary>
    public PetLayoutRect Frame => PetCompanionHudLayout.Frame(_placement);

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
    }

    /// <summary>
    /// Обновляет снимок карточки. Повторный вызов с теми же значениями не вызывает перерисовку.
    /// </summary>
    /// <param name="visible">Показывать ли карточку.</param>
    /// <param name="name">Имя питомца.</param>
    /// <param name="summoned">Призван ли питомец (виден в мире).</param>
    /// <param name="moodLabel">Подпись настроения.</param>
    /// <param name="modeLabel">Подпись режима.</param>
    /// <param name="health01">Доля здоровья 0…1.</param>
    /// <param name="mood01">Доля настроения 0…1.</param>
    /// <param name="special01">Остаток кулдауна особой способности 0…1.</param>
    /// <param name="specialReady">Готова ли особая способность.</param>
    /// <param name="food">Запас еды.</param>
    /// <param name="hotkeys">Строка горячих клавиш под текущее устройство.</param>
    /// <param name="hints">Строка подсказки призыва (показывается, если нет сообщения).</param>
    /// <param name="message">Последнее сообщение команды (может быть пустым).</param>
    public void Present(
        bool visible,
        string name,
        bool summoned,
        string moodLabel,
        string modeLabel,
        double health01,
        double mood01,
        double special01,
        bool specialReady,
        int food,
        string hotkeys,
        string hints,
        string message)
    {
        string signature = string.Create(
            CultureInfo.InvariantCulture,
            $"{visible}|{_placement}|{name}|{summoned}|{moodLabel}|{modeLabel}|{health01:0.000}|{mood01:0.000}|{special01:0.000}|{specialReady}|{food}|{hotkeys}|{hints}|{message}");
        if (signature == _signature && Visible == visible)
        {
            return;
        }

        _signature = signature;
        _visible = visible;
        _name = name;
        _summoned = summoned;
        _mood = moodLabel;
        _mode = modeLabel;
        _health01 = (float)Math.Clamp(double.IsFinite(health01) ? health01 : 0.0, 0.0, 1.0);
        _mood01 = (float)Math.Clamp(double.IsFinite(mood01) ? mood01 : 0.0, 0.0, 1.0);
        _special01 = (float)Math.Clamp(double.IsFinite(special01) ? special01 : 0.0, 0.0, 1.0);
        _specialReady = specialReady;
        _food = Math.Max(0, food);
        _hotkeys = hotkeys ?? string.Empty;
        _hints = hints ?? string.Empty;
        _message = message ?? string.Empty;
        Visible = visible;
        QueueRedraw();
    }

    /// <summary>Скрывает карточку без сброса снимка.</summary>
    public void HideCard()
    {
        if (!Visible)
        {
            return;
        }

        Visible = false;
        _visible = false;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_visible)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            size = new Vector2(HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);
        }

        float scale = Mathf.Min(size.X / HudLayoutZones.DesignWidth, size.Y / HudLayoutZones.DesignHeight);
        if (scale <= 0.0001f)
        {
            return;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (HudLayoutZones.DesignWidth * scale)) * 0.5f),
            Mathf.Round((size.Y - (HudLayoutZones.DesignHeight * scale)) * 0.5f));
        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));

        PetLayoutRect frame = PetCompanionHudLayout.Frame(_placement);
        var card = new Rect2(frame.X, frame.Y, frame.Width, frame.Height);
        DrawRect(card, StationHubUiTheme.WithAlpha(StationHubUiTheme.HudBg, 0.88f));
        DrawRect(card, StationHubUiTheme.DimBorder, false, 1.0f);
        DrawRect(new Rect2(frame.X, frame.Y, 3.0f, frame.Height), StationHubUiTheme.Cyan);

        float x = frame.X + PetCompanionHudLayout.TextInsetX;
        float w = PetCompanionHudLayout.TextWidth;
        float textRight = frame.Right - PetCompanionHudLayout.TextInsetRight;
        float titleW = w - PetCompanionHudLayout.MoodW - PetCompanionHudLayout.MoodGap;

        string title = StationHubUiTheme.FitSingleLine(
            font,
            (_summoned ? "◆ " : "◇ ") + _name,
            titleW,
            TitleFont);
        DrawString(
            font,
            new Vector2(x, frame.Y + PetCompanionHudLayout.Baseline(PetCompanionCardRow.Title)),
            title,
            HorizontalAlignment.Left,
            titleW,
            TitleFont,
            _summoned ? StationHubUiTheme.Green : StationHubUiTheme.TextDim);

        string mood = StationHubUiTheme.FitSingleLine(font, _mood, PetCompanionHudLayout.MoodW, BodyFont);
        DrawString(
            font,
            new Vector2(textRight - PetCompanionHudLayout.MoodW, frame.Y + PetCompanionHudLayout.Baseline(PetCompanionCardRow.Title)),
            mood,
            HorizontalAlignment.Right,
            PetCompanionHudLayout.MoodW,
            BodyFont,
            MoodColor(_mood01));

        string mode = StationHubUiTheme.FitSingleLine(font, _mode, w, BodyFont);
        DrawString(
            font,
            new Vector2(x, frame.Y + PetCompanionHudLayout.Baseline(PetCompanionCardRow.Mode)),
            mode,
            HorizontalAlignment.Left,
            w,
            BodyFont,
            StationHubUiTheme.Cyan);

        float barTop = frame.Y + PetCompanionHudLayout.Baseline(PetCompanionCardRow.Bars);
        DrawBar(new Rect2(x, barTop, PetCompanionHudLayout.BarW, PetCompanionHudLayout.BarH), _health01, StationHubUiTheme.Red, StationHubUiTheme.Green);
        DrawBar(
            new Rect2(x + PetCompanionHudLayout.BarW + PetCompanionHudLayout.BarGap, barTop, PetCompanionHudLayout.BarW, PetCompanionHudLayout.BarH),
            _mood01,
            StationHubUiTheme.Red,
            StationHubUiTheme.Cyan);

        string status = StationHubUiTheme.FitSingleLine(
            font,
            PetCompanionHudText.StatusLine(_specialReady, _special01, _food),
            w,
            SmallFont);
        DrawString(
            font,
            new Vector2(x, frame.Y + PetCompanionHudLayout.Baseline(PetCompanionCardRow.Status)),
            status,
            HorizontalAlignment.Left,
            w,
            SmallFont,
            _specialReady ? StationHubUiTheme.Green : StationHubUiTheme.TextDim);

        if (!string.IsNullOrWhiteSpace(_hotkeys))
        {
            DrawString(
                font,
                new Vector2(x, frame.Y + PetCompanionHudLayout.Baseline(PetCompanionCardRow.Hotkeys)),
                StationHubUiTheme.FitSingleLine(font, _hotkeys, w, SmallFont),
                HorizontalAlignment.Left,
                w,
                SmallFont,
                StationHubUiTheme.TextDim);
        }

        string footer = string.IsNullOrWhiteSpace(_message) ? _hints : _message;
        if (!string.IsNullOrWhiteSpace(footer))
        {
            DrawString(
                font,
                new Vector2(x, frame.Y + PetCompanionHudLayout.Baseline(PetCompanionCardRow.Footer)),
                StationHubUiTheme.FitSingleLine(font, footer, w, SmallFont),
                HorizontalAlignment.Left,
                w,
                SmallFont,
                string.IsNullOrWhiteSpace(_message) ? StationHubUiTheme.TextDim : StationHubUiTheme.Orange);
        }
    }

    private void DrawBar(Rect2 rect, float value, Color low, Color high)
    {
        DrawRect(rect, StationHubUiTheme.WithAlpha(StationHubUiTheme.DimBorder, 0.55f));
        Color fill = low.Lerp(high, Mathf.Clamp(value, 0.0f, 1.0f));
        DrawRect(new Rect2(rect.Position, new Vector2(Mathf.Round(rect.Size.X * Mathf.Clamp(value, 0.0f, 1.0f)), rect.Size.Y)), fill);
    }

    private static Color MoodColor(float mood01) => mood01 switch
    {
        >= 0.8f => StationHubUiTheme.Green,
        >= 0.6f => StationHubUiTheme.Cyan,
        >= 0.4f => StationHubUiTheme.TextMain,
        >= 0.2f => StationHubUiTheme.Orange,
        _ => StationHubUiTheme.Red,
    };
}