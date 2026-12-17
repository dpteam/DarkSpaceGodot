using System;
using System.Collections.Generic;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>Модель данных панели сна NPC для отрисовки (без логики).</summary>
public sealed class HubSleepPanelModel
{
    /// <summary>Показывать ли панель.</summary>
    public bool Visible { get; set; }

    /// <summary>Заголовок панели.</summary>
    public string Title { get; set; } = "СПЯЩИЕ";

    /// <summary>Имя выбранного NPC.</summary>
    public string TargetName { get; set; } = string.Empty;

    /// <summary>Строка состояния/позы (например, «спит на скамейке · Zzz»).</summary>
    public string StateText { get; set; } = string.Empty;

    /// <summary>Недовольство 0…1 (рисуется полосой).</summary>
    public float Grumpiness01 { get; set; }

    /// <summary>Текст недовольства («Спокоен»/«Недоволен» и т.п.).</summary>
    public string GrumpinessText { get; set; } = string.Empty;

    /// <summary>Основная реплика/подсказка выбранного NPC.</summary>
    public string Line { get; set; } = string.Empty;

    /// <summary>Реплика соседа/охраны/питомца (может быть пустой).</summary>
    public string NeighborLine { get; set; } = string.Empty;

    /// <summary>Статус микрофона и уровень (0…1).</summary>
    public string MicText { get; set; } = string.Empty;

    /// <summary>Уровень громкости микрофона 0…1 для индикатора.</summary>
    public float MicLevel01 { get; set; }

    /// <summary>Подсказка управления.</summary>
    public string Hints { get; set; } = string.Empty;
}

/// <summary>
/// PS1-оверлей модуля сна NPC (640×480, логическая сетка): показывает выбранного спящего,
/// индикатор Zzz, недовольство, реплики, статус микрофона и подсказки клавиш.
/// </summary>
/// <remarks>
/// Рисуется кодом без ассетов, не перехватывает ввод (<see cref="Control.MouseFilterEnum.Ignore"/>).
/// Подключается standalone-компаньоном <c>HubNpcSleepCompanion</c>; позиция настраивается
/// свойствами <see cref="PanelX"/>/<see cref="PanelY"/>.
/// </remarks>
public partial class HubSleepPanel : Control
{
    private const float DesignWidth = 640.0f;
    private const float DesignHeight = 480.0f;
    private const int TitleFont = 11;
    private const int BodyFont = 10;
    private const int SmallFont = 9;
    private const float Padding = 8.0f;

    private HubSleepPanelModel _model = new();

    /// <summary>Левый край панели в логической сетке 640×480.</summary>
    public float PanelX { get; set; } = 404.0f;

    /// <summary>Верхний край панели в логической сетке 640×480.</summary>
    public float PanelY { get; set; } = 74.0f;

