using DarkSpace.Core.Seamless;
using Godot;

namespace DarkSpace.UI.Gameplay.Landing;

/// <summary>
/// HUD реального полёта в атмосфере (640×480, PS1): фаза, высота и вертикальная скорость, скорость,
/// угол траектории, тангаж и крен, среда, нагрев обшивки/целостность/аблятор, перегрузка и
/// турбулентность, расстояние до площадки и LOD земли, предупреждения и подсказка управления.
/// </summary>
/// <remarks>
/// Рисуется кодом шрифтом <see cref="ThemeDB.FallbackFont"/>, ввод не перехватывает, состояние
/// планеты/корабля не меняет. Строки формирует чистый
/// <see cref="AtmosphericFlightHudFormatter"/>.
/// </remarks>
public partial class AtmosphericFlightHud : Control
{
    private static readonly Color ColCyan = new(0.15f, 0.89f, 1.0f);
    private static readonly Color ColCyanBright = new(0.78f, 0.99f, 1.0f);
    private static readonly Color ColAmber = new(1.0f, 0.74f, 0.30f);
    private static readonly Color ColDanger = new(1.0f, 0.42f, 0.32f);
    private static readonly Color ColHudText = new(0.82f, 0.89f, 0.96f);
    private static readonly Color ColTextDim = new(0.58f, 0.70f, 0.85f);
    private static readonly Color ColPanel = new(0.012f, 0.02f, 0.045f, 0.97f);

    // Зона панели: над приборной панелью ShipHud (Dashboard начинается с y = 376 логических
    // пикселей), поэтому строка подсказки управления — последняя строка той же панели.
    private const float PanelX = 8.0f;
    private const float PanelY = 272.0f;
    private const float PanelWidth = 322.0f;
    private const float LineStep = 12.0f;
    private const int TitleFontSize = 11;
    private const int BodyFontSize = 9;
    private const int HintFontSize = 8;

    /// <summary>Активен ли HUD атмосферного полёта.</summary>
    public bool Active { get; set; }

    /// <summary>Строки HUD текущего кадра.</summary>
    public AtmosphericFlightHudLines Lines { get; set; }

    /// <summary>Есть ли предупреждение (подсветка красным).</summary>
    public bool WarningCritical { get; set; }

    /// <inheritdoc />
    public override void _Ready()
    {
        // Регрессия Phase 1B: полноэкранный Control по умолчанию имеет MouseFilter=Stop и
        // перехватывает InputEventMouseMotion до _UnhandledInput полёта — обзор мышью пропадал
        // на всей сцене, пока HUD существовал. HUD только рисует и не должен брать указатель.
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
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

        int line = 0;
        string[] body =
        {
            Lines.PhaseLine,
            Lines.AltitudeLine,
            Lines.SpeedLine,
            Lines.AirLine,
            Lines.HeatLine,
            Lines.LoadLine,
            Lines.SiteLine,
        };

        float panelHeight = (LineStep * (body.Length + 1)) + 8.0f;
        DrawRect(new Rect2(PanelX, PanelY, PanelWidth, panelHeight), ColPanel);
        DrawRect(new Rect2(PanelX, PanelY, PanelWidth, 1.0f), WithAlpha(ColCyan, 0.45f));
        DrawRect(new Rect2(PanelX, PanelY, 2.0f, panelHeight), WithAlpha(ColCyan, 0.55f));

        for (int i = 0; i < body.Length; i++)
        {
            if (string.IsNullOrEmpty(body[i]))
            {
                continue;
            }

            bool title = i == 0;
            Color color = i switch
            {
                0 => ColCyanBright,
                4 => Lines.HeatLine.Contains("ПЕРЕГ") ? ColDanger : ColHudText,
                _ => ColHudText,
            };
            Text(font, PanelX + 10.0f, PanelY + 7.0f + (LineStep * line) + (title ? 2.0f : 0.0f), body[i],
                title ? TitleFontSize : BodyFontSize, color);
            line++;
        }

        if (!string.IsNullOrEmpty(Lines.HintLine))
        {
            Text(font, PanelX + 10.0f, PanelY + 6.0f + (LineStep * line), Lines.HintLine, HintFontSize, ColTextDim);
        }

        if (!string.IsNullOrEmpty(Lines.WarningLine))
        {
            Color warn = WarningCritical ? ColDanger : ColAmber;
            float y = PanelY - 14.0f;
            DrawRect(new Rect2(PanelX, y - 2.0f, PanelWidth, 13.0f), new Color(0.05f, 0.02f, 0.02f, 0.9f));
            Text(font, PanelX + 10.0f, y + 8.0f, Lines.WarningLine, BodyFontSize, warn);
        }
    }

    /// <summary>Перерисовывает HUD при изменении состояния (вызывается адаптером каждый кадр).</summary>
    public void Refresh()
    {
        if (Active)
        {
            QueueRedraw();
        }
    }

    private void Text(Font font, float x, float y, string text, int fontSize, Color color)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        DrawString(font, new Vector2(x + 1.0f, y + 1.0f), text, HorizontalAlignment.Left, -1.0f, fontSize,
            new Color(0.0f, 0.0f, 0.0f, 0.9f * color.A));
        DrawString(font, new Vector2(x, y), text, HorizontalAlignment.Left, -1.0f, fontSize, color);
    }

    private static Color WithAlpha(Color color, float alpha) => new(color.R, color.G, color.B, alpha);
}