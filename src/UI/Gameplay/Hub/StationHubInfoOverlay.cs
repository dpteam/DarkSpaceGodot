using System;
using System.Collections.Generic;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.UI;
using DarkSpace.UI.Hud;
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
/// Карточка не висит на экране вечно: через <see cref="HubHudChromePolicy.StationCardCompactAfterSeconds"/>
/// секунд без действий игрока она сворачивается до названия и параметров станции (уровень
/// <see cref="HubStationCardLevel.Compact"/>), а через
/// <see cref="HubHudChromePolicy.StationCardHideAfterSeconds"/> — полностью скрывается. Любое действие
/// (движение, взаимодействие, смена статуса/цели/контракта) возвращает полный вид. При открытой
/// модалке, паузе, путеводителе, колесе эмоций или сцене старта карточка скрыта целиком
/// (<see cref="SuppressedProvider"/>) и возвращается после закрытия панели.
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
    private const float TitleLineHeight = 13.0f;
    private const float BodyLineHeight = 12.0f;
    private static readonly float MaxCardWidth = InfoZone.Width;

    private readonly HubChromeIdleTracker _idle = new();
    private string _status = string.Empty;
    private string _objective = string.Empty;
    private string _contract = string.Empty;
    private string _livingLine = string.Empty;
    private string _stationTitle = string.Empty;
    private string _stationDetail = string.Empty;
    private string _mapPrompt = string.Empty;
    private Color _contractColor = RunUiFormat.Green;
    private HubStationCardLevel _level = HubStationCardLevel.Full;
    private long _lastActivitySequence = long.MinValue;
    private bool _wasSuppressed;

    /// <summary>
    /// Условие хоста: <see langword="true"/>, когда открыта модалка, пауза, путеводитель или
    /// сцена старта — карточка полностью скрыта и возвращается после закрытия панели.
    /// </summary>
    public Func<bool>? SuppressedProvider { get; set; }

    /// <summary>
    /// Счётчик активности игрока (растёт при движении и взаимодействиях). Смена значения
    /// сбрасывает простой, и карточка снова показывается полностью.
    /// </summary>
    public Func<long>? ActivityProvider { get; set; }

    /// <summary>Текущий уровень карточки: полная, компактная или скрытая.</summary>
    public HubStationCardLevel CardLevel => _level;

    /// <summary>Сообщает, что игрок что-то сделал: простой сбрасывается и карточка раскрывается.</summary>
    public void NotifyActivity() => _idle.NotifyActivity();

    /// <summary>Строка идентичности станции (название, тир, население) для карточки хаба.</summary>
    public string StationTitleLine => _stationTitle;

    /// <summary>Строка параметров станции (палубы, комнаты, службы, тайны, якоря).</summary>
    public string StationDetailLine => _stationDetail;

    /// <summary>Подсказка открытия карты станции (например, «КАРТА СТАНЦИИ (M)»).</summary>
    public string MapPrompt => _mapPrompt;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        // Карточка сворачивается и в паузе: отсчёт простоя не должен зависеть от дерева сцены.
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
HudSettingsAccess.ApplyOpacity(this);
        if (!Visible)
        {
            return;
        }

        long sequence = ActivityProvider?.Invoke() ?? 0L;
        if (sequence != _lastActivitySequence)
        {
            _lastActivitySequence = sequence;
            _idle.NotifyActivity();
        }

        bool suppressed = SuppressedProvider?.Invoke() ?? false;
        if (!HubHudChromePolicy.AmbientChromeVisible(hubRoam: true, modalOpen: suppressed))
        {
            // Панель открыта: простой не копится, а после закрытия карточка вернётся полной.
            _wasSuppressed = true;
            if (_level != HubStationCardLevel.Hidden)
            {
                _level = HubStationCardLevel.Hidden;
                QueueRedraw();
            }

            return;
        }

        if (_wasSuppressed)
        {
            _wasSuppressed = false;
            _idle.NotifyActivity();
        }
        else
        {
            _idle.Tick(delta);
        }

        HubStationCardLevel level = HubHudChromePolicy.ResolveStationCard(ambientVisible: true, _idle.IdleSeconds);
        if (level != _level)
        {
            _level = level;
            // Переход в Hidden тоже требует перерисовки, иначе полная карточка останется на экране.
            QueueRedraw();
            return;
        }

        if (level != HubStationCardLevel.Hidden)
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
        _idle.NotifyActivity();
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
        _idle.NotifyActivity();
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
        _idle.NotifyActivity();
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
        _idle.NotifyActivity();
        QueueRedraw();
    }

    /// <summary>
    /// Задаёт блок мега-станции в карточке хаба: идентичность, параметры плана и подсказку карты.
    /// </summary>
    /// <param name="titleLine">Название/тир/население или пустая строка.</param>
    /// <param name="detailLine">Палубы/комнаты/службы/тайны/якоря или пустая строка.</param>
    /// <param name="mapPrompt">Подсказка «КАРТА СТАНЦИИ (M)» или пустая строка.</param>
    public void SetStationProfile(string? titleLine, string? detailLine, string? mapPrompt = null)
    {
        string title = titleLine ?? string.Empty;
        string detail = detailLine ?? string.Empty;
        string prompt = mapPrompt ?? string.Empty;
        if (string.Equals(title, _stationTitle, StringComparison.Ordinal)
            && string.Equals(detail, _stationDetail, StringComparison.Ordinal)
            && string.Equals(prompt, _mapPrompt, StringComparison.Ordinal))
        {
            return;
        }

        _stationTitle = title;
        _stationDetail = detail;
        _mapPrompt = prompt;
        _idle.NotifyActivity();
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

        // Карточку и строку новостей можно выключить в разделе «ИНТЕРФЕЙС / HUD»: рисуем
        // ровно то, что разрешено, не меняя вёрстку и зоны 640×480.
        HudSettings hud = HudSettingsAccess.Current;
        if (!HudVisibilityPolicy.ShowStationCard(hud))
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

        string stationTitle = _stationTitle;
        string stationDetail = _stationDetail;
        string mapPrompt = _mapPrompt;
        string status = _status;
        string objective = _objective.Length > 0 ? "ЦЕЛЬ: " + _objective : string.Empty;
        string contract = _contract;
        string living = HudVisibilityPolicy.ShowNewsLine(hud) ? _livingLine : string.Empty;

        // Уровень карточки: модалка/пауза/путеводитель и долгий простой убирают подробности.
        HubStationCardLevel level = _level;
        if (level == HubStationCardLevel.Hidden)
        {
            return;
        }

        if (level == HubStationCardLevel.Compact)
        {
            mapPrompt = string.Empty;
            status = string.Empty;
            objective = string.Empty;
            contract = string.Empty;
            living = string.Empty;
        }

        // Порядок строк карточки; приоритеты и лимит строк живут в HubCardLayout.
        var rows = new List<CardRow>(7);
        AddRow(rows, HubCardRowKind.Title, stationTitle, LineFont, TitleLineHeight, RunUiFormat.Green);
        AddRow(rows, HubCardRowKind.Detail, stationDetail, SmallFont, BodyLineHeight, RunUiFormat.TextMain);
        AddRow(rows, HubCardRowKind.MapPrompt, mapPrompt, SmallFont, BodyLineHeight, RunUiFormat.Yellow);
        AddRow(rows, HubCardRowKind.Status, status, StatusFont, TitleLineHeight, RunUiFormat.Cyan);
        AddRow(rows, HubCardRowKind.Objective, objective, LineFont, TitleLineHeight, RunUiFormat.TextMain);
        AddRow(rows, HubCardRowKind.Contract, contract, SmallFont, BodyLineHeight, _contractColor);
        AddRow(rows, HubCardRowKind.Living, living, SmallFont, BodyLineHeight, RunUiFormat.TextDim);
        if (rows.Count == 0)
        {
            return;
        }

        // Ширина текста — по самой длинной строке, но не шире отведённой зоны справа.
        // Перенос идёт по словам: длинное название/цель/настроение не режется посреди слова.
        float textLimit = MaxCardWidth - (CardPadX * 2.0f);
        var wrapped = new List<(CardRow Row, IReadOnlyList<string> Lines)>(rows.Count);
        var requests = new List<HubCardRowRequest>(rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            CardRow row = rows[i];
            IReadOnlyList<string> lines = HudTextLayout.WrapWordsMeasured(
                row.Text,
                text => Measure(font, text, row.FontSize),
                textLimit,
                HubCardLayout.MaxLines(row.Kind));
            if (lines.Count == 0)
            {
                continue;
            }

            wrapped.Add((row, lines));
            requests.Add(new HubCardRowRequest(row.Kind, lines.Count, row.LineHeight));
        }

        if (wrapped.Count == 0)
        {
            return;
        }

        // Карточка может быть выше StationInfo: перенос получает вертикальный бюджет до баннера
        // и чата, чтобы не наезжать на соседние элементы и не обрезать строки без нужды.
        float bodyLimit = HudLayoutZones.StationCardMaxHeight - (CardPadY * 2.0f);
        IReadOnlyList<HubCardRowPlan> plan = HubCardLayout.Plan(requests, bodyLimit);
        if (plan.Count == 0)
        {
            return;
        }

        float contentWidth = 0.0f;
        float bodyHeight = 0.0f;
        for (int p = 0; p < plan.Count; p++)
        {
            HubCardRowPlan rowPlan = plan[p];
            int index = FindRow(wrapped, rowPlan.Kind);
            if (index < 0)
            {
                continue;
            }

            CardRow row = wrapped[index].Row;
            IReadOnlyList<string> lines = wrapped[index].Lines;
            int count = Math.Min(rowPlan.Lines, lines.Count);
            for (int i = 0; i < count; i++)
            {
                contentWidth = Mathf.Max(contentWidth, Measure(font, lines[i], row.FontSize));
            }

            bodyHeight += count * row.LineHeight;
            if (p < plan.Count - 1)
            {
                bodyHeight += HubCardLayout.RowGap;
            }
        }

        float cardWidth = Mathf.Min(MaxCardWidth, contentWidth + (CardPadX * 2.0f));
        float cardHeight = Mathf.Min(HudLayoutZones.StationCardMaxHeight, bodyHeight + (CardPadY * 2.0f));
        float cardX = RightEdge - cardWidth;
        var cardRect = new Rect2(cardX, CardTop, cardWidth, cardHeight);
        DrawRect(cardRect, RunUiFormat.HudBg);
        DrawRect(cardRect, RunUiFormat.DimBorder, false, 1.0f);

        // Левое выравнивание: перенесённые по словам абзацы читаются ровной колонкой.
        float textX = cardX + CardPadX;
        float y = CardTop + CardPadY;
        for (int p = 0; p < plan.Count; p++)
        {
            HubCardRowPlan rowPlan = plan[p];
            int index = FindRow(wrapped, rowPlan.Kind);
            if (index < 0)
            {
                continue;
            }

            CardRow row = wrapped[index].Row;
            IReadOnlyList<string> lines = wrapped[index].Lines;
            int count = Math.Min(rowPlan.Lines, lines.Count);
            for (int i = 0; i < count; i++)
            {
                float baseline = y + row.LineHeight - 3.0f;
                DrawRowLine(font, new Vector2(textX, baseline), lines[i], row.FontSize, row.Color);
                y += row.LineHeight;
            }

            if (p < plan.Count - 1)
            {
                y += HubCardLayout.RowGap;
            }
        }
    }

    /// <summary>Одна готовая строка карточки до переноса по ширине.</summary>
    private readonly record struct CardRow(
        HubCardRowKind Kind,
        string Text,
        int FontSize,
        float LineHeight,
        Color Color);

    private static void AddRow(
        List<CardRow> rows,
        HubCardRowKind kind,
        string text,
        int fontSize,
        float lineHeight,
        Color color)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            rows.Add(new CardRow(kind, text, fontSize, lineHeight, color));
        }
    }

    private static int FindRow(List<(CardRow Row, IReadOnlyList<string> Lines)> rows, HubCardRowKind kind)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Row.Kind == kind)
            {
                return i;
            }
        }

        return -1;
    }

    private static float Measure(Font font, string text, int fontSize)
        => text.Length == 0 ? 0.0f : font.GetStringSize(text, HorizontalAlignment.Left, -1.0f, fontSize).X;

    private void DrawRowLine(Font font, Vector2 position, string text, int fontSize, Color color)
    {
        DrawString(
            font,
            position + new Vector2(1.0f, 1.0f),
            text,
            HorizontalAlignment.Left,
            -1.0f,
            fontSize,
            new Color(0.0f, 0.0f, 0.0f, 0.8f));
        DrawString(font, position, text, HorizontalAlignment.Left, -1.0f, fontSize, color);
    }
}