    /// <summary>Ширина панели в логической сетке 640×480.</summary>
    public float PanelWidth { get; set; } = 228.0f;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
    }

    /// <summary>Обновляет содержимое панели и перерисовывает её.</summary>
    /// <param name="model">Модель; <see langword="null"/> скрывает панель.</param>
    public void Present(HubSleepPanelModel? model)
    {
        _model = model ?? new HubSleepPanelModel { Visible = false };
        Visible = _model.Visible;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_model.Visible)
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
            size = new Vector2(DesignWidth, DesignHeight);
        }

        float scale = Mathf.Min(size.X / DesignWidth, size.Y / DesignHeight);
        if (scale <= 0.0001f)
        {
            return;
        }

        Vector2 offset = new(
            Mathf.Round((size.X - (DesignWidth * scale)) * 0.5f),
            Mathf.Round((size.Y - (DesignHeight * scale)) * 0.5f));
        DrawSetTransform(offset, 0.0f, new Vector2(scale, scale));

        float width = Mathf.Clamp(PanelWidth, 160.0f, 320.0f);
        float textWidth = width - (Padding * 2.0f);
        string title = StationHubUiTheme.FitSingleLine(font, _model.Title, textWidth, TitleFont);
        string target = StationHubUiTheme.FitSingleLine(font, _model.TargetName, textWidth, BodyFont);
        string state = StationHubUiTheme.FitSingleLine(font, _model.StateText, textWidth, SmallFont);
        string grump = StationHubUiTheme.FitSingleLine(font, _model.GrumpinessText, textWidth, SmallFont);
        string line = StationHubUiTheme.FitSingleLine(font, _model.Line, textWidth, SmallFont);
        string neighbor = StationHubUiTheme.FitSingleLine(font, _model.NeighborLine, textWidth, SmallFont);
        string mic = StationHubUiTheme.FitSingleLine(font, _model.MicText, textWidth, SmallFont);
        string hints = StationHubUiTheme.FitSingleLine(font, _model.Hints, textWidth, SmallFont);

        float height = 26.0f + 14.0f + 14.0f + 14.0f + 14.0f + 14.0f + 14.0f + 14.0f + (Padding);
        var rect = new Rect2(PanelX, PanelY, width, height);
        DrawRect(rect, StationHubUiTheme.WithAlpha(StationHubUiTheme.HudBg, 0.92f));
        DrawRect(rect, StationHubUiTheme.DimBorder, false, 1.0f);
        DrawRect(new Rect2(PanelX, PanelY, 3.0f, height), StationHubUiTheme.Cyan);

        float x = PanelX + Padding;
        float y = PanelY + Padding + 9.0f;
        DrawString(font, new Vector2(x, y), title, HorizontalAlignment.Left, textWidth, TitleFont, StationHubUiTheme.Cyan);
        y += 14.0f;
        DrawString(font, new Vector2(x, y), target, HorizontalAlignment.Left, textWidth, BodyFont, StationHubUiTheme.TextMain);
        y += 13.0f;
        DrawString(font, new Vector2(x, y), state, HorizontalAlignment.Left, textWidth, SmallFont, StationHubUiTheme.Yellow);
        y += 13.0f;

        // Полоса недовольства: фон + заполнение (зелёный → жёлтый → красный).
        float barWidth = textWidth;
        var barBg = new Rect2(x, y - 7.0f, barWidth, 5.0f);
        DrawRect(barBg, StationHubUiTheme.WithAlpha(StationHubUiTheme.TextDim, 0.35f));
        float grump01 = Mathf.Clamp(_model.Grumpiness01, 0.0f, 1.0f);
        Color fill = grump01 < 0.35f ? StationHubUiTheme.Green : grump01 < 0.65f ? StationHubUiTheme.Yellow : StationHubUiTheme.Red;
        if (grump01 > 0.0f)
        {
            DrawRect(new Rect2(x, y - 7.0f, barWidth * grump01, 5.0f), fill);
        }

        DrawString(font, new Vector2(x, y + 7.0f), grump, HorizontalAlignment.Left, textWidth, SmallFont, StationHubUiTheme.TextDim);
        y += 20.0f;
        DrawString(font, new Vector2(x, y), line, HorizontalAlignment.Left, textWidth, SmallFont, StationHubUiTheme.TextMain);
        y += 13.0f;
        if (!string.IsNullOrEmpty(neighbor))
        {
            DrawString(font, new Vector2(x, y), neighbor, HorizontalAlignment.Left, textWidth, SmallFont, StationHubUiTheme.Orange);
        }

        y += 13.0f;
        DrawString(font, new Vector2(x, y), mic, HorizontalAlignment.Left, textWidth, SmallFont, StationHubUiTheme.TextDim);
        float mic01 = Mathf.Clamp(_model.MicLevel01, 0.0f, 1.0f);
        var micBg = new Rect2(x + barWidth - 34.0f, y - 7.0f, 34.0f, 5.0f);
        DrawRect(micBg, StationHubUiTheme.WithAlpha(StationHubUiTheme.TextDim, 0.3f));
        if (mic01 > 0.0f)
        {
            DrawRect(new Rect2(x + barWidth - 34.0f, y - 7.0f, 34.0f * mic01, 5.0f), StationHubUiTheme.Cyan);
        }

        y += 13.0f;
        DrawString(font, new Vector2(x, y), hints, HorizontalAlignment.Left, textWidth, SmallFont, StationHubUiTheme.TextDim);
    }
}
