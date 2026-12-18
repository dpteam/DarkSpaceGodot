using System;
using System.Globalization;
using DarkSpace.UI.Gameplay.Hub;
using Godot;

namespace DarkSpace.UI.Gameplay.Pets;

/// <summary>
/// Компактная HUD-карточка компаньона: имя, настроение, режим, здоровье, кулдаун особой
/// способности, запас еды и горячие клавиши. Рисуется кодом в логической сетке 640×480.
/// </summary>
/// <remarks>
/// Карточка живёт в свободной левой колонке хаба/поверхности (не пересекается с
/// <c>HudLayoutZones</c>), не перехватывает ввод и не хранит игровое состояние — только
/// отображает снимок <c>PetRuntime</c>.
/// </remarks>
public partial class PetCompanionCard : Control
{
    private const float CardX = 8.0f;
    private const float CardY = 246.0f;
    private const float CardW = 252.0f;
    private const float CardH = 62.0f;
    private const int TitleFont = 11;
    private const int BodyFont = 9;
    private const int SmallFont = 8;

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

    /// <summary>Видимость карточки (выставляет <c>PetCompanionHost</c>).</summary>
    public bool CardVisible => _visible;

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
            $"{visible}|{name}|{summoned}|{moodLabel}|{modeLabel}|{health01:0.000}|{mood01:0.000}|{special01:0.000}|{specialReady}|{food}|{hotkeys}|{hints}|{message}");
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
            size = new Vector2(640.0f, 480.0f);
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

        var card = new Rect2(CardX, CardY, CardW, CardH);
        DrawRect(card, StationHubUiTheme.WithAlpha(StationHubUiTheme.HudBg, 0.88f));
        DrawRect(card, StationHubUiTheme.DimBorder, false, 1.0f);
        DrawRect(new Rect2(CardX, CardY, 3.0f, CardH), StationHubUiTheme.Cyan);

        float x = CardX + 9.0f;
        float w = CardW - 16.0f;
        string title = StationHubUiTheme.FitSingleLine(
            font,
            (_summoned ? "◆ " : "◇ ") + _name,
            w - 88.0f,
            TitleFont);
        DrawString(font, new Vector2(x, CardY + 14.0f), title, HorizontalAlignment.Left, w - 88.0f, TitleFont, _summoned ? StationHubUiTheme.Green : StationHubUiTheme.TextDim);
        string mood = StationHubUiTheme.FitSingleLine(font, _mood, 84.0f, BodyFont);
        DrawString(
            font,
            new Vector2(CardX + CardW - 94.0f, CardY + 14.0f),
            mood,
            HorizontalAlignment.Right,
            84.0f,
            BodyFont,
            MoodColor(_mood01));

        string mode = StationHubUiTheme.FitSingleLine(font, _mode, w, BodyFont);
        DrawString(font, new Vector2(x, CardY + 27.0f), mode, HorizontalAlignment.Left, w, BodyFont, StationHubUiTheme.Cyan);

        DrawBar(new Rect2(x, CardY + 32.0f, 104.0f, 5.0f), _health01, StationHubUiTheme.Red, StationHubUiTheme.Green);
        DrawBar(new Rect2(x + 116.0f, CardY + 32.0f, 104.0f, 5.0f), _mood01, StationHubUiTheme.Red, StationHubUiTheme.Cyan);

        string special = _specialReady
            ? "ОСОБАЯ: готова"
            : string.Create(CultureInfo.InvariantCulture, $"ОСОБАЯ: {_special01 * 100.0f:0}%");
        string status = string.Create(
            CultureInfo.InvariantCulture,
            $"{special} · ЕДА {_food} · {_hotkeys}");
        DrawString(
            font,
            new Vector2(x, CardY + 47.0f),
            StationHubUiTheme.FitSingleLine(font, status, w, SmallFont),
            HorizontalAlignment.Left,
            w,
            SmallFont,
            _specialReady ? StationHubUiTheme.Green : StationHubUiTheme.TextDim);

        string bottom = string.IsNullOrWhiteSpace(_message) ? _hints : _message;
        DrawString(
            font,
            new Vector2(x, CardY + 58.0f),
            StationHubUiTheme.FitSingleLine(font, bottom, w, SmallFont),
            HorizontalAlignment.Left,
            w,
            SmallFont,
            string.IsNullOrWhiteSpace(_message) ? StationHubUiTheme.TextDim : StationHubUiTheme.Orange);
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