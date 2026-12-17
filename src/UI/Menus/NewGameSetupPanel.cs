using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.CharacterCreation;
using DarkSpace.Core.Input;
using DarkSpace.Core.UI;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.PlayerEditor;
using DarkSpace.Core.Professions;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Экран создания персонажа и настройки новой игры (640×480, PS1): профессия, режим
/// «Дефолт / Креатив», ник и бонус за особый ник, сводка внешности из редактора пилота,
/// заготовка сложности «в планах» и итоговая кнопка «Начать».
/// </summary>
/// <remarks>
/// Вся графика рисуется процедурно в <c>_Draw</c> шрифтом <see cref="ThemeDB.FallbackFont"/>
/// в палитре <see cref="PsxMenuTheme"/> без внешних ассетов. Клавиатура/геймпад маршрутизируются
/// хостом <c>MainMenu</c> через <see cref="MoveSelection"/>, <see cref="AdjustValue"/> и
/// <see cref="ActivateSelected"/>; ввод ника и тач-жесты обрабатываются внутри панели.
/// Внешность не редактируется здесь: строка «Внешность» поднимает <see cref="AppearanceRequested"/>,
/// и <c>MainMenu</c> открывает существующий редактор пилота, возвращаясь затем в эту панель.
/// </remarks>
public partial class NewGameSetupPanel : Control, IUiHandTarget
{
    /// <summary>Игрок запросил закрыть экран (назад, Esc/B, кнопка «Назад», ПКМ).</summary>
    [Signal]
    public delegate void CloseRequestedEventHandler();

    /// <summary>Игрок нажал «Начать игру»; передаётся нормализованная копия выбора.</summary>
    public event Action<NewGameSetup>? StartRequested;

    /// <summary>Игрок запросил открыть редактор внешности пилота.</summary>
    public event Action? AppearanceRequested;

    private const float PanelMargin = 10f;
    private const float BorderWidth = 2f;
    private const float InnerBorderInset = 4f;
    private const float HeaderPaddingX = 14f;
    private const float ContentTopOffset = 60f;
    private const float HeaderRowHeight = 12f;
    private const float RowHeight = 15f;
    private const float ActionRowHeight = 17f;
    private const float GroupGap = 3f;
    private const float LeftColumnWidth = 210f;
    private const float RightColumnX = 234f;
    private const float FooterLineFromBottom = 28f;
    private const float HintsBaselineFromBottom = 10f;
    private const float StatusSeconds = 3.5f;
    private const int MaxNicknameBuffer = 48;

    private const int TitleFont = 16;
    private const int DetailTitleFont = 14;
    private const int SectionFont = 10;
    private const int BodyFont = 10;
    private const int SmallFont = 9;
    private const int RowFont = 10;
    private const int GlyphFont = 8;
    private const int HintsFont = 9;

    private enum SetupRowKind
    {
        Profession,
        ModeDefault,
        ModeCreative,
        Nickname,
        NicknameBonus,
        Appearance,
        Difficulty,
        Start,
        Back,
    }

    private readonly record struct SetupRow(SetupRowKind Kind, ProfessionKind Profession, Rect2 Rect);

    private readonly record struct SectionHeader(string Title, Vector2 Baseline);

    private static readonly Color BackdropColor = new(0f, 0f, 0f, 0.78f);
    private static readonly Color PanelBackground = new(0.015f, 0.02f, 0.035f, 0.97f);
    private static readonly Color InnerBorderColor = new(0f, 0.9f, 0.9f, 0.3f);
    private static readonly Color HeaderLineColor = new(0.49f, 0.99f, 0f, 0.55f);
    private static readonly Color FooterLineColor = new(0.49f, 0.99f, 0f, 0.3f);
    private static readonly Color DividerColor = new(0f, 0.9f, 0.9f, 0.22f);
    private static readonly Color DetailBackground = new(0.02f, 0.03f, 0.05f, 0.55f);
    private static readonly Color RowSelected = new(0.08f, 0.18f, 0.12f, 0.9f);
    private static readonly Color RowHover = new(0.04f, 0.09f, 0.11f, 0.85f);
    private static readonly Color ButtonBackground = new(0.03f, 0.05f, 0.08f, 0.9f);
    private static readonly Color Yellow = new(1f, 0.82f, 0.28f);
    private static readonly Color Orange = new(1f, 0.62f, 0.25f);
    private static readonly Color Red = new(1f, 0.32f, 0.28f);

    private readonly PointerGestureTracker _touch = new();
    private NewGameSetup _setup = NewGameSetup.CreateDefault();
    private int _selectedRow;
    private int _hoverRow = -1;
    private bool _open;
    private bool _suspended;
    private bool _editingNickname;
    private string _nicknameBuffer = string.Empty;
    private string _statusText = string.Empty;
    private float _statusLeft;
    private string _appearanceTitle = "Пилот";
    private string _appearanceDetails = string.Empty;

    /// <summary>Открыт ли экран логически (сразу после <see cref="Open"/>).</summary>
    public bool IsOpen => _open;

    /// <summary>Идёт ли сейчас ввод ника с клавиатуры.</summary>
    public bool IsEditingNickname => _editingNickname;

    /// <summary>Копия текущего выбора (для логов/тестов/интеграции).</summary>
    public NewGameSetup CurrentSetup => _setup.Clone();

