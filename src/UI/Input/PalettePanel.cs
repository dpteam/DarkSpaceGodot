using System;
using System.Collections.Generic;
using DarkSpace.Core.Input;
using Godot;

namespace DarkSpace.UI.Input;

/// <summary>
/// Палитра (список) команд корабля поверх полёта: открывается View/Create на геймпаде
/// или клавишей ` на клавиатуре. Недоступные пункты показываются серыми с причиной.
/// </summary>
public partial class PalettePanel : Control
{
    private const float PanelW = 440f;
    private const float PanelH = 440f;
    private const float RowH = 26f;
    private const float RowsTop = 66f;

    private static readonly Color Backdrop = new(0f, 0f, 0f, 0.72f);
    private static readonly Color PanelBg = new(0.025f, 0.04f, 0.07f, 0.96f);
    private static readonly Color PanelBorder = new(0.0f, 0.9f, 1.0f, 1.0f);
    private static readonly Color DimBorder = new(0.18f, 0.34f, 0.46f, 1.0f);
    private static readonly Color Green = new(0.49f, 0.99f, 0f, 1f);
    private static readonly Color Cyan = new(0.3f, 0.9f, 1.0f, 1f);
    private static readonly Color TextMain = new(0.83f, 0.9f, 0.96f, 1f);
    private static readonly Color TextDim = new(0.5f, 0.6f, 0.72f, 1f);
    private static readonly Color Highlight = new(0.07f, 0.16f, 0.17f, 0.92f);
    private static readonly Color Yellow = new(1f, 0.78f, 0.3f, 1f);

    /// <summary>Пункты палитры (обновляются при открытии/смене состояния).</summary>
    public IReadOnlyList<PaletteEntry> Entries { get; set; } = Array.Empty<PaletteEntry>();

    /// <summary>Индекс выбранного пункта.</summary>
    public int Selected { get; set; }

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <inheritdoc />
    public override void _Process(double delta) => QueueRedraw();

    /// <inheritdoc />
    public override void _Draw()
    {
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawRect(new Rect2(Vector2.Zero, size), Backdrop);
        float px = Mathf.Round((size.X - PanelW) * 0.5f);
        float py = Mathf.Round((size.Y - PanelH) * 0.5f);
        var panel = new Rect2(px, py, PanelW, PanelH);
        DrawRect(panel, PanelBg);
        DrawRect(panel, Green, false, 2f);
        DrawRect(panel.Grow(-3f), DimBorder, false, 1f);

        DrawString(font, new Vector2(px + 16f, py + 25f), "КОМАНДЫ КОРАБЛЯ", HorizontalAlignment.Left, -1f, 15, Green);
        DrawString(
            font,
            new Vector2(px + 16f, py + 43f),
            "Палитра доступна на клавиатуре (`) и на геймпаде (View/Create)",
            HorizontalAlignment.Left,
            -1f,
            9,
            TextDim);
        DrawLine(new Vector2(px + 12f, py + 52f), new Vector2(px + PanelW - 12f, py + 52f), DimBorder, 1f);

        int count = Entries.Count;
        int selected = count > 0 ? Math.Clamp(Selected, 0, count - 1) : 0;
        for (int i = 0; i < count; i++)
        {
            PaletteEntry entry = Entries[i];
            bool isSelected = i == selected;
            float rowY = py + RowsTop + (i * RowH);
            var row = new Rect2(px + 10f, rowY, PanelW - 20f, RowH - 3f);
            if (isSelected)
            {
                DrawRect(row, Highlight);
                DrawRect(row, entry.Enabled ? Green : Yellow, false, 1f);
                DrawRect(new Rect2(row.Position.X, row.Position.Y, 3f, row.Size.Y), entry.Enabled ? Green : Yellow);
            }

            Color titleColor = !entry.Enabled ? TextDim : isSelected ? Green : TextMain;
            string marker = isSelected ? "▸ " : "  ";
            string line = marker + entry.Title;
            if (!entry.Enabled && !string.IsNullOrEmpty(entry.DisabledReason))
            {
                line += " — " + entry.DisabledReason;
            }

            DrawString(
                font,
                new Vector2(row.Position.X + 10f, rowY + 16f),
                line,
                HorizontalAlignment.Left,
                row.Size.X - 16f,
                12,
                titleColor);
        }

        if (count == 0)
        {
            DrawString(font, new Vector2(px + 20f, py + RowsTop + 14f), "Нет доступных команд", HorizontalAlignment.Left, -1f, 12, TextDim);
        }

        DrawString(
            font,
            new Vector2(px + 14f, py + PanelH - 12f),
            Controls.PaletteHint(),
            HorizontalAlignment.Left,
            PanelW - 28f,
            10,
            Cyan);
    }
}
