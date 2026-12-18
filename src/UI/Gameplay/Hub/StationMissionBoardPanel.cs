using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Gameplay.Hub;

/// <summary>
/// Автономная доска контрактов станционного хаба в PS1-стиле (640×480): до трёх карточек
/// предложений (тип, название, цель, описание, награда, репутация, срок, количество груза),
/// брифинг выбранного контракта, блок активного/принятого к оформлению контракта и строка уведомления.
/// </summary>
/// <remarks>
/// <para>
/// Панель не зависит от полётного <c>MissionPanel</c> и <c>GameClient</c>: все данные приходят
/// через <see cref="Open"/> (предложения из <c>MissionGenerator.GenerateOffers</c>, активный
/// <see cref="MissionState"/>, кредиты, топливо, строка смены). Принять контракт можно только
/// при отсутствии активного и уже выбранного (pending) контракта; панель не отправляет команды,
/// а поднимает <see cref="OfferAccepted"/> с выбранным <see cref="MissionOffer"/> — интегратор
/// сохраняет <see cref="MissionOffer.OfferIndex"/> и отправляет <c>AcceptMissionCommand</c>.
/// </para>
/// <para>
/// Управление: <c>W/S</c> или <c>↑/↓</c> — выбор; <c>Enter/Space</c> — принять выбранный контракт;
/// <c>Esc</c>/<c>L</c>/ПКМ — закрыть; мышь — наведение, одиночный клик по карточке выбирает и
/// принимает контракт; тач — тап по карточке, долгий тап — назад. Пока панель открыта, она перехватывает ввод
/// (<see cref="_Input"/>) и помечает его обработанным.
/// </para>
/// </remarks>
public partial class StationMissionBoardPanel : Control, IUiHandTarget
{
    private const float PanelX = 18f;
    private const float PanelY = 10f;
    private const float PanelW = 604f;
    private const float PanelH = 460f;
    private const float CardInsetX = 14f;
    private const float CardGap = 4f;
    private const float BannerRelTop = 58f;
    private const float BannerHeight = 58f;
    private const float ActiveCardsRelTop = 120f;
    private const float PassiveCardsRelTop = 58f;
    private const float ActiveCardHeight = 66f;
    private const float PassiveCardHeight = 74f;
    private const float BriefGap = 6f;
    private const float BriefBottomInset = 42f;
    private const int MaxVisibleOffers = MissionGenerator.OfferCount;
    private const int TitleFont = 15;
    private const int InfoFont = 11;
    private const int CardTitleFont = 12;
    private const int CardSmallFont = 10;
    private const int BriefFont = 11;
    private const int SmallFont = 10;

    private readonly List<MissionOffer> _offers = new(MaxVisibleOffers);
    private readonly Rect2[] _cardRects = new Rect2[MaxVisibleOffers];
    private MissionState? _activeMission;
    private MissionOffer? _pendingOffer;
    private MissionOffer? _previousOffer;
    private StarSystemModel? _model;
    private Dictionary<int, int>? _tradeCargo;
    private bool _isOpen;
    private int _selectedIndex;
    private double _credits;
    private double _fuel;
    private double _maxFuel = ShipPhysicsProfile.Default.FuelMass;
    private double _simTime;
    private string _runInfo = string.Empty;
    private string _stationName = string.Empty;
    private string _notice = string.Empty;
    private bool _noticeWarning;
    private ulong _openedFrame;
    private readonly PointerGestureTracker _touch = new();
    private readonly HoldTracker _abandonHold = new();
    private float _abandonProgress;

    /// <summary>Игрок принял выбранный контракт (аргумент — предложение с абсолютным <c>OfferIndex</c>).</summary>
    public event Action<MissionOffer>? OfferAccepted;

    /// <summary>Игрок удержал кнопку расторжения активного контракта (хост шлёт <c>AbandonMissionCommand</c>).</summary>
    public event Action? AbandonRequested;

    /// <summary>Доска закрыта (<c>Esc</c>/<c>L</c>, кликом-хостом или <see cref="Close"/>).</summary>
    public event Action? Closed;

    /// <summary>Разрешено ли расторжение активного контракта (включает хост в доке при активном контракте).</summary>
    public bool AbandonEnabled { get; set; }

    /// <summary>Прогресс удержания расторжения 0..1 (для полоски).</summary>
    public float AbandonHoldProgress => _abandonProgress;

    /// <summary>Открыта ли доска в данный момент.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Индекс выбранной карточки (0..2) среди видимых предложений.</summary>
    public int SelectedIndex => _selectedIndex;

    /// <summary>Число видимых предложений (0..3).</summary>
    public int VisibleOfferCount => Math.Min(_offers.Count, MaxVisibleOffers);

