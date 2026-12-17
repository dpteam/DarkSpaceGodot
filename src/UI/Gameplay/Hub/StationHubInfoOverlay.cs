using System;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.UI;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Лёгкая информационная плашка хаба станции (слой UI поверх HUD мира E1): статус игрока
/// (кредиты/топливо/печать души), текущая цель и бейдж принятого/активного контракта.
/// </summary>
/// <remarks>
/// <para>
/// Не перехватывает ввод (<see cref="Control.MouseFilter"/> = <c>Ignore</c>) и не рисует подсказок
/// управления — их уже показывает <c>HubHudOverlay</c> мира E1. Плашка располагается в правом верхнем
/// углу ниже верхней полосы подсказок (y ≥ 58) и скрывается интегратором на время модальных панелей
/// диалога/доски.
/// </para>
/// <para>
/// Всё содержимое задаётся хостом через <see cref="SetStatus"/>, <see cref="SetObjective"/> и
/// <see cref="SetContract"/>; координаты рисуются в логической сетке 640×480 и масштабируются по
/// фактическому размеру контрола (как в <c>HubHudOverlay</c>).
/// </para>
/// </remarks>
public partial class StationHubInfoOverlay : Control
{
    private const float DesignWidth = HudLayoutZones.DesignWidth;
    private const float DesignHeight = HudLayoutZones.DesignHeight;
    private static readonly HudRect InfoZone = HudLayoutZones.StationInfo;
    private static readonly float RightEdge = InfoZone.Right;
    private static readonly float CardTop = InfoZone.Y;
    private const float CardPadX = 8.0f;
    private const float CardPadY = 5.0f;
    private const int StatusFont = 10;
    private const int LineFont = 10;
    private const int SmallFont = 9;
    private static readonly float MaxCardWidth = InfoZone.Width;

    private string _status = string.Empty;
    private string _objective = string.Empty;
    private string _contract = string.Empty;
    private string _livingLine = string.Empty;
    private Color _contractColor = RunUiFormat.Green;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (Visible)
        {
            QueueRedraw();
        }
    }

    /// <summary>Задаёт строку статуса (кредиты/топливо/печать души).</summary>
    /// <param name="text">Готовый текст или пустая строка.</param>
    public void SetStatus(string? text)
    {
        string value = text ?? string.Empty;
        if (string.Equals(value, _status, StringComparison.Ordinal))
        {
            return;
        }

        _status = value;
        QueueRedraw();
    }

    /// <summary>Задаёт строку текущей цели игрока в хабе.</summary>
    /// <param name="text">Готовый текст или пустая строка.</param>
    public void SetObjective(string? text)
    {
        string value = text ?? string.Empty;
        if (string.Equals(value, _objective, StringComparison.Ordinal))
        {
            return;
        }

        _objective = value;
        QueueRedraw();
    }

    /// <summary>Задаёт строку контракта (принят к оформлению / активен) и её цвет.</summary>
    /// <param name="text">Готовый текст или пустая строка.</param>
    /// <param name="color">Цвет текста строки контракта.</param>
    public void SetContract(string? text, Color color)
    {
        string value = text ?? string.Empty;
        if (string.Equals(value, _contract, StringComparison.Ordinal) && color == _contractColor)
        {
            return;
        }

        _contract = value;
        _contractColor = color;
        QueueRedraw();
    }

    /// <summary>
    /// Задаёт строку «живой станции»: настроение/трафик и короткий слух рынка или новость табло.
    /// </summary>
    /// <param name="text">Готовый текст или пустая строка (строка скрывается).</param>
    public void SetLivingStationLine(string? text)
    {
        string value = text ?? string.Empty;
        if (string.Equals(value, _livingLine, StringComparison.Ordinal))
        {
            return;
        }

        _livingLine = value;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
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

        string status = _status;
        string objective = _objective.Length > 0 ? "ЦЕЛЬ: " + _objective : string.Empty;
        string contract = _contract;
        string living = _livingLine;
        if (status.Length == 0 && objective.Length == 0 && contract.Length == 0 && living.Length == 0)
        {
            return;
        }

        // Ширина карточки — по самой длинной строке, но не шире отведённой зоны справа.
        float textLimit = MaxCardWidth - (CardPadX * 2.0f);
        status = StationHubUiTheme.FitSingleLine(font, status, textLimit, StatusFont);
        objective = StationHubUiTheme.FitSingleLine(font, objective, textLimit, LineFont);
        contract = StationHubUiTheme.FitSingleLine(font, contract, textLimit, SmallFont);
        living = StationHubUiTheme.FitSingleLine(font, living, textLimit, SmallFont);
        float contentWidth = 0.0f;
        contentWidth = Mathf.Max(contentWidth, Measure(font, status, StatusFont));
        contentWidth = Mathf.Max(contentWidth, Measure(font, objective, LineFont));
        contentWidth = Mathf.Max(contentWidth, Measure(font, contract, SmallFont));
        contentWidth = Mathf.Max(contentWidth, Measure(font, living, SmallFont));
        float cardWidth = Mathf.Min(MaxCardWidth, contentWidth + (CardPadX * 2.0f));
        float cardHeight = Mathf.Min(InfoZone.Height, CardPadY * 2.0f + 13.0f + 14.0f
            + (contract.Length > 0 ? 12.0f : 0.0f)
            + (living.Length > 0 ? 12.0f : 0.0f));
        float cardX = RightEdge - cardWidth;
        var cardRect = new Rect2(cardX, CardTop, cardWidth, cardHeight);
        DrawRect(cardRect, RunUiFormat.HudBg);
        DrawRect(cardRect, RunUiFormat.DimBorder, false, 1.0f);

        float right = cardX + cardWidth - CardPadX;
        float y = CardTop + CardPadY + 9.0f;
        if (status.Length > 0)
        {
            DrawStringRight(font, right, y, status, StatusFont, RunUiFormat.Cyan);
        }

        y += 14.0f;
        if (objective.Length > 0)
        {
            DrawStringRight(font, right, y, objective, LineFont, RunUiFormat.TextMain);
        }

        if (contract.Length > 0)
        {
            y += 12.0f;
            DrawStringRight(font, right, y, contract, SmallFont, _contractColor);
        }

        if (living.Length > 0)
        {
            y += 12.0f;
            DrawStringRight(font, right, y, living, SmallFont, RunUiFormat.TextDim);
        }
    }

    private static float Measure(Font font, string text, int fontSize)
        => text.Length == 0 ? 0.0f : font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X;

    private void DrawStringRight(Font font, float rightX, float baseline, string text, int fontSize, Color color)
    {
        float width = Measure(font, text, fontSize);
        DrawString(font, new Vector2(rightX - width + 1.0f, baseline + 1.0f), text, HorizontalAlignment.Left, -1.0f, fontSize, new Color(0.0f, 0.0f, 0.0f, 0.8f));
        DrawString(font, new Vector2(rightX - width, baseline), text, HorizontalAlignment.Left, -1.0f, fontSize, color);
    }
}
