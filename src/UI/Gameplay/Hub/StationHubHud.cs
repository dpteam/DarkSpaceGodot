using System;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.UI;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Необязательный лёгкий HUD станционного хаба (PS1, 640×480): название станции в верхней строке,
/// текущая цель, бейдж активного/принятого контракта и нижняя подсказка по управлению.
/// </summary>
/// <remarks>
/// <para>
/// Не перехватывает ввод (<see cref="Control.MouseFilter"/> = <c>Ignore</c>) и не конфликтует с
/// промптом взаимодействия мира E1: интегратор может использовать HUD целиком, только отдельные
/// его строки или вовсе не использовать. Все строки задаются хостом через <see cref="Configure"/>.
/// </para>
/// </remarks>
public partial class StationHubHud : Control
{
    private static readonly float StripHeight = HudLayoutZones.StationTopBar.Height;
    private const float ObjectiveWidth = 232f;
    private static readonly float ObjectiveTop = HudLayoutZones.StationInfo.Y;
    private const float ObjectiveRightMargin = 10f;
    private static readonly HudRect BottomStripZone = HudLayoutZones.StationBottomHint;
    private static readonly float BottomStripHeight = BottomStripZone.Height;
    private const int StationFont = 12;
    private const int InfoFont = 10;
    private const int HeaderFont = 9;
    private const int ObjectiveFont = 11;
    private const int ContractFont = 10;
    private const int HintFont = 10;

    private string _stationName = string.Empty;
    private string _objective = string.Empty;
    private string _controlsHint = string.Empty;
    private string _statusLine = string.Empty;
    private MissionState? _activeMission;
    private MissionOffer? _pendingOffer;

    /// <summary>Показывать ли HUD (скрывается на время модальных панелей диалога/доски).</summary>
    public bool HudVisible { get; private set; } = true;

    /// <summary>Название станции для верхней строки.</summary>
    public string StationName => _stationName;