    /// <summary>Выбранное предложение или <see langword="null"/>, если доска пуста/закрыта.</summary>
    public MissionOffer? SelectedOffer
    {
        get
        {
            int count = VisibleOfferCount;
            return count > 0 ? _offers[Math.Clamp(_selectedIndex, 0, count - 1)] : null;
        }
    }

    /// <summary>Активный контракт, переданный в <see cref="Open"/> (или <see langword="null"/>).</summary>
    public MissionState? ActiveMission => _activeMission;

    /// <summary>Контракт, принятый в этой сессии доски и ожидающий подтверждения интегратором.</summary>
    public MissionOffer? PendingOffer => _pendingOffer;

    /// <summary>Последний контракт, по которому сработало <see cref="OfferAccepted"/> (для отладки/подсказок).</summary>
    public MissionOffer? LastAcceptedOffer => _previousOffer;

    /// <summary>Кредиты игрока (для строки информации).</summary>
    public double Credits => _credits;

    /// <summary>Топливо игрока (для строки информации).</summary>
    public double Fuel => _fuel;

    /// <summary>Максимум топлива (для строки информации).</summary>
    public double MaxFuel => _maxFuel;

    /// <summary>Строка смены/квоты/таймера, переданная интегратором.</summary>
    public string RunInfo => _runInfo;

    /// <summary>Название станции для заголовка.</summary>
    public string StationName => _stationName;

    /// <summary>Текущая строка уведомления/отказа под карточками.</summary>
    public string Notice => _notice;

