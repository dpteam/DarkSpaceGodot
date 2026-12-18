using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Input;
using DarkSpace.Core.Pets;
using DarkSpace.Gameplay.Pets;
using DarkSpace.UI.Gameplay.Hub;
using Godot;

namespace DarkSpace.UI.Gameplay.Pets;

/// <summary>
/// Панель питомника в PS1-стиле (логическая сетка 640×480): список «1 активный + 8 в питомнике»,
/// карточка выбранного питомца (внешность, статы, способность, черты, потребности, эволюция)
/// и действия (сделать активным, следовать/ждать/защищать/возвращаться, атака, особая,
/// кормить, играть).
/// </summary>
/// <remarks>
/// <para>
/// Панель только отображает <see cref="PetNurseryModel"/> и поднимает события-намерения
/// <see cref="ActivateRequested"/> / <see cref="CommandRequested"/>; мир решает и применяет
/// команды через <c>PetCompanionHost</c> + <c>PetRuntime</c>. Внешних ассетов нет: портрет
/// питомца рисуется процедурно по <see cref="PetVisualPlan"/> того же сида, что и 3D-модель.
/// </para>
/// <para>
/// Управление: <c>W/S</c>/<c>↑/↓</c> — выбор питомца; <c>A/D</c>/<c>←/→</c>/<c>Tab</c> — действие;
/// <c>Enter/Space/E</c> — выполнить; <c>V</c> — активировать; <c>F</c> — кормить; <c>G</c> — играть;
/// <c>PgUp/PgDn</c> — прокрутка; <c>Esc</c>/ПКМ — закрыть. Мышь — клик по строке/действию, колесо —
/// выбор. Геймпад — D-pad/стик, плечи (Tab), Confirm — выполнить, Back — закрыть.
/// </para>
/// </remarks>
public partial class PetNurseryPanel : Control
{
    private const float PanelX = 10.0f;
    private const float PanelY = 8.0f;
    private const float PanelW = 620.0f;
    private const float PanelH = 464.0f;
    private const float ListX = 20.0f;
    private const float ListY = 66.0f;
    private const float ListW = 240.0f;
    private const float RowH = 33.0f;
    private const int VisibleRows = 10;
    private const float CardX = 272.0f;
    private const float CardY = 66.0f;
    private const float CardW = 348.0f;
    private const float CardH = 356.0f;
    private const int TitleFont = 13;
    private const int BodyFont = 10;
    private const int SmallFont = 8;

    private static readonly PetCommand[] Actions =
    {
        PetCommand.Follow,
        PetCommand.Stay,
        PetCommand.Defend,
        PetCommand.Return,
        PetCommand.Attack,
        PetCommand.Special,
        PetCommand.Feed,
        PetCommand.Play,
    };

    private static readonly string[] ActionLabels =
    {
        "СЛЕД.",
        "ЖДАТЬ",
        "ЗАЩИТА",
        "ВОЗВР.",
        "АТАКА",
        "ОСОБАЯ",
        "КОРМ",
        "ИГРА",
    };

    private static readonly Rect2 ActivateChip = new(282.0f, 354.0f, 328.0f, 18.0f);

    private PetNurseryModel? _model;
    private PetVisualPlan? _portrait;
    private ulong _portraitSeed;
    private Action? _onClosed;
    private bool _isOpen;
    private int _actionIndex;
    private int _scrollTop;
    private ulong _openedFrame;
    private string _status = string.Empty;

    /// <summary>Панель закрыта (<c>Esc</c>, ПКМ, Back или <see cref="Close"/>).</summary>
    public event Action? Closed;

    /// <summary>Игрок просит сделать питомца активным (сид экземпляра).</summary>
    public event Action<ulong>? ActivateRequested;

    /// <summary>Игрок просит выполнить команду для питомца (сид экземпляра, команда).</summary>
    public event Action<ulong, PetCommand>? CommandRequested;

    /// <summary>Открыта ли панель.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Текущая модель списка (или <see langword="null"/>, если панель закрыта).</summary>
    public PetNurseryModel? Model => _model;

    /// <summary>Сид выбранного питомца (0 — список пуст).</summary>
    public ulong SelectedSeed => _model?.Selected?.InstanceSeed ?? 0UL;

    /// <summary>Выбранное действие (по умолчанию «следовать»).</summary>
    public PetCommand SelectedAction => Actions[_actionIndex];

    /// <summary>Подпись выбранного действия.</summary>
    public string SelectedActionLabel => ActionLabels[_actionIndex];