    /// <summary>Индекс выбранной строки в списке навигации.</summary>
    public int SelectedRowIndex => _selectedRow;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseExited += () =>
        {
            if (_hoverRow >= 0)
            {
                _hoverRow = -1;
                QueueRedraw();
            }
        };
    }

    /// <summary>Открывает экран, подгружая последний выбор из <c>character_setup.json</c>.</summary>
    public void Open()
    {
        CharacterSetupStore.EnsureLoaded();
        _setup = CharacterSetupStore.Current.Clone();
        _setup.Normalize();
        _selectedRow = IndexOfProfessionRow(_setup.Profession);
        _hoverRow = -1;
        _editingNickname = false;
        _nicknameBuffer = string.Empty;
        _statusText = string.Empty;
        _statusLeft = 0f;
        _suspended = false;
        _touch.Reset();
        RefreshAppearanceSummary();
        _open = true;
        QueueRedraw();
        UiPortalTransition.Run(this, () =>
        {
            if (!_open || _suspended)
            {
                return;
            }

            Visible = true;
            QueueRedraw();
        });
    }

    /// <summary>Закрывает экран с портальным переходом и сохраняет текущий выбор.</summary>
    public void Close()
    {
        if (!_open)
        {
            if (Visible)
            {
                Visible = false;
                UiPortalTransition.ReleaseFocusInside(this);
            }

            return;
        }

        CommitNicknameIfEditing();
        PersistCurrent();
        _open = false;
        _suspended = false;
        _editingNickname = false;
        _touch.Reset();
        _hoverRow = -1;
        UiPortalTransition.ReleaseFocusInside(this);
        UiPortalTransition.Run(this, () =>
        {
            if (_open)
            {
                return;
            }

            Visible = false;
            QueueRedraw();
        });
    }

    /// <summary>Мгновенно скрывает экран без портального закрытия (старт игры).</summary>
    public void CloseImmediate()
    {
        CommitNicknameIfEditing();
        PersistCurrent();
        _open = false;
        _suspended = false;
        _editingNickname = false;
        _hoverRow = -1;
        _touch.Reset();
        Visible = false;
        UiPortalTransition.ReleaseFocusInside(this);
        QueueRedraw();
    }

    /// <summary>Временно прячет экран на время открытия редактора пилота, сохраняя выбор.</summary>
    public void SuspendForAppearance()
    {
        if (!_open)
        {
            return;
        }

        CommitNicknameIfEditing();
        PersistCurrent();
        _suspended = true;
        _editingNickname = false;
        _hoverRow = -1;
        _touch.Reset();
        Visible = false;
        UiPortalTransition.ReleaseFocusInside(this);
    }

    /// <summary>Возвращает экран после закрытия редактора пилота и обновляет сводку внешности.</summary>
    public void ResumeFromAppearance()
    {
        if (!_open)
        {
            return;
        }

        _suspended = false;
        _hoverRow = -1;
        RefreshAppearanceSummary();
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Перемещает выбор по списку строк (профессии, режимы, профиль, действия).</summary>
    /// <param name="delta">Шаг: -1 вверх, +1 вниз.</param>
    public void MoveSelection(int delta)
    {
        if (!_open || _editingNickname || delta == 0)
        {
            return;
        }

        List<SetupRow> rows = CollectRows(GetPanelRect());
        if (rows.Count == 0)
        {
            return;
        }

        int next = ((_selectedRow + delta) % rows.Count + rows.Count) % rows.Count;
        _selectedRow = next;
        AudioDirector.PlayUi(UiCue.Hover, -6f);
        QueueRedraw();
    }

    /// <summary>Выбирает строку по индексу (используется мышью/тачем).</summary>
    /// <param name="index">Индекс строки.</param>
    public void SelectRow(int index)
    {
        List<SetupRow> rows = CollectRows(GetPanelRect());
        if (!_open || index < 0 || index >= rows.Count)
        {
            return;
        }

        _selectedRow = index;
        QueueRedraw();
    }

    /// <summary>Изменяет значение выбранной строки влево/вправо (профессия, режим, бонус).</summary>
    /// <param name="direction">Направление: -1 влево, +1 вправо.</param>
    /// <returns><see langword="true"/>, если значение изменилось.</returns>
    public bool AdjustValue(int direction)
    {
        if (!_open || _editingNickname || direction == 0)
        {
            return false;
        }

        List<SetupRow> rows = CollectRows(GetPanelRect());
        if (_selectedRow < 0 || _selectedRow >= rows.Count)
        {
            return false;
        }

        SetupRowKind kind = rows[_selectedRow].Kind;
        if (kind == SetupRowKind.Profession)
        {
            _setup.CycleProfession(direction);
            _selectedRow = IndexOfProfessionRow(_setup.Profession);
            MarkDirty();
            SetStatus($"Профессия: {_setup.ProfessionInfo.DisplayName}.");
            AudioDirector.PlayUi(UiCue.Click, -4f);
            QueueRedraw();
            return true;
        }

        if (kind is SetupRowKind.ModeDefault or SetupRowKind.ModeCreative)
        {
            _setup.CycleMode(direction);
            _selectedRow = IndexOfModeRow(_setup.Mode);
            MarkDirty();
            SetStatus($"Режим: {_setup.ModeInfo.Title} ({_setup.ModeInfo.Subtitle}).");
            AudioDirector.PlayUi(UiCue.Click, -4f);
            QueueRedraw();
            return true;
        }

        if (kind == SetupRowKind.NicknameBonus)
        {
            if (!_setup.CanAcceptNicknameBonus)
            {
                SetStatus("Бонус доступен только для особого ника и профессии Механик или Повар.");
                AudioDirector.PlayUi(UiCue.Denied, -8f);
                QueueRedraw();
                return false;
            }

            _setup.ToggleNicknameBonus();
            MarkDirty();
            SetStatus(_setup.AcceptNicknameBonus ? "Бонус за ник включён." : "Бонус за ник выключен.");
            AudioDirector.PlayUi(UiCue.Click, -4f);
            QueueRedraw();
            return true;
        }

        if (kind == SetupRowKind.Difficulty)
        {
            SetStatus("Сложность пока в планах: выбранный пункт не влияет на игру.");
            QueueRedraw();
        }

        return false;
    }

    /// <summary>Активирует выбранную строку (Enter/A): применить профессию/режим, войти в ник, начать игру.</summary>
    public void ActivateSelected()
    {
        if (!_open || _editingNickname)
        {
            return;
        }

        List<SetupRow> rows = CollectRows(GetPanelRect());
        if (_selectedRow < 0 || _selectedRow >= rows.Count)
        {
            return;
        }

        ActivateRow(rows[_selectedRow]);
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_open || !Visible)
        {
            return false;
        }

        return FindRowAt(localPosition) >= 0;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        CharacterSetupStore.Tick(delta);
        if (!_open || !Visible)
        {
            _touch.Reset();
            return;
        }

        if (_statusLeft > 0f)
        {
            _statusLeft = MathF.Max(0f, _statusLeft - (float)delta);
        }

        if (_touch.Poll(PointerGestureTracker.NowMs) is { Kind: PointerGestureKind.LongPress })
        {
            if (_editingNickname)
            {
                CancelNicknameEdit();
            }
            else
            {
                EmitSignal(SignalName.CloseRequested);
            }

            return;
        }

        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || !Visible)
        {
            return;
        }

        if (@event is InputEventKey key && _editingNickname)
        {
            HandleNicknameKey(key);
            return;
        }

        if (@event is not (InputEventScreenTouch or InputEventScreenDrag))
        {
            return;
        }

        Vector2 local = PointerGestureTracker.ToLocal(this, GetTouchPosition(@event));
        PointerGestureEvent? gesture = _touch.ProcessTouch(@event, local, PointerGestureTracker.NowMs);
        if (gesture is { } value)
        {
            if (value.Kind == PointerGestureKind.Tap)
            {
                HandleTapAt(new Vector2(value.X, value.Y));
            }
            else if (value.Kind == PointerGestureKind.LongPress)
            {
                if (_editingNickname)
                {
                    CancelNicknameEdit();
                }
                else
                {
                    EmitSignal(SignalName.CloseRequested);
                }
            }
        }

        GetViewport().SetInputAsHandled();
    }

    /// <inheritdoc />
    public override void _GuiInput(InputEvent @event)
    {
        if (!_open || !Visible || _suspended || PointerGestureTracker.IsEmulatedMouse(@event))
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            int hover = FindRowAt(motion.Position);
            if (hover != _hoverRow)
            {
                _hoverRow = hover;
                if (hover >= 0)
                {
                    AudioDirector.PlayUi(UiCue.Hover, -8f);
                }

                QueueRedraw();
            }

            return;
        }

        if (@event is not InputEventMouseButton mouse || !mouse.Pressed)
        {
            return;
        }

        if (mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            AcceptEvent();
            MoveSelection(mouse.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
            return;
        }

        if (mouse.ButtonIndex == MouseButton.Right)
        {
            AcceptEvent();
            if (_editingNickname)
            {
                CancelNicknameEdit();
            }
            else
            {
                EmitSignal(SignalName.CloseRequested);
            }

            return;
        }

        if (mouse.ButtonIndex != MouseButton.Left)
        {
            return;
        }

        AcceptEvent();
        if (_editingNickname)
        {
            int hovered = FindRowAt(mouse.Position);
            List<SetupRow> rows = CollectRows(GetPanelRect());
            bool onNickname = hovered >= 0 && rows[hovered].Kind == SetupRowKind.Nickname;
            if (!onNickname)
            {
                CommitNicknameIfEditing();
            }
            else
            {
                return;
            }
        }

        HandleTapAt(mouse.Position);
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        CharacterSetupStore.SaveNowIfDirty();
        base._ExitTree();
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Vector2 viewport = Size;
        if (viewport.X < 1f || viewport.Y < 1f)
        {
            viewport = new Vector2(640f, 480f);
        }

        DrawRect(new Rect2(Vector2.Zero, viewport), BackdropColor);
        Rect2 panel = GetPanelRect();
        if (panel.Size.X < 1f || panel.Size.Y < 1f)
        {
            return;
        }

        DrawRect(panel, PanelBackground);
        DrawRect(panel, PsxMenuTheme.Green, false, BorderWidth);
        DrawRect(
            new Rect2(
                panel.Position.X + InnerBorderInset,
                panel.Position.Y + InnerBorderInset,
                panel.Size.X - (InnerBorderInset * 2f),
                panel.Size.Y - (InnerBorderInset * 2f)),
            InnerBorderColor,
            false,
            1f);

        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        DrawHeader(font, panel);
        float footerLineY = panel.Position.Y + panel.Size.Y - FooterLineFromBottom;
        DrawLine(
            new Vector2(panel.Position.X + HeaderPaddingX, footerLineY),
            new Vector2(panel.Position.X + panel.Size.X - HeaderPaddingX, footerLineY),
            FooterLineColor,
            1f);

        List<SetupRow> rows = CollectRows(panel);
        List<SectionHeader> headers = new();
        CollectHeaders(panel, headers);
        DrawLeftColumn(font, panel, headers, rows);
        Rect2 detail = GetDetailRect(panel);
        DrawDetail(font, detail, rows);
        DrawFooter(font, panel);
    }

    // ------------------------------------------------------------------ Ввод

    private void HandleTapAt(Vector2 position)
    {
        int index = FindRowAt(position);
        if (index < 0)
        {
            return;
        }

        List<SetupRow> rows = CollectRows(GetPanelRect());
        _selectedRow = index;
        ActivateRow(rows[index]);
    }

    private void ActivateRow(SetupRow row)
    {
        switch (row.Kind)
        {
            case SetupRowKind.Profession:
                if (_setup.Profession != row.Profession)
                {
                    _setup.SelectProfession(row.Profession);
                    MarkDirty();
                    AudioDirector.PlayUi(UiCue.Confirm, -4f);
                }
                else
                {
                    AudioDirector.PlayUi(UiCue.Click, -6f);
                }

                SetStatus($"Профессия: {_setup.ProfessionInfo.DisplayName}.");
                break;

            case SetupRowKind.ModeDefault:
                SetMode(NewGameMode.Default);
                break;

            case SetupRowKind.ModeCreative:
                SetMode(NewGameMode.Creative);
                break;

            case SetupRowKind.Nickname:
                StartNicknameEdit();
                AudioDirector.PlayUi(UiCue.Click, -4f);
                break;

            case SetupRowKind.NicknameBonus:
                if (_setup.CanAcceptNicknameBonus)
                {
                    _setup.ToggleNicknameBonus();
                    MarkDirty();
                    SetStatus(_setup.AcceptNicknameBonus ? "Бонус за ник включён." : "Бонус за ник выключен.");
                    AudioDirector.PlayUi(UiCue.Confirm, -4f);
                }
                else
                {
                    SetStatus("Бонус доступен только для особого ника и профессии Механик или Повар.");
                    AudioDirector.PlayUi(UiCue.Denied, -8f);
                }

                break;

            case SetupRowKind.Appearance:
                CommitNicknameIfEditing();
                PersistCurrent();
                SetStatus("Открываем редактор пилота…");
                AudioDirector.PlayUi(UiCue.Confirm, -4f);
                AppearanceRequested?.Invoke();
                break;

            case SetupRowKind.Difficulty:
                SetStatus("Сложность пока в планах: выбранный пункт не влияет на игру.");
                AudioDirector.PlayUi(UiCue.Click, -6f);
                break;

            case SetupRowKind.Start:
                CommitNicknameIfEditing();
                PersistCurrent();
                NewGameSetup chosen = _setup.Clone();
                chosen.Normalize();
                AudioDirector.PlayUi(UiCue.Confirm, -2f);
                StartRequested?.Invoke(chosen);
                break;

            case SetupRowKind.Back:
                CommitNicknameIfEditing();
                AudioDirector.PlayUi(UiCue.Back, -4f);
                EmitSignal(SignalName.CloseRequested);
                break;
        }

        QueueRedraw();
    }

    private void SetMode(NewGameMode mode)
    {
        if (_setup.Mode == mode)
        {
            AudioDirector.PlayUi(UiCue.Click, -6f);
            SetStatus($"Режим уже выбран: {_setup.ModeInfo.Title}.");
            return;
        }

        _setup.SelectMode(mode);
        _selectedRow = IndexOfModeRow(mode);
        MarkDirty();
        SetStatus($"Режим: {_setup.ModeInfo.Title} ({_setup.ModeInfo.Subtitle}).");
        AudioDirector.PlayUi(UiCue.Confirm, -4f);
    }

    private void StartNicknameEdit()
    {
        _editingNickname = true;
        _nicknameBuffer = string.Equals(_setup.Nickname, NicknameRules.DefaultNickname, StringComparison.Ordinal)
            ? string.Empty
            : _setup.Nickname;
        _statusLeft = 0f;
        QueueRedraw();
    }

    private void CommitNicknameIfEditing()
    {
        if (!_editingNickname)
        {
            return;
        }

        ApplyNicknameBuffer();
        _editingNickname = false;
    }

    private void CancelNicknameEdit()
    {
        _editingNickname = false;
        _nicknameBuffer = string.Empty;
        SetStatus("Ввод ника отменён.");
        Controls.RequireRelease(InputAction.UiBack);
        Controls.RequireRelease(InputAction.UiPause);
        QueueRedraw();
    }

    private void ApplyNicknameBuffer()
    {
        NicknameNormalization result = _setup.SetNickname(_nicknameBuffer);
        _nicknameBuffer = string.Empty;
        MarkDirty();
        SetStatus(result.Message);
        if (result.HadForbiddenCharacters && _setup.NicknameSuggestion is null)
        {
            // Ник уже очищен; подсказка по особому нику не выдаётся.
        }
    }

    private void HandleNicknameKey(InputEventKey key)
    {
        if (!key.Pressed)
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (IsKey(key, Key.Escape))
        {
            CancelNicknameEdit();
            Controls.Consume(InputAction.UiBack);
            Controls.Consume(InputAction.UiPause);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (IsKey(key, Key.Enter) || IsKey(key, Key.KpEnter))
        {
            ApplyNicknameBuffer();
            _editingNickname = false;
            Controls.Consume(InputAction.UiConfirm);
            Controls.RequireRelease(InputAction.UiConfirm);
            GetViewport().SetInputAsHandled();
            QueueRedraw();
            return;
        }

        if (IsKey(key, Key.Backspace))
        {
            if (_nicknameBuffer.Length > 0)
            {
                _nicknameBuffer = _nicknameBuffer[..^1];
            }

            GetViewport().SetInputAsHandled();
            QueueRedraw();
            return;
        }

        if (key.CtrlPressed && IsKey(key, Key.V))
        {
            string clipboard = DisplayServer.ClipboardGet() ?? string.Empty;
            AppendNicknameText(clipboard);
            GetViewport().SetInputAsHandled();
            QueueRedraw();
            return;
        }

        long unicode = key.Unicode;
        if (unicode >= 32 && unicode <= char.MaxValue && !char.IsControl((char)unicode)
            && !(key.CtrlPressed || key.AltPressed || key.MetaPressed))
        {
            AppendNicknameText(((char)unicode).ToString());
        }

        GetViewport().SetInputAsHandled();
        QueueRedraw();
    }

    private void AppendNicknameText(string text)
    {
        for (int i = 0; i < text.Length && _nicknameBuffer.Length < MaxNicknameBuffer; i++)
        {
            char ch = text[i];
            if (char.IsControl(ch) && ch != ' ')
            {
                continue;
            }

            _nicknameBuffer += ch;
        }
    }

    private static bool IsKey(InputEventKey key, Key code)
        => key.Keycode == code || key.PhysicalKeycode == code;

    // ------------------------------------------------------------------ Состояние

    private void MarkDirty()
    {
        CharacterSetupStore.Replace(_setup);
    }

    private void PersistCurrent()
    {
        CharacterSetupStore.Replace(_setup);
        CharacterSetupStore.SaveNowIfDirty();
    }

    private void SetStatus(string text)
    {
        _statusText = text;
        _statusLeft = StatusSeconds;
    }

    private void RefreshAppearanceSummary()
    {
        PlayerProfileStore.EnsureLoaded();
        PilotAppearance appearance = PlayerProfileStore.Current;
        PilotPresetId? preset = PilotPresetCatalog.Detect(appearance);
        _appearanceTitle = preset is { } id ? PilotPresetCatalog.Get(id).Title : "Вручную";
        string outfit = appearance.Outfit switch
        {
            PilotOutfitKind.Jumpsuit => "Комбинезон",
            PilotOutfitKind.Armor => "Броня",
            PilotOutfitKind.Robe => "Роба",
            _ => "Скафандр",
        };
        _appearanceDetails =
            $"{outfit} · {PilotCrossCatalog.TitleOf(appearance.CrossId)}\n" +
            $"Тело {appearance.PrimaryColor} · Скафандр {appearance.SuitColor} · Акцент {appearance.AccentColor}";
    }

    // ------------------------------------------------------------------ Геометрия

    private Rect2 GetPanelRect()
    {
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(640f, 480f);
        }

        return new Rect2(
            PanelMargin,
            PanelMargin,
            Math.Max(0f, size.X - (PanelMargin * 2f)),
            Math.Max(0f, size.Y - (PanelMargin * 2f)));
    }

    private static Rect2 GetDetailRect(Rect2 panel)
    {
        float x = panel.Position.X + RightColumnX;
        float y = panel.Position.Y + ContentTopOffset;
        float width = Math.Max(0f, panel.Size.X - RightColumnX - HeaderPaddingX);
        float height = Math.Max(0f, panel.Size.Y - ContentTopOffset - 32f);
        return new Rect2(x, y, width, height);
    }

    private List<SetupRow> CollectRows(Rect2 panel)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float y = panel.Position.Y + ContentTopOffset;
        var rows = new List<SetupRow>(21);
        y += HeaderRowHeight;
        IReadOnlyList<ProfessionCreationInfo> professions = CharacterCreationCatalog.All;
        for (int i = 0; i < professions.Count; i++)
        {
            rows.Add(new SetupRow(
                SetupRowKind.Profession,
                professions[i].Kind,
                new Rect2(left, y, LeftColumnWidth, RowHeight)));
            y += RowHeight;
        }

        y += GroupGap + HeaderRowHeight;
        rows.Add(new SetupRow(SetupRowKind.ModeDefault, default, new Rect2(left, y, LeftColumnWidth, RowHeight)));
        y += RowHeight;
        rows.Add(new SetupRow(SetupRowKind.ModeCreative, default, new Rect2(left, y, LeftColumnWidth, RowHeight)));
        y += RowHeight;

        y += GroupGap + HeaderRowHeight;
        rows.Add(new SetupRow(SetupRowKind.Nickname, default, new Rect2(left, y, LeftColumnWidth, RowHeight)));
        y += RowHeight;
        rows.Add(new SetupRow(SetupRowKind.NicknameBonus, default, new Rect2(left, y, LeftColumnWidth, RowHeight)));
        y += RowHeight;
        rows.Add(new SetupRow(SetupRowKind.Appearance, default, new Rect2(left, y, LeftColumnWidth, RowHeight)));
        y += RowHeight;
        rows.Add(new SetupRow(SetupRowKind.Difficulty, default, new Rect2(left, y, LeftColumnWidth, RowHeight)));
        y += RowHeight;

        y += GroupGap;
        rows.Add(new SetupRow(SetupRowKind.Start, default, new Rect2(left, y, LeftColumnWidth, ActionRowHeight)));
        y += ActionRowHeight + 2f;
        rows.Add(new SetupRow(SetupRowKind.Back, default, new Rect2(left, y, LeftColumnWidth, ActionRowHeight)));
        return rows;
    }

    private void CollectHeaders(Rect2 panel, List<SectionHeader> headers)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float y = panel.Position.Y + ContentTopOffset;
        headers.Add(new SectionHeader("ПРОФЕССИЯ", new Vector2(left, y + 9f)));
        y += HeaderRowHeight + (CharacterCreationCatalog.Count * RowHeight) + GroupGap;
        headers.Add(new SectionHeader("РЕЖИМ ИГРЫ", new Vector2(left, y + 9f)));
        y += HeaderRowHeight + (2f * RowHeight) + GroupGap;
        headers.Add(new SectionHeader("ПРОФИЛЬ И ПРОЧЕЕ", new Vector2(left, y + 9f)));
    }

    private int FindRowAt(Vector2 position)
    {
        List<SetupRow> rows = CollectRows(GetPanelRect());
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Rect.Grow(1f).HasPoint(position))
            {
                return i;
            }
        }

        return -1;
    }

    private int IndexOfProfessionRow(ProfessionKind kind)
    {
        IReadOnlyList<ProfessionCreationInfo> all = CharacterCreationCatalog.All;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Kind == kind)
            {
                return i;
            }
        }

        return 0;
    }

    private int IndexOfModeRow(NewGameMode mode)
    {
        int professionCount = CharacterCreationCatalog.Count;
        return mode == NewGameMode.Creative ? professionCount + 1 : professionCount;
    }

    // ------------------------------------------------------------------ Отрисовка

    private void DrawHeader(Font font, Rect2 panel)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        DrawString(
            font,
            new Vector2(left, panel.Position.Y + 24f),
            "НОВАЯ ИГРА · СОЗДАНИЕ ПИЛОТА",
            HorizontalAlignment.Left,
            -1f,
            TitleFont,
            PsxMenuTheme.Green);
        DrawString(
            font,
            new Vector2(right - 120f, panel.Position.Y + 23f),
            $"{_setup.ModeInfo.Glyph}-{_setup.ProfessionInfo.Glyph}",
            HorizontalAlignment.Right,
            120f,
            12,
            PsxMenuTheme.Cyan);
        DrawString(
            font,
            new Vector2(left, panel.Position.Y + 41f),
            "Профессия · режим · профиль · сложность (в планах)",
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            PsxMenuTheme.TextDim);
        DrawLine(
            new Vector2(left, panel.Position.Y + 50f),
            new Vector2(right, panel.Position.Y + 50f),
            HeaderLineColor,
            1f);
    }

    private void DrawLeftColumn(Font font, Rect2 panel, List<SectionHeader> headers, List<SetupRow> rows)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float right = left + LeftColumnWidth;
        for (int i = 0; i < headers.Count; i++)
        {
            SectionHeader header = headers[i];
            DrawString(font, header.Baseline, header.Title, HorizontalAlignment.Left, -1f, SmallFont, PsxMenuTheme.Green);
            float lineY = header.Baseline.Y - 4f;
            DrawLine(new Vector2(left, lineY), new Vector2(right, lineY), new Color(0.49f, 0.99f, 0f, 0.25f), 1f);
        }

        for (int i = 0; i < rows.Count; i++)
        {
            SetupRow row = rows[i];
            bool selected = i == _selectedRow;
            bool hover = i == _hoverRow;
            if (row.Kind == SetupRowKind.Profession)
            {
                DrawProfessionRow(font, row, CharacterCreationCatalog.Get(row.Profession), selected, hover);
            }
            else if (row.Kind is SetupRowKind.ModeDefault or SetupRowKind.ModeCreative)
            {
                NewGameModeInfo info = NewGameModeCatalog.Get(
                    row.Kind == SetupRowKind.ModeCreative ? NewGameMode.Creative : NewGameMode.Default);
                DrawModeRow(font, row, info, selected, hover);
            }
            else if (row.Kind == SetupRowKind.Start)
            {
                DrawActionRow(font, row, "НАЧАТЬ ИГРУ", PsxMenuTheme.Green, selected, hover);
            }
            else if (row.Kind == SetupRowKind.Back)
            {
                DrawActionRow(font, row, "НАЗАД", PsxMenuTheme.Cyan, selected, hover);
            }
            else
            {
                DrawProfileRow(font, row, selected, hover);
            }
        }
    }

    private void DrawProfessionRow(Font font, SetupRow row, ProfessionCreationInfo info, bool selected, bool hover)
    {
        Rect2 rect = row.Rect;
        if (selected)
        {
            DrawRect(rect, RowSelected);
            DrawRect(rect, PsxMenuTheme.Cyan, false, 1f);
        }
        else if (hover)
        {
            DrawRect(rect, RowHover);
        }

        Color accent = ParseColor(info.AccentHex, PsxMenuTheme.Cyan);
        DrawRect(new Rect2(rect.Position.X, rect.Position.Y, 2f, rect.Size.Y), accent);
        Rect2 glyphRect = new(rect.Position.X + 5f, rect.Position.Y + 1f, 18f, rect.Size.Y - 2f);
        DrawGlyphBox(font, glyphRect, info.Glyph, accent, GlyphFont);
        float textX = glyphRect.Position.X + glyphRect.Size.X + 5f;
        float textWidth = rect.End.X - textX - 4f;
        Color color = selected ? PsxMenuTheme.TextMain : (hover ? PsxMenuTheme.TextMain : PsxMenuTheme.TextDim);
        DrawString(
            font,
            new Vector2(textX, rect.Position.Y + 11f),
            RunUiFormat.FitSingleLine(font, info.DisplayName, textWidth, RowFont),
            HorizontalAlignment.Left,
            -1f,
            RowFont,
            color);
        if (info.Kind == _setup.Profession)
        {
            DrawRect(new Rect2(rect.End.X - 5f, rect.Position.Y + 5f, 3f, 5f), PsxMenuTheme.Green);
        }
    }

    private void DrawModeRow(Font font, SetupRow row, NewGameModeInfo info, bool selected, bool hover)
    {
        Rect2 rect = row.Rect;
        if (selected)
        {
            DrawRect(rect, RowSelected);
            DrawRect(rect, PsxMenuTheme.Cyan, false, 1f);
        }
        else if (hover)
        {
            DrawRect(rect, RowHover);
        }

        Color accent = ParseColor(info.AccentHex, PsxMenuTheme.Cyan);
        Rect2 glyphRect = new(rect.Position.X + 3f, rect.Position.Y + 1f, 20f, rect.Size.Y - 2f);
        DrawGlyphBox(font, glyphRect, info.Glyph, accent, GlyphFont);
        bool active = _setup.Mode == info.Mode;
        if (active)
        {
            DrawRect(new Rect2(rect.End.X - 9f, rect.Position.Y + 4f, 6f, 6f), accent);
        }

        float textX = glyphRect.Position.X + glyphRect.Size.X + 5f;
        float textWidth = rect.End.X - textX - 12f;
        string label = $"{info.Title} · {info.Subtitle}";
        DrawString(
            font,
            new Vector2(textX, rect.Position.Y + 11f),
            RunUiFormat.FitSingleLine(font, label, textWidth, RowFont),
            HorizontalAlignment.Left,
            -1f,
            RowFont,
            active ? PsxMenuTheme.TextMain : (selected ? PsxMenuTheme.TextMain : PsxMenuTheme.TextDim));
    }

    private void DrawProfileRow(Font font, SetupRow row, bool selected, bool hover)
    {
        Rect2 rect = row.Rect;
        if (selected)
        {
            DrawRect(rect, RowSelected);
            DrawRect(rect, row.Kind == SetupRowKind.Difficulty ? PsxMenuTheme.TextDim : PsxMenuTheme.Cyan, false, 1f);
        }
        else if (hover)
        {
            DrawRect(rect, RowHover);
        }

        string text;
        Color color;
        switch (row.Kind)
        {
            case SetupRowKind.Nickname:
                if (_editingNickname)
                {
                    string shown = _nicknameBuffer.Length == 0 ? "…" : _nicknameBuffer;
                    text = $"Ник: {shown}_";
                    color = Yellow;
                    DrawRect(rect, Yellow, false, 1f);
                }
                else
                {
                    text = $"Ник: {_setup.Nickname}";
                    color = _setup.NicknameSuggestion is not null ? Yellow : PsxMenuTheme.TextMain;
                }

                break;

            case SetupRowKind.NicknameBonus:
                if (_setup.CanAcceptNicknameBonus)
                {
                    text = $"Бонус ника: {(_setup.AcceptNicknameBonus ? "ВКЛ" : "ВЫКЛ")}";
                    color = _setup.AcceptNicknameBonus ? PsxMenuTheme.Green : Yellow;
                }
                else
                {
                    text = "Бонус ника: —";
                    color = PsxMenuTheme.TextDisabled;
                }

                break;

            case SetupRowKind.Appearance:
                text = $"Внешность: {_appearanceTitle}";
                color = PsxMenuTheme.TextMain;
                break;

            case SetupRowKind.Difficulty:
                text = "Сложность: в планах";
                color = PsxMenuTheme.TextDim;
                break;

            default:
                text = string.Empty;
                color = PsxMenuTheme.TextDim;
                break;
        }

        float textX = rect.Position.X + 5f;
        float rightPad = row.Kind is SetupRowKind.Nickname or SetupRowKind.NicknameBonus or SetupRowKind.Appearance
            or SetupRowKind.Difficulty ? 15f : 4f;
        DrawString(
            font,
            new Vector2(textX, rect.Position.Y + 11f),
            RunUiFormat.FitSingleLine(font, text, rect.Size.X - 10f - rightPad, RowFont),
            HorizontalAlignment.Left,
            -1f,
            RowFont,
            color);

        if (row.Kind == SetupRowKind.Appearance)
        {
            DrawString(
                font,
                new Vector2(rect.End.X - 12f, rect.Position.Y + 11f),
                ">",
                HorizontalAlignment.Left,
                -1f,
                RowFont,
                PsxMenuTheme.Cyan);
        }
        else if (row.Kind == SetupRowKind.Difficulty)
        {
            DrawString(
                font,
                new Vector2(rect.End.X - 46f, rect.Position.Y + 11f),
                "СКОРО",
                HorizontalAlignment.Right,
                42f,
                7,
                PsxMenuTheme.TextDim);
        }
    }

    private void DrawActionRow(Font font, SetupRow row, string label, Color accent, bool selected, bool hover)
    {
        Rect2 rect = row.Rect;
        Color background = selected ? PsxMenuTheme.HoverBg : ButtonBackground;
        if (hover && !selected)
        {
            background = new Color(0.04f, 0.08f, 0.1f, 0.92f);
        }

        DrawRect(rect, background);
        DrawRect(rect, accent, false, selected ? 2f : 1f);
        DrawString(
            font,
            new Vector2(rect.Position.X, rect.Position.Y + 12f),
            label,
            HorizontalAlignment.Center,
            rect.Size.X,
            RowFont,
            selected || hover ? accent : PsxMenuTheme.TextMain);
    }

    private void DrawDetail(Font font, Rect2 area, List<SetupRow> rows)
    {
        DrawRect(area, DetailBackground);
        DrawRect(area, new Color(0f, 0.9f, 0.9f, 0.22f), false, 1f);
        if (_selectedRow < 0 || _selectedRow >= rows.Count)
        {
            return;
        }

        SetupRowKind kind = rows[_selectedRow].Kind;
        float x = area.Position.X + 10f;
        float width = area.Size.X - 20f;
        float bottom = area.Position.Y + area.Size.Y - 6f;
        if (kind == SetupRowKind.Profession)
        {
            DrawProfessionDetail(font, CharacterCreationCatalog.Get(rows[_selectedRow].Profession), area, x, width, bottom);
        }
        else if (kind is SetupRowKind.ModeDefault or SetupRowKind.ModeCreative)
        {
            NewGameModeInfo info = NewGameModeCatalog.Get(
                kind == SetupRowKind.ModeCreative ? NewGameMode.Creative : NewGameMode.Default);
            DrawModeDetail(font, info, area, x, width, bottom);
        }
        else if (kind == SetupRowKind.Nickname)
        {
            DrawNicknameDetail(font, area, x, width, bottom);
        }
        else if (kind == SetupRowKind.NicknameBonus)
        {
            DrawBonusDetail(font, area, x, width, bottom);
        }
        else if (kind == SetupRowKind.Appearance)
        {
            DrawAppearanceDetail(font, area, x, width, bottom);
        }
        else if (kind == SetupRowKind.Difficulty)
        {
            DrawDifficultyDetail(font, area, x, width, bottom);
        }
        else
        {
            DrawSummaryDetail(font, area, x, width, bottom);
        }
    }

    private void DrawProfessionDetail(
        Font font,
        ProfessionCreationInfo info,
        Rect2 area,
        float x,
        float width,
        float bottom)
    {
        Color accent = ParseColor(info.AccentHex, PsxMenuTheme.Cyan);
        float y = area.Position.Y + 20f;
        Rect2 glyphRect = new(area.Position.X + 10f, area.Position.Y + 6f, 34f, 30f);
        DrawGlyphBox(font, glyphRect, info.Glyph, accent, 15);
        float textX = glyphRect.Position.X + 42f;
        float textWidth = width - 42f;
        DrawString(
            font,
            new Vector2(textX, y),
            RunUiFormat.FitSingleLine(font, info.DisplayName, textWidth, DetailTitleFont),
            HorizontalAlignment.Left,
            -1f,
            DetailTitleFont,
            accent);
        y += 14f;
        DrawString(
            font,
            new Vector2(textX, y),
            RunUiFormat.FitSingleLine(font, info.Role, textWidth, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            PsxMenuTheme.TextMain);
        y = MathF.Max(y + 14f, area.Position.Y + 46f);

        y = DrawWrapped(font, $"«{info.Motto}»", x, y, width, SmallFont, PsxMenuTheme.TextDim, 2, anchorBottom: bottom);
        if (y < 0f)
        {
            return;
        }

        y += 2f;
        y = DrawWrapped(font, info.Description, x, y, width, BodyFont, PsxMenuTheme.TextMain, 3, anchorBottom: bottom);
        if (y < 0f)
        {
            return;
        }

        y += 4f;
        DrawString(font, new Vector2(x, y), "СТАРТОВЫЕ ПЛЮСЫ", HorizontalAlignment.Left, -1f, SectionFont, PsxMenuTheme.Green);
        y += 13f;
        y = DrawLabeledWrapped(font, "Навыки: ", string.Join(" · ", info.Skills), x, y, width, SmallFont,
            PsxMenuTheme.Cyan, PsxMenuTheme.TextMain, 2, bottom);
        if (y < 0f)
        {
            return;
        }

        y = DrawLabeledWrapped(font, "Стартовые перки: ", string.Join(", ", info.StartingPerks), x, y, width, SmallFont,
            PsxMenuTheme.Cyan, PsxMenuTheme.TextMain, 2, bottom);
        if (y < 0f)
        {
            return;
        }

        y = DrawLabeledWrapped(font, "Умения: ", string.Join(", ", info.Abilities), x, y, width, SmallFont,
            PsxMenuTheme.Cyan, PsxMenuTheme.TextMain, 2, bottom);
        if (y < 0f)
        {
            return;
        }

        y = DrawLabeledWrapped(font, "Рецепты: ", string.Join(", ", info.StartingRecipes), x, y, width, SmallFont,
            PsxMenuTheme.Cyan, PsxMenuTheme.TextMain, 2, bottom);
        if (y < 0f)
        {
            return;
        }

        y = DrawLabeledWrapped(font, "Набор: ", string.Join(", ", info.StartingKit), x, y, width, SmallFont,
            PsxMenuTheme.Cyan, PsxMenuTheme.TextDim, 3, bottom);
        if (y < 0f)
        {
            return;
        }

        y += 3f;
        DrawString(font, new Vector2(x, y), "КОМУ ПОДОЙДЁТ", HorizontalAlignment.Left, -1f, SectionFont, PsxMenuTheme.Green);
        y += 12f;
        for (int i = 0; i < info.Recommendations.Count; i++)
        {
            if (y > bottom - 12f)
            {
                break;
            }

            DrawString(
                font,
                new Vector2(x, y),
                RunUiFormat.FitSingleLine(font, "- " + info.Recommendations[i], width, SmallFont),
                HorizontalAlignment.Left,
                -1f,
                SmallFont,
                PsxMenuTheme.TextDim);
            y += 11f;
        }

        if (y <= bottom - 11f)
        {
            DrawString(
                font,
                new Vector2(x, y + 2f),
                $"Сложность освоения: {info.MasteryLabel}",
                HorizontalAlignment.Left,
                -1f,
                SmallFont,
                Yellow);
        }
    }

    private void DrawModeDetail(Font font, NewGameModeInfo info, Rect2 area, float x, float width, float bottom)
    {
        Color accent = ParseColor(info.AccentHex, PsxMenuTheme.Cyan);
        float y = area.Position.Y + 20f;
        Rect2 glyphRect = new(area.Position.X + 10f, area.Position.Y + 6f, 34f, 30f);
        DrawGlyphBox(font, glyphRect, info.Glyph, accent, 15);
        float textX = glyphRect.Position.X + 42f;
        float textWidth = width - 42f;
        DrawString(
            font,
            new Vector2(textX, y),
            RunUiFormat.FitSingleLine(font, info.Title, textWidth, DetailTitleFont),
            HorizontalAlignment.Left,
            -1f,
            DetailTitleFont,
            accent);
        y += 14f;
        DrawString(
            font,
            new Vector2(textX, y),
            RunUiFormat.FitSingleLine(font, info.Subtitle, textWidth, SmallFont),
            HorizontalAlignment.Left,
            -1f,
            SmallFont,
            PsxMenuTheme.TextMain);
        y = MathF.Max(y + 14f, area.Position.Y + 46f);
        y = DrawWrapped(font, info.Description, x, y, width, BodyFont, PsxMenuTheme.TextMain, 3, anchorBottom: bottom);
        if (y < 0f)
        {
            return;
        }

        y += 4f;
        DrawString(font, new Vector2(x, y), "ЧТО МЕНЯЕТСЯ", HorizontalAlignment.Left, -1f, SectionFont, PsxMenuTheme.Green);
        y += 13f;
        for (int i = 0; i < info.Consequences.Count; i++)
        {
            y = DrawWrapped(font, "- " + info.Consequences[i], x, y, width, SmallFont, PsxMenuTheme.TextMain, 2,
                anchorBottom: bottom);
            if (y < 0f)
            {
                return;
            }

            y += 1f;
        }

        if (!string.IsNullOrEmpty(info.Warning))
        {
            y += 4f;
            DrawWrapped(font, info.Warning, x, y, width, SmallFont, info.Mode == NewGameMode.Creative ? Orange : Yellow, 3,
                anchorBottom: bottom);
        }
    }

    private void DrawNicknameDetail(Font font, Rect2 area, float x, float width, float bottom)
    {
        float y = area.Position.Y + 20f;
        DrawString(font, new Vector2(x, y), "НИК ПИЛОТА", HorizontalAlignment.Left, -1f, DetailTitleFont, PsxMenuTheme.Green);
        y += 20f;
        string shown = _editingNickname
            ? (_nicknameBuffer.Length == 0 ? NicknameRules.DefaultNickname : _nicknameBuffer)
            : _setup.Nickname;
        DrawString(
            font,
            new Vector2(x, y),
            RunUiFormat.FitSingleLine(font, shown + (_editingNickname ? "_" : string.Empty), width, 15),
            HorizontalAlignment.Left,
            -1f,
            15,
            _editingNickname ? Yellow : PsxMenuTheme.Cyan);
        y += 17f;
        string rules = $"До {NicknameRules.MaxLength} символов: буквы, цифры, пробел, дефис, подчёркивание, точка, апостроф. Пустой ник станет «{NicknameRules.DefaultNickname}».";
        y = DrawWrapped(font, rules, x, y, width, SmallFont, PsxMenuTheme.TextDim, 3, anchorBottom: bottom);
        if (y < 0f)
        {
            return;
        }

        y = DrawWrapped(font, _editingNickname
            ? "Введите ник с клавиатуры. Enter — готово, Esc — отмена, Backspace — стереть."
            : "Enter или клик по строке — изменить ник.", x, y, width, SmallFont, PsxMenuTheme.TextMain, 2,
            anchorBottom: bottom);
        if (y < 0f)
        {
            return;
        }

        NicknameSuggestion? suggestion = _setup.NicknameSuggestion;
        y += 6f;
        if (suggestion is null)
        {
            DrawWrapped(font, "Обычный ник: особых предложений нет. Некоторые ники получают особое предложение профессий — но выбор всегда остаётся за игроком.",
                x, y, width, SmallFont, PsxMenuTheme.TextDim, 3, anchorBottom: bottom);
            return;
        }

        DrawString(font, new Vector2(x, y), "ОСОБОЕ ПРЕДЛОЖЕНИЕ", HorizontalAlignment.Left, -1f, SectionFont, Yellow);
        y += 13f;
        y = DrawWrapped(font, suggestion.Greeting, x, y, width, SmallFont, PsxMenuTheme.TextMain, 3, anchorBottom: bottom);
        if (y < 0f)
        {
            return;
        }

        var professionNames = new List<string>();
        for (int i = 0; i < suggestion.Professions.Count; i++)
        {
            professionNames.Add(CharacterCreationCatalog.Get(suggestion.Professions[i]).DisplayName);
        }

        y = DrawWrapped(font, "Предлагаются: " + string.Join(" или ", professionNames) +
            ". Профессия не выбирается автоматически — решаете вы.", x, y, width, SmallFont, Yellow, 3, anchorBottom: bottom);
        if (y < 0f)
        {
            return;
        }

        for (int i = 0; i < suggestion.Lines.Count; i++)
        {
            y = DrawWrapped(font, suggestion.Lines[i], x, y, width, SmallFont, PsxMenuTheme.TextDim, 2, anchorBottom: bottom);
            if (y < 0f)
            {
                return;
            }
        }

        y += 4f;
        DrawString(font, new Vector2(x, y), "БОНУСНЫЙ НАБОР", HorizontalAlignment.Left, -1f, SectionFont, PsxMenuTheme.Green);
        y += 12f;
        DrawWrapped(font, DescribeBonusCurrentProfession(suggestion), x, y, width, SmallFont,
            _setup.CanAcceptNicknameBonus ? Yellow : PsxMenuTheme.TextDim, 3, anchorBottom: bottom);
    }

    private void DrawBonusDetail(Font font, Rect2 area, float x, float width, float bottom)
    {
        float y = area.Position.Y + 20f;
        DrawString(font, new Vector2(x, y), "БОНУС ЗА НИК", HorizontalAlignment.Left, -1f, DetailTitleFont, PsxMenuTheme.Green);
        y += 20f;
        NicknameSuggestion? suggestion = _setup.NicknameSuggestion;
        if (suggestion is null)
        {
            DrawWrapped(font, "Для текущего ника особых бонусов нет. Бонус появляется только при особом предложении профессий и полностью по желанию игрока.",
                x, y, width, BodyFont, PsxMenuTheme.TextDim, 4, anchorBottom: bottom);
            return;
        }

        y = DrawWrapped(font, suggestion.Greeting, x, y, width, SmallFont, PsxMenuTheme.TextMain, 3, anchorBottom: bottom);
        if (y < 0f)
        {
            return;
        }

        y += 4f;
        if (!_setup.CanAcceptNicknameBonus)
        {
            y = DrawWrapped(font, "Чтобы принять бонус, выберите профессию Механик или Повар — предложение не выбирает её за вас.",
                x, y, width, SmallFont, Yellow, 3, anchorBottom: bottom);
            if (y < 0f)
            {
                return;
            }
        }

        DrawString(font, new Vector2(x, y + 2f), "СОСТАВ НАБОРА", HorizontalAlignment.Left, -1f, SectionFont, PsxMenuTheme.Green);
        y += 14f;
        IReadOnlyList<ProfessionItem> items = NicknameEasterEgg.BonusEquipmentFor(_setup.Profession);
        if (items.Count == 0)
        {
            DrawWrapped(font, "Для выбранной профессии отдельного набора нет: доступны Механик и Повар.",
                x, y, width, SmallFont, PsxMenuTheme.TextDim, 3, anchorBottom: bottom);
            return;
        }

        for (int i = 0; i < items.Count; i++)
        {
            ProfessionItem item = items[i];
            string name = ItemDefs.TryGet(item.ItemId, out ItemDef? def) ? def.Name : $"Предмет #{item.ItemId}";
            DrawString(
                font,
                new Vector2(x, y),
                RunUiFormat.FitSingleLine(font, $"- {name} ×{item.Count}", width, SmallFont),
                HorizontalAlignment.Left,
                -1f,
                SmallFont,
                PsxMenuTheme.TextMain);
            y += 11f;
        }

        y += 3f;
        DrawWrapped(font, _setup.AcceptNicknameBonus
            ? "Бонус включён — набор будет доступен при старте (выдача в инвентарь подключается отдельной фазой)."
            : "Бонус выключен. Enter или влево/вправо по строке «Бонус ника» включает его по желанию.",
            x, y, width, SmallFont, _setup.AcceptNicknameBonus ? Yellow : PsxMenuTheme.TextDim, 3,
            anchorBottom: bottom);
    }

    private void DrawAppearanceDetail(Font font, Rect2 area, float x, float width, float bottom)
    {
        float y = area.Position.Y + 20f;
        DrawString(font, new Vector2(x, y), "ВНЕШНОСТЬ ПИЛОТА", HorizontalAlignment.Left, -1f, DetailTitleFont, PsxMenuTheme.Green);
        y += 19f;
        y = DrawWrapped(font, $"Пресет: {_appearanceTitle}", x, y, width, BodyFont, PsxMenuTheme.Cyan, 2, anchorBottom: bottom);
        if (y < 0f)
        {
            return;
        }

        string[] lines = _appearanceDetails.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            y = DrawWrapped(font, lines[i], x, y, width, SmallFont, PsxMenuTheme.TextMain, 2, anchorBottom: bottom);
            if (y < 0f)
            {
                return;
            }
        }

        y += 6f;
        y = DrawWrapped(font, "Внешность хранится отдельно в профиле пилота (player_profile.json) и не сбрасывается при новой игре. Здесь меняются только профессия, режим и ник.",
            x, y, width, SmallFont, PsxMenuTheme.TextDim, 4, anchorBottom: bottom);
        if (y < 0f)
        {
            return;
        }

        DrawWrapped(font, "Enter или клик по строке — открыть редактор пилота и вернуться сюда.",
            x, y + 6f, width, SmallFont, PsxMenuTheme.Green, 2, anchorBottom: bottom);
    }

    private void DrawDifficultyDetail(Font font, Rect2 area, float x, float width, float bottom)
    {
        float y = area.Position.Y + 20f;
        DrawString(font, new Vector2(x, y), DifficultyCatalog.TeaserTitle, HorizontalAlignment.Left, -1f, DetailTitleFont, Yellow);
        y += 18f;
        y = DrawWrapped(font, DifficultyCatalog.TeaserText, x, y, width, SmallFont, Yellow, 4, anchorBottom: bottom);
        if (y < 0f)
        {
            return;
        }

        y += 4f;
        IReadOnlyList<PlannedDifficultyInfo> plans = DifficultyCatalog.All;
        for (int i = 0; i < plans.Count; i++)
        {
            PlannedDifficultyInfo info = plans[i];
            if (y > bottom - 24f)
            {
                break;
            }

            Color accent = ParseColor(info.AccentHex, PsxMenuTheme.TextDim);
            string header = $"{info.Title} · {info.Subtitle}";
            DrawString(
                font,
                new Vector2(x, y),
                RunUiFormat.FitSingleLine(font, header, width - 70f, SectionFont),
                HorizontalAlignment.Left,
                -1f,
                SectionFont,
                accent);
            DrawString(
                font,
                new Vector2(area.Position.X + area.Size.X - 72f, y),
                info.StatusLabel,
                HorizontalAlignment.Right,
                62f,
                8,
                PsxMenuTheme.TextDim);
            y += 10f;
            y = DrawWrapped(font, info.Description, x + 8f, y, width - 8f, SmallFont, PsxMenuTheme.TextDim, 1,
                anchorBottom: bottom);
            if (y < 0f)
            {
                break;
            }

            string effects = "План: " + string.Join(" · ", info.PlannedEffects);
            y = DrawWrapped(font, effects, x + 8f, y, width - 8f, SmallFont, PsxMenuTheme.TextDisabled, 1,
                anchorBottom: bottom);
            if (y < 0f)
            {
                break;
            }

            y += 3f;
        }
    }

    private void DrawSummaryDetail(Font font, Rect2 area, float x, float width, float bottom)
    {
        NewGameSummary summary = _setup.BuildSummary();
        float y = area.Position.Y + 20f;
        DrawString(font, new Vector2(x, y), "ИТОГОВАЯ СВОДКА", HorizontalAlignment.Left, -1f, DetailTitleFont, PsxMenuTheme.Green);
        y += 19f;
        const float LabelWidth = 92f;
        float valueX = x + LabelWidth;
        float valueWidth = width - LabelWidth;

        y = DrawSummaryPair(font, "Ник", summary.Nickname, x, valueX, valueWidth, y, bottom, PsxMenuTheme.Cyan);
        if (y < 0f)
        {
            return;
        }

        y = DrawSummaryPair(font, "Профессия", $"{summary.ProfessionTitle} · {summary.ProfessionRole}",
            x, valueX, valueWidth, y, bottom, ParseColor(_setup.ProfessionInfo.AccentHex, PsxMenuTheme.TextMain));
        if (y < 0f)
        {
            return;
        }

        y = DrawSummaryPair(font, "Режим", $"{summary.ModeTitle} · {summary.ModeSubtitle}",
            x, valueX, valueWidth, y, bottom, _setup.IsCreative ? Orange : PsxMenuTheme.TextMain);
        if (y < 0f)
        {
            return;
        }

        y = DrawSummaryPair(font, "Сложность", $"{summary.DifficultyTitle} · {summary.DifficultyStatus} (не влияет на игру)",
            x, valueX, valueWidth, y, bottom, PsxMenuTheme.TextDim);
        if (y < 0f)
        {
            return;
        }

        y = DrawSummaryPair(font, "Бонус ника", summary.BonusText, x, valueX, valueWidth, y, bottom,
            _setup.AcceptNicknameBonus ? Yellow : PsxMenuTheme.TextDim);
        if (y < 0f)
        {
            return;
        }

        y = DrawSummaryPair(font, "Внешность", _appearanceTitle, x, valueX, valueWidth, y, bottom, PsxMenuTheme.TextMain);
        if (y < 0f)
        {
            return;
        }

        if (!string.IsNullOrEmpty(summary.CreativeWarning))
        {
            y += 4f;
            y = DrawWrapped(font, summary.CreativeWarning, x, y, width, SmallFont, Orange, 3, anchorBottom: bottom);
            if (y < 0f)
            {
                return;
            }
        }

        if (y <= bottom - 24f)
        {
            DrawWrapped(font, "Enter на «НАЧАТЬ ИГРУ» — запустить новую игру с этими настройками. Прогресс и достижения обычного режима не пострадают: выбор сохраняется отдельно.",
                x, y + 6f, width, SmallFont, PsxMenuTheme.TextDim, 3, anchorBottom: bottom);
        }
    }

    private void DrawFooter(Font font, Rect2 panel)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        float baseline = panel.Position.Y + panel.Size.Y - HintsBaselineFromBottom;
        float width = right - left;
        if (_editingNickname)
        {
            DrawString(
                font,
                new Vector2(left, baseline),
                RunUiFormat.FitSingleLine(font, "Ввод ника: клавиатура · Backspace · Enter — готово · Esc — отмена", width, HintsFont),
                HorizontalAlignment.Left,
                -1f,
                HintsFont,
                Yellow);
            return;
        }

        if (_statusLeft > 0f && !string.IsNullOrEmpty(_statusText))
        {
            DrawString(
                font,
                new Vector2(left, baseline),
                RunUiFormat.FitSingleLine(font, _statusText, width, HintsFont),
                HorizontalAlignment.Left,
                -1f,
                HintsFont,
                Yellow);
            return;
        }

        string hints = Controls.Format("{up}{down} выбор · {left}{right} изменить · {confirm} применить · мышь/тач · {back} назад");
        DrawString(
            font,
            new Vector2(left, baseline),
            RunUiFormat.FitSingleLine(font, hints, width, HintsFont),
            HorizontalAlignment.Left,
            -1f,
            HintsFont,
            PsxMenuTheme.TextDim);
    }

    private void DrawGlyphBox(Font font, Rect2 rect, string glyph, Color accent, int fontSize)
    {
        DrawRect(rect, new Color(0.02f, 0.03f, 0.05f, 0.92f));
        DrawRect(rect, accent, false, 1f);
        Vector2 textSize = font.GetStringSize(glyph, HorizontalAlignment.Left, -1, fontSize);
        float tx = rect.Position.X + MathF.Max(0f, (rect.Size.X - textSize.X) * 0.5f);
        float ty = rect.Position.Y + (rect.Size.Y + textSize.Y * 0.5f) * 0.5f - 1f;
        DrawString(font, new Vector2(tx, ty), glyph, HorizontalAlignment.Left, -1f, fontSize, accent);
    }

    private float DrawLabeledWrapped(
        Font font,
        string label,
        string value,
        float x,
        float y,
        float width,
        int fontSize,
        Color labelColor,
        Color valueColor,
        int maxLines,
        float anchorBottom)
    {
        // Рисуем метку и значение вместе, перенося по словам; метка занимает первую строку.
        List<string> lines = WrapLines(font, label + value, width, fontSize, maxLines);
        if (lines.Count == 0)
        {
            return y;
        }

        for (int i = 0; i < lines.Count; i++)
        {
            if (y > anchorBottom - 10f)
            {
                return -1f;
            }

            float labelWidth = font.GetStringSize(label, HorizontalAlignment.Left, -1, fontSize).X;
            if (i == 0 && lines[i].StartsWith(label, StringComparison.Ordinal))
            {
                DrawString(font, new Vector2(x, y), label, HorizontalAlignment.Left, -1f, fontSize, labelColor);
                DrawString(
                    font,
                    new Vector2(x + labelWidth, y),
                    lines[i][label.Length..],
                    HorizontalAlignment.Left,
                    -1f,
                    fontSize,
                    valueColor);
            }
            else
            {
                DrawString(font, new Vector2(x, y), lines[i], HorizontalAlignment.Left, -1f, fontSize, valueColor);
            }

            y += 11f;
        }

        return y;
    }

    private float DrawSummaryPair(
        Font font,
        string label,
        string value,
        float labelX,
        float valueX,
        float valueWidth,
        float y,
        float bottom,
        Color valueColor)
    {
        if (y > bottom - 10f)
        {
            return -1f;
        }

        DrawString(font, new Vector2(labelX, y), label, HorizontalAlignment.Left, -1f, SmallFont, PsxMenuTheme.TextDim);
        List<string> lines = WrapLines(font, value, valueWidth, SmallFont, 2);
        for (int i = 0; i < lines.Count; i++)
        {
            if (y > bottom - 10f)
            {
                return -1f;
            }

            DrawString(font, new Vector2(valueX, y), lines[i], HorizontalAlignment.Left, -1f, SmallFont, valueColor);
            y += 11f;
        }

        return y + 2f;
    }

    private float DrawWrapped(
        Font font,
        string text,
        float x,
        float y,
        float width,
        int fontSize,
        Color color,
        int maxLines,
        float anchorBottom)
    {
        List<string> lines = WrapLines(font, text, width, fontSize, maxLines);
        for (int i = 0; i < lines.Count; i++)
        {
            if (y > anchorBottom - 10f)
            {
                return -1f;
            }

            DrawString(font, new Vector2(x, y), lines[i], HorizontalAlignment.Left, -1f, fontSize, color);
            y += fontSize + 2f;
        }

        return y;
    }

    private static List<string> WrapLines(Font font, string text, float maxWidth, int fontSize, int maxLines)
    {
        var lines = new List<string>();
        if (string.IsNullOrWhiteSpace(text) || maxWidth <= 0f || maxLines <= 0)
        {
            return lines;
        }

        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string current = string.Empty;
        for (int i = 0; i < words.Length; i++)
        {
            string word = words[i];
            string candidate = current.Length == 0 ? word : current + " " + word;
            if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1, fontSize).X <= maxWidth)
            {
                current = candidate;
                continue;
            }

            if (current.Length > 0)
            {
                lines.Add(current);
                if (lines.Count >= maxLines)
                {
                    return lines;
                }
            }

            current = word;
        }

        if (current.Length > 0 && lines.Count < maxLines)
        {
            lines.Add(current);
        }

        return lines;
    }

    private string DescribeBonusCurrentProfession(NicknameSuggestion suggestion)
    {
        IReadOnlyList<ProfessionItem> items = NicknameEasterEgg.BonusEquipmentFor(_setup.Profession);
        if (items.Count == 0)
        {
            var names = new List<string>();
            for (int i = 0; i < suggestion.Professions.Count; i++)
            {
                names.Add(CharacterCreationCatalog.Get(suggestion.Professions[i]).DisplayName);
            }

            return $"Выберите {string.Join(" или ", names)}, чтобы увидеть и принять бонусный набор.";
        }

        var parts = new List<string>();
        for (int i = 0; i < items.Count; i++)
        {
            ProfessionItem item = items[i];
            string name = ItemDefs.TryGet(item.ItemId, out ItemDef? def) ? def.Name : $"Предмет #{item.ItemId}";
            parts.Add($"{name} ×{item.Count}");
        }

        return (_setup.AcceptNicknameBonus ? "Принят: " : "Доступен (включается строкой «Бонус ника»): ") + string.Join(", ", parts);
    }

    private static Color ParseColor(string? hex, Color fallback)
        => string.IsNullOrEmpty(hex) ? fallback : PlayerProfileStore.ToGodotColor(hex, fallback);

    private static Vector2 GetTouchPosition(InputEvent @event) => @event switch
    {
        InputEventScreenTouch touch => touch.Position,
        InputEventScreenDrag drag => drag.Position,
        _ => Vector2.Zero,
    };
}