    /// <summary>Текущая цель игрока в хабе.</summary>
    public string Objective => _objective;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = HudVisible;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (HudVisible)
        {
            QueueRedraw();
        }
    }

    /// <summary>
    /// Задаёт все данные HUD одним вызовом (обычно при входе в хаб, смене цели или принятии контракта).
    /// </summary>
    /// <param name="stationName">Название станции.</param>
    /// <param name="objective">Текущая цель (например, «Подойдите к терминалу контрактов»).</param>
    /// <param name="controlsHint">Нижняя подсказка управления; пустая строка скрывает полосу.</param>
    /// <param name="activeMission">Активный контракт игрока или <see langword="null"/>.</param>
    /// <param name="pendingOffer">Контракт, выбранный на доске, но ещё не подтверждённый или <see langword="null"/>.</param>
    /// <param name="statusLine">Необязательная строка справа вверху (кредиты/топливо/смена).</param>
    public void Configure(
        string stationName,
        string objective,
        string? controlsHint = null,
        MissionState? activeMission = null,
        MissionOffer? pendingOffer = null,
        string? statusLine = null)
    {
        _stationName = stationName ?? string.Empty;
        _objective = objective ?? string.Empty;
        _controlsHint = controlsHint ?? string.Empty;
        _activeMission = activeMission;
        _pendingOffer = pendingOffer;
        _statusLine = statusLine ?? string.Empty;
        HudVisible = true;
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Обновляет только строку цели.</summary>
    /// <param name="objective">Новый текст цели.</param>
    public void SetObjective(string? objective)
    {
        _objective = objective ?? string.Empty;
        QueueRedraw();
    }

    /// <summary>Обновляет бейдж контракта (активный имеет приоритет над принятым к оформлению).</summary>
    /// <param name="activeMission">Активный контракт или <see langword="null"/>.</param>
    /// <param name="pendingOffer">Принятый к оформлению контракт или <see langword="null"/>.</param>
    public void SetContract(MissionState? activeMission, MissionOffer? pendingOffer)
    {
        _activeMission = activeMission;
        _pendingOffer = pendingOffer;
        QueueRedraw();
    }

    /// <summary>Обновляет правую строку статуса (кредиты/топливо/смена).</summary>
    /// <param name="statusLine">Готовый текст или <see langword="null"/>.</param>
    public void SetStatusLine(string? statusLine)
    {
        _statusLine = statusLine ?? string.Empty;
        QueueRedraw();
    }

    /// <summary>Показывает или скрывает HUD (на время диалога/доски).</summary>
    /// <param name="visible">Новое состояние видимости.</param>
    public void SetHudVisible(bool visible)
    {
        HudVisible = visible;
        Visible = visible;
        if (visible)
        {
            QueueRedraw();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!HudVisible)
        {
            return;
        }

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        // Верхняя строка станции.
        DrawRect(new Rect2(0f, 0f, size.X, StripHeight), StationHubUiTheme.HudBg);
        DrawLine(new Vector2(0f, StripHeight), new Vector2(size.X, StripHeight), StationHubUiTheme.Green, 1.5f);
        string title = string.IsNullOrWhiteSpace(_stationName)
            ? "СТАНЦИЯ"
            : $"СТАНЦИЯ «{_stationName}»";
        float statusWidth = string.IsNullOrEmpty(_statusLine) ? 0f : Math.Min(300f, size.X * 0.5f);
        float titleMax = size.X - 16f - (statusWidth > 0f ? statusWidth + 8f : 0f);
        DrawString(
            font,
            new Vector2(8f, 18f),
            StationHubUiTheme.FitSingleLine(font, title, titleMax, StationFont),
            HorizontalAlignment.Left,
            titleMax,
            StationFont,
            StationHubUiTheme.Green);
        if (!string.IsNullOrEmpty(_statusLine))
        {
            DrawString(
                font,
                new Vector2(size.X - 8f - statusWidth, 18f),
                StationHubUiTheme.FitSingleLine(font, _statusLine, statusWidth, InfoFont),
                HorizontalAlignment.Right,
                statusWidth,
                InfoFont,
                StationHubUiTheme.Cyan);
        }

        // Блок цели и контракта справа под верхней строкой.
        string contractLine = BuildContractLine(out Color contractColor);
        if (!string.IsNullOrEmpty(_objective) || contractLine.Length > 0)
        {
            float left = size.X - ObjectiveWidth - ObjectiveRightMargin;
            string fittedObjective = StationHubUiTheme.FitMultiline(
                font,
                _objective,
                ObjectiveWidth - 20f,
                ObjectiveFont,
                2,
                out int objectiveLines);
            int safeLines = Math.Max(1, objectiveLines);
            float boxHeight = Mathf.Min(HudLayoutZones.StationInfo.Height, 30f + (safeLines * 15f) + (contractLine.Length > 0 ? 17f : 5f));
            var box = new Rect2(left, ObjectiveTop, ObjectiveWidth, boxHeight);
            DrawRect(box, StationHubUiTheme.HudBg);
            DrawRect(box, StationHubUiTheme.DimBorder, false, 1f);
            DrawRect(new Rect2(box.Position.X, box.Position.Y, 3f, box.Size.Y), StationHubUiTheme.Cyan);

            DrawString(
                font,
                new Vector2(box.Position.X + 10f, box.Position.Y + 14f),
                "ЦЕЛЬ",
                HorizontalAlignment.Left,
                -1f,
                HeaderFont,
                StationHubUiTheme.TextDim);
            // Первая базовая линия цели — на 16 px ниже заголовка «ЦЕЛЬ» (Y в DrawMultilineString — базовая линия).
            DrawMultilineString(
                font,
                new Vector2(box.Position.X + 10f, box.Position.Y + 30f),
                fittedObjective,
                HorizontalAlignment.Left,
                box.Size.X - 20f,
                ObjectiveFont,
                2,
                StationHubUiTheme.TextMain);
            if (contractLine.Length > 0)
            {
                DrawString(
                    font,
                    new Vector2(box.Position.X + 10f, box.Position.Y + box.Size.Y - 8f),
                    StationHubUiTheme.FitSingleLine(font, contractLine, box.Size.X - 20f, ContractFont),
                    HorizontalAlignment.Left,
                    box.Size.X - 20f,
                    ContractFont,
                    contractColor);
            }
        }

        // Нижняя полоса подсказки по управлению.
        if (!string.IsNullOrEmpty(_controlsHint))
        {
            float top = BottomStripZone.Y;
            DrawRect(new Rect2(0f, top, size.X, BottomStripHeight), StationHubUiTheme.HudBg);
            DrawLine(new Vector2(0f, top), new Vector2(size.X, top), StationHubUiTheme.DimBorder, 1f);
            DrawString(
                font,
                new Vector2(BottomStripZone.X, top + 15f),
                StationHubUiTheme.FitSingleLine(font, _controlsHint, BottomStripZone.Width, HintFont),
                HorizontalAlignment.Center,
                BottomStripZone.Width,
                HintFont,
                StationHubUiTheme.TextDim);
        }
    }

    private string BuildContractLine(out Color color)
    {
        if (_activeMission is { } active)
        {
            color = StationHubUiTheme.Yellow;
            return $"АКТИВЕН: {StationHubUiTheme.TypeTitle(active.Offer.Type)} · {StationHubUiTheme.OfferShortTitle(active.Offer)}";
        }

        if (_pendingOffer is { } pending)
        {
            color = StationHubUiTheme.Green;
            return $"КОНТРАКТ: {StationHubUiTheme.TypeTitle(pending.Type)} · {StationHubUiTheme.OfferShortTitle(pending)} · №{pending.OfferIndex}";
        }

        color = StationHubUiTheme.TextDim;
        return string.Empty;
    }
}