    /// <summary>Верхняя позиция окна списка.</summary>
    public int ScrollTop => _scrollTop;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
        SetProcess(true);
    }

    /// <summary>Открывает панель по снимку питомника.</summary>
    /// <param name="model">Модель списка питомцев.</param>
    /// <param name="onClosed">Колбэк после <see cref="Closed"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="model"/> равен <see langword="null"/>.</exception>
    public void Open(PetNurseryModel model, Action? onClosed = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        _model = model;
        _onClosed = onClosed;
        _isOpen = true;
        _actionIndex = 0;
        _scrollTop = model.EnsureVisible(0, VisibleRows);
        _openedFrame = Engine.GetProcessFrames();
        _status = string.Empty;
        _portrait = null;
        _portraitSeed = 0UL;
        UpdatePortrait();
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Обновляет модель, сохраняя выбранного питомца и прокрутку, если он ещё в списке.</summary>
    /// <param name="model">Новый снимок питомника.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="model"/> равен <see langword="null"/>.</exception>
    public void Refresh(PetNurseryModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (!_isOpen)
        {
            return;
        }

        ulong seed = SelectedSeed;
        _model = model;
        if (seed != 0UL)
        {
            model.SelectSeed(seed);
        }

        _scrollTop = model.EnsureVisible(_scrollTop, VisibleRows);
        UpdatePortrait();
        QueueRedraw();
    }

    /// <summary>Задаёт строку статуса под карточкой (результат команды/ошибка).</summary>
    /// <param name="message">Текст (пустой — очистить).</param>
    public void SetStatus(string? message)
    {
        _status = message ?? string.Empty;
        QueueRedraw();
    }

    /// <summary>Закрывает панель, поднимая <see cref="Closed"/> и колбэк ровно один раз.</summary>
    public void Close()
    {
        if (!_isOpen)
        {
            return;
        }

        _isOpen = false;
        Visible = false;
        _model = null;
        _portrait = null;
        _portraitSeed = 0UL;
        _status = string.Empty;
        _scrollTop = 0;
        _actionIndex = 0;
        Action? callback = _onClosed;
        _onClosed = null;
        QueueRedraw();
        Closed?.Invoke();
        callback?.Invoke();
    }

    /// <summary>Переводит выбор на следующего питомца (по кругу).</summary>
    public void SelectNext()
    {
        if (_model?.SelectNext() == true)
        {
            AfterSelectionChanged();
        }
    }

    /// <summary>Переводит выбор на предыдущего питомца (по кругу).</summary>
    public void SelectPrevious()
    {
        if (_model?.SelectPrevious() == true)
        {
            AfterSelectionChanged();
        }
    }

    /// <summary>Сдвигает выбор на <paramref name="delta"/> строк (PgUp/PgDn).</summary>
    /// <param name="delta">Сдвиг.</param>
    public void MoveSelection(int delta)
    {
        if (_model?.MoveSelection(delta) == true)
        {
            AfterSelectionChanged();
        }
    }

    /// <summary>Переключает действие по кругу (Tab/плечи/стрелки).</summary>
    /// <param name="step">Шаг (+1 или −1).</param>
    public void CycleAction(int step)
    {
        if (!_isOpen)
        {
            return;
        }

        int count = Actions.Length;
        _actionIndex = ((_actionIndex + (step % count)) + count) % count;
        QueueRedraw();
    }

    /// <summary>Выбирает действие по индексу 0…7; некорректный индекс игнорируется.</summary>
    /// <param name="index">Индекс действия.</param>
    public void SelectAction(int index)
    {
        if (!_isOpen || index < 0 || index >= Actions.Length)
        {
            return;
        }

        _actionIndex = index;
        QueueRedraw();
    }

    /// <summary>Поднимает намерение «сделать выбранного питомца активным».</summary>
    public void RequestActivate()
    {
        ulong seed = SelectedSeed;
        if (_isOpen && seed != 0UL)
        {
            ActivateRequested?.Invoke(seed);
        }
    }

    /// <summary>Поднимает намерение выполнить выбранное действие для выбранного питомца.</summary>
    public void RequestSelectedAction()
    {
        ulong seed = SelectedSeed;
        if (_isOpen && seed != 0UL)
        {
            CommandRequested?.Invoke(seed, Actions[_actionIndex]);
        }
    }

    /// <summary>Обрабатывает клавишу, как если бы её нажал игрок.</summary>
    /// <param name="key">Клавиша Godot.</param>
    public void HandleKey(Key key)
    {
        if (!_isOpen)
        {
            return;
        }

        switch (key)
        {
            case Key.Escape:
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
            case Key.Left:
            case Key.A:
                CycleAction(-1);
                return;
            case Key.Right:
            case Key.D:
            case Key.Tab:
                CycleAction(1);
                return;
            case Key.Q:
                CycleAction(-1);
                return;
            case Key.Pageup:
                MoveSelection(-VisibleRows);
                return;
            case Key.Pagedown:
                MoveSelection(VisibleRows);
                return;
            case Key.V:
                RequestActivate();
                return;
            case Key.F:
                SelectAction(6);
                RequestSelectedAction();
                return;
            case Key.G:
                SelectAction(7);
                RequestSelectedAction();
                return;
            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
            case Key.E:
                RequestSelectedAction();
                return;
        }
    }

    /// <summary>Обрабатывает каноническое действие ввода (клавиатура/геймпад).</summary>
    /// <param name="action">Действие ввода.</param>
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
            case InputAction.UiLeft:
                CycleAction(-1);
                return;
            case InputAction.UiRight:
                CycleAction(1);
                return;
            case InputAction.UiTabPrev:
                CycleAction(-1);
                return;
            case InputAction.UiTabNext:
                CycleAction(1);
                return;
            case InputAction.UiPageUp:
                MoveSelection(-VisibleRows);
                return;
            case InputAction.UiPageDown:
                MoveSelection(VisibleRows);
                return;
            case InputAction.UiConfirm:
            case InputAction.UiInteract:
                RequestSelectedAction();
                return;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_isOpen)
        {
            return;
        }

        if (DarkSpace.UI.Input.Controls.RepeatPressed(InputAction.UiDown))
        {
            SelectNext();
        }
        else if (DarkSpace.UI.Input.Controls.RepeatPressed(InputAction.UiUp))
        {
            SelectPrevious();
        }
        else if (DarkSpace.UI.Input.Controls.RepeatPressed(InputAction.UiRight))
        {
            CycleAction(1);
        }
        else if (DarkSpace.UI.Input.Controls.RepeatPressed(InputAction.UiLeft))
        {
            CycleAction(-1);
        }
        else if (DarkSpace.UI.Input.Controls.PressedOnce(InputAction.UiTabNext))
        {
            CycleAction(1);
        }
        else if (DarkSpace.UI.Input.Controls.PressedOnce(InputAction.UiTabPrev))
        {
            CycleAction(-1);
        }
        else if (DarkSpace.UI.Input.Controls.PressedOnce(InputAction.UiPageDown))
        {
            MoveSelection(VisibleRows);
        }
        else if (DarkSpace.UI.Input.Controls.PressedOnce(InputAction.UiPageUp))
        {
            MoveSelection(-VisibleRows);
        }
        else if (DarkSpace.UI.Input.Controls.PressedOnce(InputAction.UiConfirm)
            || DarkSpace.UI.Input.Controls.PressedOnce(InputAction.UiInteract))
        {
            RequestSelectedAction();
        }
        else if (DarkSpace.UI.Input.Controls.PressedOnce(InputAction.UiBack)
            || DarkSpace.UI.Input.Controls.PressedOnce(InputAction.UiPause))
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

        if (Engine.GetProcessFrames() == _openedFrame)
        {
            ConsumeInput();
            return;
        }

        if (@event is InputEventScreenTouch touch)
        {
            if (touch.Pressed)
            {
                HandleClick(ToDesign(touch.Position));
            }

            ConsumeInput();
            return;
        }

        if (@event is InputEventScreenDrag)
        {
            ConsumeInput();
            return;
        }

        if (@event is InputEventMouseMotion)
        {
            ConsumeInput();
            return;
        }

        if (@event is InputEventMouseButton { Pressed: true } button)
        {
            switch (button.ButtonIndex)
            {
                case MouseButton.Left:
                    HandleClick(ToDesign(button.Position));
                    ConsumeInput();
                    return;
                case MouseButton.Right:
                    Close();
                    ConsumeInput();
                    return;
                case MouseButton.WheelUp:
                    SelectPrevious();
                    ConsumeInput();
                    return;
                case MouseButton.WheelDown:
                    SelectNext();
                    ConsumeInput();
                    return;
            }
        }

        if (@event is InputEventKey { Pressed: true, Echo: false } keyEvent)
        {
            Key code = keyEvent.Keycode != Key.None ? keyEvent.Keycode : keyEvent.PhysicalKeycode;
            HandleKey(code);
            ConsumeInput();
            return;
        }

        if (@event is InputEventJoypadButton or InputEventJoypadMotion)
        {
            ConsumeInput();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_isOpen || _model is null)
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

        DrawRect(new Rect2(Vector2.Zero, new Vector2(640.0f, 480.0f)), StationHubUiTheme.Backdrop);
        var panel = new Rect2(PanelX, PanelY, PanelW, PanelH);
        DrawRect(panel, StationHubUiTheme.PanelBg);
        DrawRect(panel, StationHubUiTheme.Cyan, false, 2.0f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(3.0f, 3.0f), panel.Size - new Vector2(6.0f, 6.0f)),
            StationHubUiTheme.WithAlpha(StationHubUiTheme.Green, 0.35f),
            false,
            1.0f);
        DrawRect(
            new Rect2(panel.Position + new Vector2(5.0f, 5.0f), panel.Size - new Vector2(10.0f, 10.0f)),
            StationHubUiTheme.DimBorder,
            false,
            1.0f);

        float x = panel.Position.X;
        float y = panel.Position.Y;
        float w = panel.Size.X;

        string title = StationHubUiTheme.FitSingleLine(font, "ПИТОМНИК · 1 АКТИВНЫЙ + 8 В ПИТОМНИКЕ", w - 250.0f, TitleFont);
        DrawString(font, new Vector2(x + 14.0f, y + 22.0f), title, HorizontalAlignment.Left, w - 250.0f, TitleFont, StationHubUiTheme.Green);
        string counter = string.Create(
            CultureInfo.InvariantCulture,
            $"питомцев {_model.Count}/{PetNurseryModel.MaxRosterCount} · активный: {ActiveName()}");
        DrawString(
            font,
            new Vector2(x + w - 236.0f, y + 21.0f),
            StationHubUiTheme.FitSingleLine(font, counter, 224.0f, SmallFont),
            HorizontalAlignment.Right,
            224.0f,
            SmallFont,
            StationHubUiTheme.Cyan);
        DrawLine(new Vector2(x + 10.0f, y + 30.0f), new Vector2(x + w - 10.0f, y + 30.0f), StationHubUiTheme.DimBorder, 1.0f);

        DrawList(font);
        DrawCard(font);

        string status = string.IsNullOrWhiteSpace(_status) ? "Выберите питомца слева и действие справа." : _status;
        DrawString(
            font,
            new Vector2(x + 20.0f, y + 426.0f),
            StationHubUiTheme.FitSingleLine(font, status, w - 40.0f, BodyFont),
            HorizontalAlignment.Left,
            w - 40.0f,
            BodyFont,
            string.IsNullOrWhiteSpace(_status) ? StationHubUiTheme.TextDim : StationHubUiTheme.Orange);
        const string footer = "W/S питомец · A/D действие · Enter выполнить · V активный · F кормить · G играть · Esc закрыть";
        DrawString(
            font,
            new Vector2(x + 20.0f, y + 440.0f),
            StationHubUiTheme.FitSingleLine(font, footer, w - 40.0f, SmallFont),
            HorizontalAlignment.Left,
            w - 40.0f,
            SmallFont,
            StationHubUiTheme.TextDim);
        DrawString(
            font,
            new Vector2(x + 20.0f, y + 452.0f),
            StationHubUiTheme.FitSingleLine(font, "Действие: " + SelectedActionLabel + " · " + PetNaming.CommandLabel(SelectedAction), w - 40.0f, SmallFont),
            HorizontalAlignment.Left,
            w - 40.0f,
            SmallFont,
            StationHubUiTheme.Cyan);
    }

    private void DrawList(Font font)
    {
        var listRect = new Rect2(ListX, ListY, ListW, 356.0f);
        DrawRect(listRect, StationHubUiTheme.InsetBg);
        DrawRect(listRect, StationHubUiTheme.DimBorder, false, 1.0f);
        if (_model is null)
        {
            return;
        }

        if (_model.Count == 0)
        {
            DrawString(
                font,
                new Vector2(ListX + 10.0f, ListY + 24.0f),
                "Питомник пуст.",
                HorizontalAlignment.Left,
                ListW - 20.0f,
                BodyFont,
                StationHubUiTheme.TextDim);
            DrawString(
                font,
                new Vector2(ListX + 10.0f, ListY + 40.0f),
                "Первый питомец выдаётся на станции.",
                HorizontalAlignment.Left,
                ListW - 20.0f,
                SmallFont,
                StationHubUiTheme.TextDim);
            return;
        }

        IReadOnlyList<PetNurseryRow> rows = _model.Rows;
        for (int row = 0; row < VisibleRows; row++)
        {
            int index = _scrollTop + row;
            if (index >= rows.Count)
            {
                break;
            }

            PetNurseryRow pet = rows[index];
            var rect = new Rect2(ListX + 3.0f, ListY + 4.0f + (row * RowH), ListW - 6.0f, RowH - 2.0f);
            bool selected = index == _model.SelectedIndex;
            if (selected)
            {
                DrawRect(rect, StationHubUiTheme.Highlight);
                DrawRect(new Rect2(rect.Position, new Vector2(3.0f, rect.Size.Y)), StationHubUiTheme.Green);
                DrawRect(rect, StationHubUiTheme.Green, false, 1.0f);
            }
            else if (pet.IsActive)
            {
                DrawRect(rect, StationHubUiTheme.WithAlpha(StationHubUiTheme.Green, 0.08f));
            }

            string marker = pet.IsActive ? "◆ " : string.Empty;
            string line1 = string.Create(
                CultureInfo.InvariantCulture,
                $"{marker}{pet.Name} · ур. {pet.Level}");
            string line2 = string.Create(
                CultureInfo.InvariantCulture,
                $"{pet.Title} · {PetNaming.RarityLabel(pet.Rarity)} · {PetNaming.ArchetypeLabel(pet.Archetype)}");
            DrawString(
                font,
                new Vector2(rect.Position.X + 8.0f, rect.Position.Y + 13.0f),
                StationHubUiTheme.FitSingleLine(font, line1, rect.Size.X - 12.0f, BodyFont),
                HorizontalAlignment.Left,
                rect.Size.X - 12.0f,
                BodyFont,
                selected ? StationHubUiTheme.Green : StationHubUiTheme.TextMain);
            DrawString(
                font,
                new Vector2(rect.Position.X + 8.0f, rect.Position.Y + 26.0f),
                StationHubUiTheme.FitSingleLine(font, line2, rect.Size.X - 12.0f, SmallFont),
                HorizontalAlignment.Left,
                rect.Size.X - 12.0f,
                SmallFont,
                pet.CanEvolve ? StationHubUiTheme.Orange : StationHubUiTheme.Cyan);
        }

        if (_model.Count > VisibleRows)
        {
            string scroll = string.Create(
                CultureInfo.InvariantCulture,
                $"{_model.SelectedIndex + 1}/{_model.Count}");
            DrawString(
                font,
                new Vector2(ListX + ListW - 58.0f, ListY + 356.0f - 6.0f),
                scroll,
                HorizontalAlignment.Right,
                52.0f,
                SmallFont,
                StationHubUiTheme.TextDim);
        }
    }

    private void DrawCard(Font font)
    {
        var card = new Rect2(CardX, CardY, CardW, CardH);
        DrawRect(card, StationHubUiTheme.InsetBg);
        DrawRect(card, StationHubUiTheme.DimBorder, false, 1.0f);

        PetNurseryRow? pet = _model?.Selected;
        PetDefinition? definition = pet is null ? null : PetCatalog.Find(pet.DefinitionKey);
        if (pet is null || definition is null)
        {
            if (_portrait is null)
            {
                DrawString(
                    font,
                    new Vector2(CardX + 16.0f, CardY + 30.0f),
                    "Нет питомца для отображения.",
                    HorizontalAlignment.Left,
                    CardW - 32.0f,
                    BodyFont,
                    StationHubUiTheme.TextDim);
            }

            return;
        }

        Color accent = PetVisualFactoryColor(definition.Appearance.AccentHex);
        DrawRect(card, accent, false, 1.0f);

        var portrait = new Rect2(CardX + 10.0f, CardY + 10.0f, 96.0f, 96.0f);
        DrawPortrait(portrait);
        if (pet.IsActive)
        {
            DrawRect(new Rect2(portrait.Position.X, portrait.Position.Y, portrait.Size.X, 12.0f), StationHubUiTheme.WithAlpha(StationHubUiTheme.Green, 0.8f));
            DrawString(
                font,
                new Vector2(portrait.Position.X + 4.0f, portrait.Position.Y + 10.0f),
                "АКТИВЕН",
                HorizontalAlignment.Left,
                portrait.Size.X - 8.0f,
                SmallFont,
                new Color(0.01f, 0.05f, 0.03f));
        }

        float tx = CardX + 116.0f;
        float tw = CardW - 128.0f;
        DrawString(
            font,
            new Vector2(tx, CardY + 22.0f),
            StationHubUiTheme.FitSingleLine(font, pet.Name, tw, TitleFont),
            HorizontalAlignment.Left,
            tw,
            TitleFont,
            accent.Lerp(StationHubUiTheme.TextMain, 0.25f));
        string kindLine = string.Create(
            CultureInfo.InvariantCulture,
            $"{pet.Title} · {PetNaming.RarityLabel(pet.Rarity)}");
        DrawString(
            font,
            new Vector2(tx, CardY + 36.0f),
            StationHubUiTheme.FitSingleLine(font, kindLine, tw, BodyFont),
            HorizontalAlignment.Left,
            tw,
            BodyFont,
            StationHubUiTheme.Cyan);
        string roleLine = string.Create(
            CultureInfo.InvariantCulture,
            $"{PetNaming.ArchetypeLabel(pet.Archetype)} · {PetNaming.SizeLabel(pet.Size)} · {definition.Appearance.BodyKind}");
        DrawString(
            font,
            new Vector2(tx, CardY + 49.0f),
            StationHubUiTheme.FitSingleLine(font, roleLine, tw, SmallFont),
            HorizontalAlignment.Left,
            tw,
            SmallFont,
            StationHubUiTheme.TextDim);

        DrawString(font, new Vector2(tx, CardY + 62.0f), "УРОВЕНЬ", HorizontalAlignment.Left, tw, SmallFont, StationHubUiTheme.TextDim);
        DrawString(
            font,
            new Vector2(tx, CardY + 73.0f),
            StationHubUiTheme.FitSingleLine(font, PetNurseryModel.ExperienceLabel(pet), tw, SmallFont),
            HorizontalAlignment.Left,
            tw,
            SmallFont,
            StationHubUiTheme.TextMain);
        DrawBar(new Rect2(tx, CardY + 78.0f, tw, 5.0f), (float)PetNurseryModel.LevelProgress(pet), StationHubUiTheme.Green);

        DrawString(font, new Vector2(CardX + 10.0f, CardY + 122.0f), "СТАТЫ", HorizontalAlignment.Left, CardW - 20.0f, SmallFont, StationHubUiTheme.TextDim);
        DrawString(
            font,
            new Vector2(CardX + 10.0f, CardY + 135.0f),
            StationHubUiTheme.FitSingleLine(font, PetNurseryModel.StatsLabel(definition, pet.Level), CardW - 20.0f, BodyFont),
            HorizontalAlignment.Left,
            CardW - 20.0f,
            BodyFont,
            StationHubUiTheme.Green);
        DrawString(
            font,
            new Vector2(CardX + 10.0f, CardY + 148.0f),
            StationHubUiTheme.FitSingleLine(font, PetNurseryModel.RangeLabel(definition), CardW - 20.0f, SmallFont),
            HorizontalAlignment.Left,
            CardW - 20.0f,
            SmallFont,
            StationHubUiTheme.Cyan);
        DrawString(
            font,
            new Vector2(CardX + 10.0f, CardY + 160.0f),
            StationHubUiTheme.FitSingleLine(font, "Черты: " + PetNurseryModel.TraitsLabel(pet.Traits), CardW - 20.0f, SmallFont),
            HorizontalAlignment.Left,
            CardW - 20.0f,
            SmallFont,
            StationHubUiTheme.TextMain);

        DrawString(font, new Vector2(CardX + 10.0f, CardY + 177.0f), "ОСОБАЯ СПОСОБНОСТЬ", HorizontalAlignment.Left, CardW - 20.0f, SmallFont, StationHubUiTheme.TextDim);
        DrawMultilineString(
            font,
            new Vector2(CardX + 10.0f, CardY + 190.0f),
            PetNurseryModel.AbilityLabel(definition),
            HorizontalAlignment.Left,
            CardW - 20.0f,
            SmallFont,
            2,
            definition.HasSpecial ? StationHubUiTheme.Orange : StationHubUiTheme.TextDim);
        DrawString(
            font,
            new Vector2(CardX + 10.0f, CardY + 216.0f),
            StationHubUiTheme.FitSingleLine(font, "Эволюция: " + PetNurseryModel.EvolutionLabel(definition, pet.Level), CardW - 20.0f, SmallFont),
            HorizontalAlignment.Left,
            CardW - 20.0f,
            SmallFont,
            pet.CanEvolve ? StationHubUiTheme.Green : StationHubUiTheme.TextDim);

        DrawString(font, new Vector2(CardX + 10.0f, CardY + 233.0f), "ПОТРЕБНОСТИ", HorizontalAlignment.Left, CardW - 20.0f, SmallFont, StationHubUiTheme.TextDim);
        DrawNeed(font, CardY + 244.0f, "настроение", pet.Mood, StationHubUiTheme.Cyan);
        DrawNeed(font, CardY + 258.0f, "голод", pet.Hunger, StationHubUiTheme.Orange);
        DrawNeed(font, CardY + 272.0f, "усталость", pet.Fatigue, StationHubUiTheme.Yellow);
        DrawNeed(font, CardY + 286.0f, "привязанность", pet.Affection, StationHubUiTheme.Green);

        DrawChip(
            font,
            ActivateChip,
            pet.IsActive ? "АКТИВЕН · СЛЕДУЕТ ЗА ВАМИ" : "СДЕЛАТЬ АКТИВНЫМ (V)",
            pet.IsActive,
            false,
            StationHubUiTheme.Green);

        for (int i = 0; i < Actions.Length; i++)
        {
            Rect2 rect = ActionRect(i);
            bool selected = i == _actionIndex;
            bool disabled = !pet.IsActive && (Actions[i] is PetCommand.Attack or PetCommand.Special);
            DrawChip(
                font,
                rect,
                ActionLabels[i] + (disabled ? "!" : string.Empty),
                selected,
                false,
                disabled ? StationHubUiTheme.Red : selected ? StationHubUiTheme.Green : StationHubUiTheme.Cyan);
        }
    }

    private void DrawNeed(Font font, float y, string label, double value, Color color)
    {
        const float x = CardX + 10.0f;
        const float w = 88.0f;
        float v = (float)Math.Clamp(double.IsFinite(value) ? value : 0.0, 0.0, PetRules.MaxNeed);
        DrawString(
            font,
            new Vector2(x, y),
            PetNurseryModel.NeedLabel(label, v),
            HorizontalAlignment.Left,
            w,
            SmallFont,
            StationHubUiTheme.TextMain);
        DrawBar(new Rect2(x + w + 4.0f, y - 6.0f, 228.0f, 6.0f), v / (float)PetRules.MaxNeed, color);
    }

    private void DrawPortrait(Rect2 box)
    {
        DrawRect(box, new Color(0.015f, 0.025f, 0.045f, 1.0f));
        DrawRect(box, StationHubUiTheme.DimBorder, false, 1.0f);
        if (_portrait is null)
        {
            return;
        }

        PetVisualPlan plan = _portrait;
        float scale = Mathf.Min(box.Size.X, box.Size.Y) / Mathf.Max(0.2f, (float)(plan.HeightMeters * plan.Scale * 1.75));
        Vector2 center = new(box.Position.X + (box.Size.X * 0.5f), box.Position.Y + (box.Size.Y * 0.82f));
        var parts = new List<PetVisualPart>(plan.Parts);
        parts.Sort((left, right) => left.Z.CompareTo(right.Z));

        foreach (PetVisualPart part in parts)
        {
            Color color = PetVisualFactory.ToColor(part.ColorHex);
            float px = center.X + ((float)part.X * scale * (float)plan.Scale);
            float py = center.Y - ((float)part.Y * scale * (float)plan.Scale);
            float sw = Math.Max(1.0f, (float)part.SizeX * scale);
            float sh = Math.Max(1.0f, (float)part.SizeY * scale);
            var rect = new Rect2(px - (sw * 0.5f), py - (sh * 0.5f), sw, sh);
            switch (part.Shape)
            {
                case PetVisualShape.Sphere:
                    DrawCircle(new Vector2(px, py), Math.Max(sw, sh) * 0.5f, color);
                    if (part.Unshaded)
                    {
                        DrawCircle(new Vector2(px, py), Math.Max(sw, sh) * 0.18f, new Color(1.0f, 1.0f, 1.0f, 0.75f));
                    }

                    break;
                case PetVisualShape.Prism:
                    DrawColoredPolygon(
                        new[]
                        {
                            new Vector2(px, rect.Position.Y),
                            new Vector2(rect.Position.X + rect.Size.X, rect.Position.Y + rect.Size.Y),
                            new Vector2(rect.Position.X, rect.Position.Y + rect.Size.Y),
                        },
                        color);
                    break;
                default:
                    DrawRect(rect, color);
                    break;
            }
        }

        DrawRect(box, StationHubUiTheme.WithAlpha(StationHubUiTheme.Cyan, 0.35f), false, 1.0f);
    }

    private void DrawChip(
        Font font,
        Rect2 rect,
        string text,
        bool selected,
        bool highlight,
        Color accent)
    {
        DrawRect(rect, selected || highlight ? StationHubUiTheme.Highlight : StationHubUiTheme.ChoiceBg);
        DrawRect(rect, selected || highlight ? accent : StationHubUiTheme.DimBorder, false, selected ? 1.5f : 1.0f);
        DrawString(
            font,
            new Vector2(rect.Position.X + 6.0f, rect.Position.Y + 13.0f),
            StationHubUiTheme.FitSingleLine(font, text, rect.Size.X - 12.0f, SmallFont),
            HorizontalAlignment.Left,
            rect.Size.X - 12.0f,
            SmallFont,
            selected ? accent : StationHubUiTheme.TextMain);
    }

    private void DrawBar(Rect2 rect, float value, Color color)
    {
        DrawRect(rect, StationHubUiTheme.WithAlpha(StationHubUiTheme.DimBorder, 0.6f));
        DrawRect(
            new Rect2(rect.Position, new Vector2(Mathf.Round(rect.Size.X * Mathf.Clamp(value, 0.0f, 1.0f)), rect.Size.Y)),
            color);
    }

    private static Rect2 ActionRect(int index)
    {
        int column = index % 4;
        int row = index / 4;
        return new Rect2(
            CardX + 10.0f + (column * 82.0f),
            CardY + 310.0f + (row * 20.0f),
            78.0f,
            18.0f);
    }

    private string ActiveName()
    {
        if (_model is null)
        {
            return "—";
        }

        foreach (PetNurseryRow row in _model.Rows)
        {
            if (row.IsActive)
            {
                return row.Name;
            }
        }

        return "не выбран";
    }

    private void AfterSelectionChanged()
    {
        if (_model is null)
        {
            return;
        }

        _scrollTop = _model.EnsureVisible(_scrollTop, VisibleRows);
        _status = string.Empty;
        UpdatePortrait();
        QueueRedraw();
    }

    private void UpdatePortrait()
    {
        PetNurseryRow? pet = _model?.Selected;
        if (pet is null)
        {
            _portrait = null;
            _portraitSeed = 0UL;
            return;
        }

        if (_portraitSeed == pet.InstanceSeed && _portrait is not null)
        {
            return;
        }

        PetDefinition? definition = PetCatalog.Find(pet.DefinitionKey);
        _portrait = definition is null ? null : PetVisualPlan.For(definition, pet.InstanceSeed);
        _portraitSeed = pet.InstanceSeed;
    }

    private void HandleClick(Vector2 local)
    {
        if (_model is null)
        {
            return;
        }

        if (ActivateChip.HasPoint(local))
        {
            RequestActivate();
            return;
        }

        for (int i = 0; i < Actions.Length; i++)
        {
            if (ActionRect(i).HasPoint(local))
            {
                _actionIndex = i;
                RequestSelectedAction();
                return;
            }
        }

        int row = HitTestRow(local);
        if (row >= 0 && row < _model.Count)
        {
            _model.Select(row);
            AfterSelectionChanged();
        }
    }

    private int HitTestRow(Vector2 local)
    {
        if (_model is null || local.X < ListX || local.X > ListX + ListW || local.Y < ListY + 4.0f)
        {
            return -1;
        }

        float relative = local.Y - ListY - 4.0f;
        int row = (int)(relative / RowH);
        if (row < 0 || row >= VisibleRows)
        {
            return -1;
        }

        int index = _scrollTop + row;
        return index < _model.Count ? index : -1;
    }

    private Vector2 ToDesign(Vector2 viewport)
    {
        Vector2 size = Size;
        if (size.X < 1.0f || size.Y < 1.0f)
        {
            return viewport;
        }

        float scale = Mathf.Min(size.X / 640.0f, size.Y / 480.0f);
        if (scale <= 0.0001f)
        {
            return viewport;
        }

        Vector2 offset = new(
            (size.X - (640.0f * scale)) * 0.5f,
            (size.Y - (480.0f * scale)) * 0.5f);
        return (viewport - offset) / scale;
    }

    private void ConsumeInput()
    {
        GetViewport()?.SetInputAsHandled();
    }

    private static Color PetVisualFactoryColor(string hex) => PetVisualFactory.ToColor(hex);
}