    /// <summary>
    /// Можно ли принять контракт сейчас: доска открыта, есть предложения, нет активного
    /// и ещё не подтверждённого (pending) контракта.
    /// </summary>
    public bool CanAccept => _isOpen && VisibleOfferCount > 0 && _activeMission is null && _pendingOffer is null;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = _isOpen;
        SetProcess(true);
    }

    /// <summary>
    /// Открывает (или перерисовывает) доску контрактов. Сбрасывает pending-контракт и выбор на слот 0.
    /// </summary>
    /// <param name="offers">Предложения с текущей доски; <see langword="null"/>/пустой список — «Доска пуста». Берутся первые 3.</param>
    /// <param name="activeMission">Активный контракт игрока или <see langword="null"/>.</param>
    /// <param name="credits">Кредиты игрока.</param>
    /// <param name="fuel">Текущее топливо.</param>
    /// <param name="runInfo">Строка смены, например «СМЕНА 2 · КВОТА 0 / 2500 кр · ОСТАЛОСЬ 14:31».</param>
    /// <param name="stationName">Название станции для заголовка.</param>
    /// <param name="notice">Необязательное стартовое уведомление (например, текст отказа ядра).</param>
    /// <param name="model">Необязательная модель системы: по ней определяется тип целевой планеты на карточках.</param>
    /// <param name="simTime">Модельное время для остатка срока активного контракта (секунды).</param>
    /// <param name="maxFuel">Максимум топлива; по умолчанию <see cref="ShipPhysicsProfile.Default"/>.</param>
    /// <param name="tradeCargo">Необязательный трюм (id товара → количество) для строки «в трюме N» у «Снабжения».</param>
    public void Open(
        IReadOnlyList<MissionOffer>? offers,
        MissionState? activeMission = null,
        double credits = 0.0,
        double fuel = 0.0,
        string? runInfo = null,
        string? stationName = null,
        string? notice = null,
        StarSystemModel? model = null,
        double simTime = 0.0,
        double? maxFuel = null,
        IReadOnlyDictionary<int, int>? tradeCargo = null)
    {
        _offers.Clear();
        if (offers is not null)
        {
            for (int i = 0; i < offers.Count && _offers.Count < MaxVisibleOffers; i++)
            {
                if (offers[i] is not null)
                {
                    _offers.Add(offers[i]);
                }
            }
        }

        _activeMission = activeMission;
        _pendingOffer = null;
        _model = model;
        _simTime = simTime;
        _credits = credits;
        _fuel = fuel;
        _maxFuel = maxFuel ?? ShipPhysicsProfile.Default.FuelMass;
        _runInfo = runInfo ?? string.Empty;
        _stationName = stationName ?? string.Empty;
        _notice = notice ?? string.Empty;
        _noticeWarning = false;
        _tradeCargo = tradeCargo is null ? null : new Dictionary<int, int>(tradeCargo);
        _selectedIndex = 0;
        _touch.Reset();
        _isOpen = true;
        Achievements.Apply(svc => svc.RecordContractBoardViewed(1, Achievements.LastGameSecond));
        _openedFrame = Engine.GetProcessFrames();
        Visible = true;
        QueueRedraw();
    }

    /// <summary>
    /// Закрывает доску: скрывает панель, освобождает данные и вызывает <see cref="Closed"/>.
    /// Повторный вызов — безопасный no-op.
    /// </summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        Visible = false;
        _offers.Clear();
        _activeMission = null;
        _pendingOffer = null;
        _model = null;
        _tradeCargo = null;
        _notice = string.Empty;
        _noticeWarning = false;
        _selectedIndex = 0;
        _touch.Reset();
        _abandonHold.Reset();
        _abandonProgress = 0f;
        AbandonEnabled = false;
        QueueRedraw();
        Closed?.Invoke();
    }

    /// <summary>Устанавливает строку уведомления под карточками (например, отказ ядра или подтверждение).</summary>
    /// <param name="text">Текст; <see langword="null"/> очищает строку.</param>
    /// <param name="warning">Окрасить как предупреждение (жёлтый) вместо информационного (голубой).</param>
    public void SetNotice(string? text, bool warning = false)
    {
        _notice = text ?? string.Empty;
        _noticeWarning = warning;
        if (_isOpen)
        {
            QueueRedraw();
        }
    }

    /// <summary>Выбирает карточку по индексу (с зажимом по числу видимых предложений).</summary>
    /// <param name="index">Индекс слота 0..2.</param>
    public void Select(int index)
    {
        int count = VisibleOfferCount;
        if (count <= 0)
        {
            return;
        }

        int clamped = Math.Clamp(index, 0, count - 1);
        if (clamped != _selectedIndex)
        {
            _selectedIndex = clamped;
            QueueRedraw();
        }
    }

    /// <summary>Переводит выбор на следующую карточку (по кругу).</summary>
    public void SelectNext()
    {
        int count = VisibleOfferCount;
        if (count <= 0)
        {
            return;
        }

        _selectedIndex = (_selectedIndex + 1) % count;
        QueueRedraw();
    }

    /// <summary>Переводит выбор на предыдущую карточку (по кругу).</summary>
    public void SelectPrevious()
    {
        int count = VisibleOfferCount;
        if (count <= 0)
        {
            return;
        }

        _selectedIndex = (_selectedIndex - 1 + count) % count;
        QueueRedraw();
    }

    /// <summary>
    /// Принимает выбранный контракт: поднимает <see cref="OfferAccepted"/> и запоминает pending-контракт.
    /// При активном/уже принятом контракте или пустой доске возвращает <see langword="false"/>
    /// и пишет причину в <see cref="Notice"/>.
    /// </summary>
    /// <returns><see langword="true"/>, если контракт принят и событие <see cref="OfferAccepted"/> отправлено.</returns>
    public bool Confirm()
    {
        if (!_isOpen)
        {
            return false;
        }

        int count = VisibleOfferCount;
        if (count <= 0)
        {
            SetNotice("Доска пуста: принимать нечего.", warning: true);
            return false;
        }

        if (_activeMission is not null)
        {
            SetNotice("Контракт уже активен — сначала сдайте или расторгните текущий.", warning: true);
            return false;
        }

        if (_pendingOffer is not null)
        {
            SetNotice("Контракт уже выбран. Закройте доску и следуйте к кораблю.", warning: true);
            return false;
        }

        MissionOffer offer = _offers[Math.Clamp(_selectedIndex, 0, count - 1)];
        _pendingOffer = offer;
        _previousOffer = offer;
        _notice = string.Empty;
        _noticeWarning = false;
        QueueRedraw();
        OfferAccepted?.Invoke(offer);
        return true;
    }

    /// <summary>Обрабатывает клавишу, как если бы её нажал игрок (для хоста и синтетических тестов).</summary>
    /// <param name="key">Клавиша Godot (W/S/↑/↓, Enter/KP Enter/Space, Esc/L).</param>
    public void HandleKey(Key key)
    {
        if (!_isOpen)
        {
            return;
        }

        switch (key)
        {
            case Key.Escape:
            case Key.L:
                Close();
                return;

            case Key.Up:
            case Key.W:
                SelectPrevious();
                return;

            case Key.Down:
            case Key.S:
                SelectNext();
                return;

            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                Confirm();
                return;
        }
    }

    /// <summary>Обрабатывает каноническое действие роутера (клавиатура и геймпад).</summary>
    public void HandleAction(InputAction action)
    {
        if (!_isOpen)
        {
            return;
        }

        switch (action)
        {
            case InputAction.UiBack:
            case InputAction.UiPause:
                Close();
                return;
            case InputAction.UiUp:
                SelectPrevious();
                return;
            case InputAction.UiDown:
                SelectNext();
                return;
            case InputAction.UiConfirm:
            case InputAction.UiInteract:
                Confirm();
                return;
            case InputAction.MissionAbandon:
                if (CanAbandon())
                {
                    RequestAbandon();
                }

                return;
        }
    }

    private bool CanAbandon() => _isOpen && AbandonEnabled && _activeMission is not null;

    private void RequestAbandon()
    {
        _activeMission = null;
        _pendingOffer = null;
        AbandonEnabled = false;
        _abandonHold.Reset();
        _abandonProgress = 0f;
        _notice = "Контракт расторгнут (репутация −3).";
        _noticeWarning = true;
        QueueRedraw();
        AbandonRequested?.Invoke();
    }

    private void HandleActions(double delta)
    {
        if (!_isOpen)
        {
            return;
        }

        if (Controls.PressedOnce(InputAction.UiBack))
        {
            Close();
            return;
        }

        if (Controls.RepeatPressed(InputAction.UiDown))
        {
            SelectNext();
        }
        else if (Controls.RepeatPressed(InputAction.UiUp))
        {
            SelectPrevious();
        }
        else if (Controls.PressedOnce(InputAction.UiConfirm) || Controls.PressedOnce(InputAction.UiInteract))
        {
            Confirm();
        }

        bool canAbandon = CanAbandon();
        bool abandonPressed = canAbandon && Controls.IsPressed(InputAction.MissionAbandon);
        if (Controls.Settings.HoldToConfirm)
        {
            if (_abandonHold.Advance(delta, abandonPressed, InputTuning.HoldSeconds))
            {
                RequestAbandon();
                return;
            }

            _abandonProgress = (float)_abandonHold.Progress01(InputTuning.HoldSeconds);
        }
        else
        {
            _abandonHold.Reset();
            _abandonProgress = 0f;
            if (canAbandon && Controls.PressedOnce(InputAction.MissionAbandon))
            {
                RequestAbandon();
                return;
            }
        }

        if (_abandonProgress > 0f)
        {
            QueueRedraw();
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_isOpen)
        {
            _touch.Reset();
            return;
        }

        HandleActions(delta);
        if (!_isOpen)
        {
            return;
        }

        if (_touch.Poll(PointerGestureTracker.NowMs) is { Kind: PointerGestureKind.LongPress })
        {
            Close();
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_isOpen)
        {
            return;
        }

        // Клавиша/клик, которыми открыли доску (тот же кадр), не должны сразу выбрать или принять контракт.
        if (Engine.GetProcessFrames() == _openedFrame)
        {
            ConsumeInput();
            return;
        }

        if (@event is InputEventScreenTouch or InputEventScreenDrag)
        {
            Vector2 local = PointerGestureTracker.ToLocal(this, GetTouchPosition(@event));
            PointerGestureEvent? gesture = _touch.ProcessTouch(@event, local, PointerGestureTracker.NowMs);
            if (gesture is { } value)
            {
                if (value.Kind == PointerGestureKind.Tap)
                {
                    HandleClick(new Vector2(value.X, value.Y));
                }
                else if (value.Kind == PointerGestureKind.LongPress)
                {
                    Close();
                }
            }

            ConsumeInput();
            return;
        }

        if (PointerGestureTracker.IsEmulatedMouse(@event))
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            int hovered = HitTestCard(PointerGestureTracker.ToLocal(this, motion.Position));
            if (hovered >= 0 && hovered != _selectedIndex)
            {
                _selectedIndex = hovered;
                QueueRedraw();
            }

            ConsumeInput();
            return;
        }

        if (@event is InputEventMouseButton { Pressed: true } button)
        {
            if (button.ButtonIndex == MouseButton.Left)
            {
                HandleClick(PointerGestureTracker.ToLocal(this, button.Position));
                ConsumeInput();
                return;
            }

            if (button.ButtonIndex == MouseButton.Right)
            {
                Close();
                ConsumeInput();
                return;
            }
        }

        // Клавиатура и геймпад обрабатываются действиями роутера в _Process.
        if (@event is InputEventKey or InputEventJoypadButton or InputEventJoypadMotion)
        {
            ConsumeInput();
        }
    }

    private static Vector2 GetTouchPosition(InputEvent @event) => @event switch
    {
        InputEventScreenTouch touch => touch.Position,
        InputEventScreenDrag drag => drag.Position,
        _ => Vector2.Zero,
    };

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_isOpen)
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

        DrawRect(new Rect2(Vector2.Zero, size), StationHubUiTheme.Backdrop);
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        DrawRect(panel, StationHubUiTheme.PanelBg);
        DrawRect(panel, StationHubUiTheme.Green, false, 2f);
        DrawRect(panel, StationHubUiTheme.WithAlpha(StationHubUiTheme.Cyan, 0.55f), false, 1f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(3f, 3f), panel.Size - new Vector2(6f, 6f)),
            StationHubUiTheme.DimBorder,
            false,
            1f);

        float x = panel.Position.X;
        float y = panel.Position.Y;
        float w = panel.Size.X;

        string station = string.IsNullOrWhiteSpace(_stationName) ? "—" : _stationName;
        string title = StationHubUiTheme.FitSingleLine(
            font,
            $"ДОСКА КОНТРАКТОВ · СТАНЦИЯ «{station}»",
            w - 30f,
            TitleFont);
        DrawString(font, new Vector2(x + 16f, y + 26f), title, HorizontalAlignment.Left, -1f, TitleFont, StationHubUiTheme.Green);

        string info = BuildInfoLine();
        DrawString(
            font,
            new Vector2(x + 16f, y + 44f),
            StationHubUiTheme.FitSingleLine(font, info, w - 30f, InfoFont),
            HorizontalAlignment.Left,
            -1f,
            InfoFont,
            StationHubUiTheme.Cyan);
        DrawLine(new Vector2(x + 12f, y + 52f), new Vector2(x + w - 12f, y + 52f), StationHubUiTheme.DimBorder, 1f);

        bool hasBanner = false;
        if (_activeMission is not null)
        {
            DrawActiveBanner(font, _activeMission, x, y, w);
            hasBanner = true;
        }
        else if (_pendingOffer is not null)
        {
            DrawPendingBanner(font, _pendingOffer, x, y, w);
            hasBanner = true;
        }

        float cardsTop = y + (hasBanner ? ActiveCardsRelTop : PassiveCardsRelTop);
        float cardHeight = hasBanner ? ActiveCardHeight : PassiveCardHeight;
        DrawOffers(font, x, y, w, cardsTop, cardHeight);

        int visibleCards = Math.Max(1, VisibleOfferCount);
        float cardsHeight = (cardHeight * visibleCards) + (CardGap * (visibleCards - 1));
        float briefTop = cardsTop + cardsHeight + BriefGap;
        float briefBottom = y + PanelH - BriefBottomInset;
        DrawBrief(font, x, briefTop, w, briefBottom);
        DrawNotice(font, x, y, w, PanelH);
        DrawFooter(font, x, y, w, PanelH);
    }

    private string BuildInfoLine()
    {
        string info = string.Empty;
        if (!string.IsNullOrWhiteSpace(_runInfo))
        {
            info = _runInfo.Trim() + " · ";
        }

        return info
            + $"КРЕДИТЫ {StationHubUiTheme.Integer(_credits)} кр"
            + $" · ТОПЛИВО {StationHubUiTheme.Decimal1(_fuel)} / {StationHubUiTheme.Decimal1(_maxFuel)}";
    }

    private void DrawActiveBanner(Font font, MissionState mission, float x, float y, float w)
    {
        var box = new Rect2(x + CardInsetX, y + BannerRelTop, w - (CardInsetX * 2f), BannerHeight);
        DrawRect(box, StationHubUiTheme.ActiveBg);
        DrawRect(box, StationHubUiTheme.Yellow, false, 1f);
        DrawRect(new Rect2(box.Position.X, box.Position.Y, 3f, box.Size.Y), StationHubUiTheme.Yellow);

        MissionOffer offer = mission.Offer;
        double deadlineRemaining = Math.Max(0.0, mission.DeadlineSimTime - _simTime);
        string rarePrefix = RareContractWrappers.IsRare(offer) ? RareContractWrappers.ShortBadge + " · " : string.Empty;
        string line1 = $"АКТИВЕН · {rarePrefix}{StationHubUiTheme.TypeTitle(offer.Type)} · {StationHubUiTheme.OfferShortTitle(offer)}";
        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + 16f),
            StationHubUiTheme.FitSingleLine(font, line1, box.Size.X - 96f, CardTitleFont),
            HorizontalAlignment.Left,
            -1f,
            CardTitleFont,
            StationHubUiTheme.Green);
        DrawString(
            font,
            new Vector2(box.Position.X + box.Size.X - 96f, box.Position.Y + 16f),
            $"Срок {StationHubUiTheme.Time(deadlineRemaining)}",
            HorizontalAlignment.Right,
            86f,
            CardSmallFont,
            QuickWinUi.DeadlineColor(deadlineRemaining, offer.DeadlineSeconds));

        string line2 = mission.Status == MissionStatus.ReadyToReport
            ? $"Статус: готово к сдаче · Цель: {offer.TargetPlanetName}"
            : $"Статус: {StationHubUiTheme.StatusLabel(mission.Status)} · Цель: {offer.TargetPlanetName}"
                + $" · осталось {StationHubUiTheme.DeadlineSpan(deadlineRemaining)} · {offer.RewardCredits} кр";
        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + 31f),
            StationHubUiTheme.FitSingleLine(font, line2, box.Size.X - 20f, CardSmallFont),
            HorizontalAlignment.Left,
            -1f,
            CardSmallFont,
            StationHubUiTheme.TextMain);
        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + 46f),
            Controls.Format("Новые контракты — после закрытия текущего · {back} — закрыть"),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            StationHubUiTheme.Yellow);
    }

    private void DrawPendingBanner(Font font, MissionOffer offer, float x, float y, float w)
    {
        var box = new Rect2(x + CardInsetX, y + BannerRelTop, w - (CardInsetX * 2f), BannerHeight);
        DrawRect(box, StationHubUiTheme.AcceptedBg);
        DrawRect(box, StationHubUiTheme.Green, false, 1f);
        DrawRect(new Rect2(box.Position.X, box.Position.Y, 3f, box.Size.Y), StationHubUiTheme.Green);

        string rarePrefix = RareContractWrappers.IsRare(offer) ? RareContractWrappers.ShortBadge + " · " : string.Empty;
        string line1 = $"ПРИНЯТО К ОФОРМЛЕНИЮ · {rarePrefix}{StationHubUiTheme.TypeTitle(offer.Type)} · {StationHubUiTheme.OfferShortTitle(offer)}";
        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + 16f),
            StationHubUiTheme.FitSingleLine(font, line1, box.Size.X - 86f, CardTitleFont),
            HorizontalAlignment.Left,
            -1f,
            CardTitleFont,
            StationHubUiTheme.Green);
        DrawString(
            font,
            new Vector2(box.Position.X + box.Size.X - 78f, box.Position.Y + 16f),
            $"№ {offer.OfferIndex}",
            HorizontalAlignment.Right,
            68f,
            CardSmallFont,
            StationHubUiTheme.Cyan);

        string line2 =
            $"Цель: {offer.TargetPlanetName} · Награда: {offer.RewardCredits} кр · Реп. +{offer.RewardReputation}";
        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + 31f),
            StationHubUiTheme.FitSingleLine(font, line2, box.Size.X - 20f, CardSmallFont),
            HorizontalAlignment.Left,
            -1f,
            CardSmallFont,
            StationHubUiTheme.TextMain);
        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + 46f),
            Controls.Format("Контракт выбран. Закройте доску ({back}) и следуйте к кораблю."),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            StationHubUiTheme.Yellow);
    }

    private void DrawOffers(Font font, float x, float y, float w, float cardsTop, float cardHeight)
    {
        for (int i = 0; i < MaxVisibleOffers; i++)
        {
            _cardRects[i] = default;
        }

        float left = x + CardInsetX;
        float cardWidth = w - (CardInsetX * 2f);
        int count = VisibleOfferCount;
        if (count == 0)
        {
            var emptyRect = new Rect2(left, cardsTop, cardWidth, 64f);
            DrawRect(emptyRect, StationHubUiTheme.CardBg);
            DrawRect(emptyRect, StationHubUiTheme.DimBorder, false, 1f);
            DrawString(
                font,
                new Vector2(emptyRect.Position.X + 12f, emptyRect.Position.Y + 26f),
                "Доска пуста: новых контрактов нет.",
                HorizontalAlignment.Left,
                -1f,
                CardTitleFont,
                StationHubUiTheme.TextDim);
            DrawString(
                font,
                new Vector2(emptyRect.Position.X + 12f, emptyRect.Position.Y + 45f),
                "Загляните позже или начните новую смену.",
                HorizontalAlignment.Left,
                -1f,
                CardSmallFont,
                StationHubUiTheme.TextDim);
            return;
        }

        int selected = Math.Clamp(_selectedIndex, 0, count - 1);
        bool active = _activeMission is not null || _pendingOffer is not null;
        for (int i = 0; i < count; i++)
        {
            MissionOffer offer = _offers[i];
            float top = cardsTop + (i * (cardHeight + CardGap));
            bool isSelected = i == selected;
            var rect = new Rect2(left, top, cardWidth, cardHeight);
            _cardRects[i] = rect;
            DrawRect(rect, isSelected ? StationHubUiTheme.Highlight : StationHubUiTheme.CardBg);
            DrawRect(
                rect,
                isSelected ? StationHubUiTheme.Green : StationHubUiTheme.DimBorder,
                false,
                isSelected ? 1.5f : 1f);
            if (isSelected)
            {
                DrawRect(new Rect2(rect.Position.X, rect.Position.Y, 3f, rect.Size.Y), StationHubUiTheme.Green);
            }

            float baseline1 = top + (cardHeight >= 70f ? 17f : 15f);
            float baseline2 = baseline1 + (cardHeight >= 70f ? 15f : 14f);
            float baseline3 = baseline2 + (cardHeight >= 70f ? 15f : 13f);
            float baseline4 = baseline3 + (cardHeight >= 70f ? 15f : 13f);
            RareContractKind rareKind = RareContractWrappers.Classify(offer);
            bool isRare = rareKind != RareContractKind.None;
            Color titleColor = isSelected
                ? StationHubUiTheme.Green
                : isRare ? StationHubUiTheme.Yellow : StationHubUiTheme.TextMain;
            Color detailColor = isSelected ? StationHubUiTheme.TextMain : StationHubUiTheme.TextDim;

            string marker = isSelected ? "▸" : " ";
            string titleLeft = isRare
                ? $"{marker} {RareContractWrappers.ShortBadge} · {StationHubUiTheme.TypeTitle(offer.Type)} · {StationHubUiTheme.OfferShortTitle(offer)}"
                : $"{marker} {StationHubUiTheme.TypeTitle(offer.Type)} · {StationHubUiTheme.OfferShortTitle(offer)}";
            DrawString(
                font,
                new Vector2(rect.Position.X + 9f, baseline1),
                StationHubUiTheme.FitSingleLine(font, titleLeft, cardWidth - 132f, CardTitleFont),
                HorizontalAlignment.Left,
                -1f,
                CardTitleFont,
                titleColor);
            DrawString(
                font,
                new Vector2(rect.Position.X + cardWidth - 122f, baseline1),
                $"{offer.RewardCredits} кр",
                HorizontalAlignment.Right,
                112f,
                CardTitleFont,
                isSelected ? StationHubUiTheme.Green : StationHubUiTheme.Cyan);

            string targetLine = $"Цель: {offer.TargetPlanetName} ({PlanetPhraseFor(offer.TargetBodyIndex)})";
            DrawString(
                font,
                new Vector2(rect.Position.X + 9f, baseline2),
                StationHubUiTheme.FitSingleLine(font, targetLine, cardWidth - 128f, CardSmallFont),
                HorizontalAlignment.Left,
                -1f,
                CardSmallFont,
                detailColor);
            DrawString(
                font,
                new Vector2(rect.Position.X + cardWidth - 122f, baseline2),
                $"Реп. +{offer.RewardReputation}",
                HorizontalAlignment.Right,
                112f,
                CardSmallFont,
                isSelected ? StationHubUiTheme.Cyan : StationHubUiTheme.TextDim);

            DrawString(
                font,
                new Vector2(rect.Position.X + 9f, baseline3),
                StationHubUiTheme.FitSingleLine(font, BuildOfferObligation(offer), cardWidth - 20f, CardSmallFont),
                HorizontalAlignment.Left,
                -1f,
                CardSmallFont,
                isSelected ? StationHubUiTheme.TextMain : StationHubUiTheme.TextDim);

            DrawString(
                font,
                new Vector2(rect.Position.X + 9f, baseline4),
                StationHubUiTheme.FitSingleLine(font, offer.Summary, cardWidth - 20f, CardSmallFont),
                HorizontalAlignment.Left,
                -1f,
                CardSmallFont,
                active && !isSelected ? StationHubUiTheme.WithAlpha(StationHubUiTheme.TextDim, 0.75f) : StationHubUiTheme.TextDim);
        }
    }

    private string BuildOfferObligation(MissionOffer offer)
    {
        string commodity = StationHubUiTheme.CommodityName(offer.CommodityId);
        return offer.Type switch
        {
            MissionType.Delivery =>
                $"Доставить: {offer.Quantity} ед. «{commodity}» · {StationHubUiTheme.DeadlineLabel(offer.DeadlineSeconds)}",
            MissionType.Survey =>
                $"Сканирование: {StationHubUiTheme.Decimal1(offer.HoldSeconds)} с у планеты · {StationHubUiTheme.DeadlineLabel(offer.DeadlineSeconds)}",
            MissionType.Supply =>
                $"Купить: {offer.Quantity} ед. «{commodity}» · в трюме {CargoCountFor(offer.CommodityId)} · {StationHubUiTheme.DeadlineLabel(offer.DeadlineSeconds)}",
            _ => offer.Title,
        };
    }

    private int CargoCountFor(int commodityId)
    {
        if (_tradeCargo is null)
        {
            return 0;
        }

        return _tradeCargo.TryGetValue(commodityId, out int count) ? count : 0;
    }

    private void DrawBrief(Font font, float x, float briefTop, float w, float briefBottom)
    {
        var box = new Rect2(x + CardInsetX, briefTop, w - (CardInsetX * 2f), Math.Max(24f, briefBottom - briefTop));
        DrawRect(box, StationHubUiTheme.InsetBg);
        DrawRect(box, StationHubUiTheme.DimBorder, false, 1f);

        MissionOffer? offer = SelectedOffer;
        if (offer is null)
        {
            DrawString(
                font,
                new Vector2(box.Position.X + 10f, box.Position.Y + 18f),
                "Брифингов нет: доска пуста.",
                HorizontalAlignment.Left,
                -1f,
                BriefFont,
                StationHubUiTheme.TextDim);
            return;
        }

        bool briefRare = RareContractWrappers.IsRare(offer);
        string briefTitle = briefRare
            ? $"БРИФИНГ · {RareContractWrappers.ShortBadge} · {StationHubUiTheme.OfferShortTitle(offer)}"
            : $"БРИФИНГ · {offer.Title}";
        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + 15f),
            StationHubUiTheme.FitSingleLine(font, briefTitle, box.Size.X - 20f, CardSmallFont),
            HorizontalAlignment.Left,
            -1f,
            CardSmallFont,
            briefRare ? StationHubUiTheme.Yellow : StationHubUiTheme.Cyan);

        // DrawMultilineString трактует Y как базовую линию первой строки: 32 даёт зазор под заголовком брифинга.
        float summaryTop = box.Position.Y + 32f;
        float detailReserve = 24f;
        float available = box.Size.Y - 32f - detailReserve;
        float lineHeight = Math.Max(1f, font.GetHeight(BriefFont));
        int maxLines = Math.Max(1, (int)Math.Floor(available / lineHeight));
        string summary = StationHubUiTheme.FitMultiline(font, offer.Summary, box.Size.X - 24f, BriefFont, maxLines, out _);
        DrawMultilineString(
            font,
            new Vector2(box.Position.X + 10f, summaryTop),
            summary,
            HorizontalAlignment.Left,
            box.Size.X - 20f,
            BriefFont,
            maxLines,
            StationHubUiTheme.TextMain);

        string details =
            $"Награда: {offer.RewardCredits} кр · Репутация: +{offer.RewardReputation} ({StationHubUiTheme.FactionName(offer.Faction)})"
            + $" · {StationHubUiTheme.DeadlineLabel(offer.DeadlineSeconds)} · Заказ №{offer.OfferIndex}";
        DrawString(
            font,
            new Vector2(box.Position.X + 10f, box.Position.Y + box.Size.Y - 7f),
            StationHubUiTheme.FitSingleLine(font, details, box.Size.X - 20f, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            StationHubUiTheme.Cyan);
    }

    private void DrawNotice(Font font, float x, float y, float w, float panelH)
    {
        if (string.IsNullOrWhiteSpace(_notice))
        {
            return;
        }

        string line = StationHubUiTheme.FitSingleLine(font, "▸ " + _notice, w - 30f, SmallFont);
        DrawString(
            font,
            new Vector2(x + 15f, y + panelH - 26f),
            line,
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            _noticeWarning ? StationHubUiTheme.Yellow : StationHubUiTheme.Cyan);
    }

    private void DrawFooter(Font font, float x, float y, float w, float panelH)
    {
        string hints = Controls.HubBoardHint(VisibleOfferCount > 0, CanAbandon());
        DrawString(
            font,
            new Vector2(x + 15f, y + panelH - 10f),
            StationHubUiTheme.FitSingleLine(font, hints, w - 30f, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            StationHubUiTheme.TextDim);

        if (_abandonProgress > 0.001f)
        {
            float barX = x + 15f;
            float barY = y + panelH - 19f;
            float barW = w - 30f;
            const float barH = 4f;
            DrawRect(new Rect2(barX, barY, barW, barH), StationHubUiTheme.ChoiceBg);
            DrawRect(new Rect2(barX, barY, barW * Mathf.Clamp(_abandonProgress, 0f, 1f), barH), StationHubUiTheme.Yellow);
        }
    }

    private string PlanetPhraseFor(int bodyIndex)
    {
        if (_model is not null && bodyIndex >= 0 && bodyIndex < _model.BodyCount)
        {
            return StationHubUiTheme.PlanetTypePhrase(_model.Body(bodyIndex).Planet.Type);
        }

        return "планета";
    }

    private void HandleClick(Vector2 position)
    {
        int hit = HitTestCard(position);
        if (hit < 0)
        {
            return;
        }

        // Одиночный клик/тап по карточке выбирает и сразу предлагает её к оформлению
        // (раньше требовался повторный клик по уже выбранной карточке).
        Select(hit);
        Confirm();
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_isOpen || !Visible)
        {
            return false;
        }

        // Карточка контракта — единственный кликабельный элемент доски; шапка и футер — стрелка.
        return HitTestCard(PointerGestureTracker.ToLocal(this, localPosition)) >= 0;
    }

    private int HitTestCard(Vector2 position)
    {
        int count = VisibleOfferCount;
        for (int i = 0; i < count && i < MaxVisibleOffers; i++)
        {
            if (_cardRects[i].HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

    private static Key ResolveKey(InputEventKey keyEvent)
    {
        Key code = keyEvent.Keycode;
        if (IsHandledKey(code))
        {
            return code;
        }

        Key physical = keyEvent.PhysicalKeycode;
        return IsHandledKey(physical) ? physical : Key.None;
    }

    private static bool IsHandledKey(Key key) => key switch
    {
        Key.Escape or Key.L or Key.Up or Key.Down or Key.W or Key.S => true,
        Key.Enter or Key.KpEnter or Key.Space => true,
        _ => false,
    };

    private void ConsumeInput()
    {
        GetViewport()?.SetInputAsHandled();
    }
}
