using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Audio.Tts;
using DarkSpace.Core.UI;
using DarkSpace.UI.Input;
using DarkSpace.UI.Overlays;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Модальная PS1-панель «Расширенные настройки TTS»: категории озвучки (что озвучивать)
/// и назначение типа голоса/пресета каждой категории.
/// </summary>
/// <remarks>
/// <para>
/// Вся графика рисуется процедурно в <c>_Draw</c> шрифтом <see cref="ThemeDB.FallbackFont"/>
/// в палитре <see cref="PsxMenuTheme"/> на 640×480, без внешних ассетов. Панель открывается
/// с вкладки «ГОЛОС» <see cref="SettingsPanel"/> и по закрытии возвращает фокус на кнопку.
/// </para>
/// <para>
/// Управление: ↑/↓ или W/S — выбор категории; ←/→ или A/D — выбор поля (озвучка / тип голоса /
/// голос); Enter/Space/A — переключить значение; Esc/B, правый клик, кнопка «ЗАКРЫТЬ» — назад.
/// Мышь: клик по значению переключает его, колесо меняет категорию, тап/долгий тап — как клик/назад.
/// Изменения сразу пишутся в <c>SettingsStore.Current.Tts</c> и помечаются к сохранению.
/// </para>
/// </remarks>
public partial class TtsAdvancedPanel : Control, IUiHandTarget
{
    /// <summary>Пользователь запросил закрыть панель (Esc/B, правый клик, кнопка «ЗАКРЫТЬ»).</summary>
    [Signal]
    public delegate void CloseRequestedEventHandler();

    private const float PanelMargin = 16f;
    private const float BorderWidth = 2f;
    private const float InnerBorderInset = 4f;
    private const float HeaderPaddingX = 14f;
    private const float ContentLeftOffset = 14f;
    private const float TableHeaderOffset = 64f;
    private const float RowsTopOffset = 70f;
    private const float RowHeight = 21f;
    private const float RowInnerHeight = 20f;
    private const float NameWidth = 244f;
    private const float EnabledWidth = 74f;
    private const float ModeWidth = 112f;
    private const float VoiceWidth = 140f;
    private const float NameTextInset = 6f;
    private const float CellTextInset = 5f;
    private const float DetailsTopOffset = 288f;
    private const float FooterLineFromBottom = 34f;
    private const float CloseButtonWidth = 118f;
    private const float CloseButtonHeight = 20f;
    private const float CloseButtonRightGap = 14f;
    private const float CloseButtonBottomGap = 8f;

    private const int HeaderTitleFont = 17;
    private const int HeaderSubtitleFont = 10;
    private const int TableHeaderFont = 8;
    private const int RowFont = 10;
    private const int DetailsTitleFont = 12;
    private const int DetailsBodyFont = 10;
    private const int DetailsNoteFont = 9;
    private const int HintsFont = 9;
    private const int FieldCount = 3;

    private static readonly Color BackdropColor = new(0f, 0f, 0f, 0.78f);
    private static readonly Color PanelBackground = new(0.015f, 0.02f, 0.035f, 0.97f);
    private static readonly Color InnerBorderColor = new(0f, 0.9f, 0.9f, 0.3f);
    private static readonly Color HeaderLineColor = new(0.49f, 0.99f, 0f, 0.55f);
    private static readonly Color FooterLineColor = new(0.49f, 0.99f, 0f, 0.3f);
    private static readonly Color DividerColor = new(0f, 0.9f, 0.9f, 0.25f);
    private static readonly Color RowSelectedColor = new(0f, 0.9f, 0.9f, 0.12f);
    private static readonly Color RowHoverColor = new(0f, 0.9f, 0.9f, 0.06f);
    private static readonly Color CellHoverColor = new(0.49f, 0.99f, 0f, 0.1f);
    private static readonly Color CellSelectedBorder = new(0.49f, 0.99f, 0f, 0.85f);
    private static readonly Color FieldBackground = new(0.03f, 0.05f, 0.08f, 0.85f);
    private static readonly Color FieldBorder = new(0f, 0.9f, 0.9f, 0.32f);
    private static readonly Color Yellow = new(1f, 0.82f, 0.28f);
    private static readonly Color WarningColor = new(1f, 0.62f, 0.45f);
    private static readonly Color ButtonBackground = new(0.03f, 0.05f, 0.08f, 0.9f);

    private readonly PointerGestureTracker _touch = new();
    private readonly List<(string Id, string Label)> _systemVoices = new();
    private bool _open;
    private int _selectedRow;
    private int _selectedField;
    private int _hoverRow = -1;
    private int _hoverField = -1;
    private bool _closeHover;
    private ulong _openedFrame;

    /// <summary>
    /// Открыта ли панель логически (сразу после <c>Open</c>; во время портального закрытия
    /// <c>Visible</c> ещё может оставаться true до пика).
    /// </summary>
    public bool IsOpen => _open;

    /// <summary>Выбранная категория (для QA и тестов).</summary>
    public TtsCategory SelectedCategory
        => TtsCategoryCatalog.All[Math.Clamp(_selectedRow, 0, TtsCategoryCatalog.Count - 1)].Category;

    /// <summary>Выбранное поле: 0 — озвучка, 1 — тип голоса, 2 — голос/пресет.</summary>
    public int SelectedField => _selectedField;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseExited += () =>
        {
            if (_closeHover || _hoverRow >= 0 || _hoverField >= 0)
            {
                _closeHover = false;
                _hoverRow = -1;
                _hoverField = -1;
                QueueRedraw();
            }
        };
    }

    /// <summary>Открывает панель, обновляет список системных голосов и запускает портальный переход.</summary>
    public void Open()
    {
        SettingsStore.EnsureLoaded();
        _open = true;
        _selectedRow = 0;
        _selectedField = 0;
        _hoverRow = -1;
        _hoverField = -1;
        _closeHover = false;
        _openedFrame = Engine.GetProcessFrames();
        _touch.Reset();
        LoadSystemVoices();
        QueueRedraw();
        UiPortalTransition.Run(this, () =>
        {
            if (!_open)
            {
                return;
            }

            Visible = true;
            QueueRedraw();
        });
    }

    /// <summary>Закрывает панель с портальным переходом; сигнал <see cref="CloseRequested"/> не эмитится.</summary>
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

        _open = false;
        _touch.Reset();
        _hoverRow = -1;
        _hoverField = -1;
        _closeHover = false;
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

    /// <summary>Мгновенно скрывает панель без портального перехода (при закрытии родительских настроек).</summary>
    public void CloseImmediate()
    {
        _open = false;
        _touch.Reset();
        _hoverRow = -1;
        _hoverField = -1;
        _closeHover = false;
        Visible = false;
        UiPortalTransition.ReleaseFocusInside(this);
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_open || !Visible)
        {
            _touch.Reset();
            return;
        }

        if (_touch.Poll(PointerGestureTracker.NowMs) is { Kind: PointerGestureKind.LongPress })
        {
            RequestClose();
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || !Visible)
        {
            return;
        }

        if (@event is InputEventScreenTouch or InputEventScreenDrag)
        {
            HandleTouch(@event);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is not (InputEventKey or InputEventJoypadButton or InputEventJoypadMotion))
        {
            return;
        }

        // Событие, которым была нажата кнопка открытия, не должно сразу срабатывать в панели.
        if (Engine.GetProcessFrames() != _openedFrame && @event is not InputEventJoypadMotion)
        {
            HandleActionInput(@event);
        }

        GetViewport().SetInputAsHandled();
    }

    private void HandleTouch(InputEvent @event)
    {
        Vector2 local = PointerGestureTracker.ToLocal(this, GetTouchPosition(@event));
        PointerGestureEvent? gesture = _touch.ProcessTouch(@event, local, PointerGestureTracker.NowMs);
        if (gesture is not { Kind: PointerGestureKind.Tap } value)
        {
            return;
        }

        Vector2 point = new(value.X, value.Y);
        if (IsOnCloseButton(point, touch: true))
        {
            RequestClose();
            return;
        }

        if (HitTestCell(point, out int row, out int field))
        {
            _selectedRow = row;
            if (field >= 0)
            {
                _selectedField = field;
                CycleField(row, field, 1);
            }
            else
            {
                AudioDirector.PlayUi(UiCue.Click);
                QueueRedraw();
            }
        }
    }

    private static Vector2 GetTouchPosition(InputEvent @event) => @event switch
    {
        InputEventScreenTouch touch => touch.Position,
        InputEventScreenDrag drag => drag.Position,
        _ => Vector2.Zero,
    };

    private void HandleActionInput(InputEvent @event)
    {
        if (@event.IsActionPressed("ui_cancel"))
        {
            RequestClose();
            return;
        }

        if (@event.IsActionPressed("ui_up"))
        {
            MoveRow(-1);
            return;
        }

        if (@event.IsActionPressed("ui_down"))
        {
            MoveRow(1);
            return;
        }

        if (@event.IsActionPressed("ui_left"))
        {
            MoveField(-1);
            return;
        }

        if (@event.IsActionPressed("ui_right"))
        {
            MoveField(1);
            return;
        }

        if (@event.IsActionPressed("ui_accept"))
        {
            CycleField(_selectedRow, _selectedField, 1);
        }
    }

    private void RequestClose()
    {
        AudioDirector.PlayUi(UiCue.Back);
        EmitSignal(SignalName.CloseRequested);
    }

    private void MoveRow(int delta)
    {
        int count = TtsCategoryCatalog.Count;
        int next = Math.Clamp(_selectedRow + delta, 0, count - 1);
        if (next == _selectedRow)
        {
            return;
        }

        _selectedRow = next;
        AudioDirector.PlayUi(UiCue.Hover, -6f);
        QueueRedraw();
    }

    private void MoveField(int delta)
    {
        int next = ((_selectedField + delta) % FieldCount + FieldCount) % FieldCount;
        if (next == _selectedField)
        {
            return;
        }

        _selectedField = next;
        AudioDirector.PlayUi(UiCue.Hover, -6f);
        QueueRedraw();
    }

    private void CycleField(int row, int field, int direction)
    {
        if (row < 0 || row >= TtsCategoryCatalog.Count)
        {
            return;
        }

        TtsCategory category = TtsCategoryCatalog.All[row].Category;
        TtsSettings tts = SettingsStore.Current.Tts;
        TtsCategorySettings settings = tts.GetCategory(category);
        UiCue cue = UiCue.Click;
        bool changed;
        switch (field)
        {
            case 0:
                bool enabled = !settings.Enabled;
                settings.Enabled = enabled;
                cue = enabled ? UiCue.ToggleOn : UiCue.ToggleOff;
                changed = true;
                break;
            case 1:
                int modeCount = 4;
                int modeIndex = (((int)settings.VoiceMode + (direction >= 0 ? 1 : -1)) % modeCount + modeCount) % modeCount;
                settings.VoiceMode = (TtsVoiceMode)modeIndex;
                changed = true;
                break;
            case 2:
                changed = CycleVoice(tts, category, settings, direction);
                cue = changed ? UiCue.Click : UiCue.Denied;
                break;
            default:
                return;
        }

        if (!changed)
        {
            AudioDirector.PlayUi(cue);
            return;
        }

        SettingsPanel.ApplyTtsChange();
        AudioDirector.PlayUi(cue);
        QueueRedraw();
    }

    private bool CycleVoice(TtsSettings tts, TtsCategory category, TtsCategorySettings settings, int direction)
    {
        TtsMode effectiveMode = TtsCategoryResolver.ResolveMode(tts, category);
        if (effectiveMode == TtsMode.Alien)
        {
            if (!string.IsNullOrEmpty(settings.VoiceId))
            {
                settings.VoiceId = string.Empty;
                return true;
            }

            return false;
        }

        List<(string Id, string Label)> options = BuildVoiceOptions(effectiveMode, settings.VoiceId);
        int current = FindOptionIndex(options, settings.VoiceId);
        int next = ((current + (direction >= 0 ? 1 : -1)) % options.Count + options.Count) % options.Count;
        if (next == current)
        {
            return false;
        }

        settings.VoiceId = options[next].Id;
        return true;
    }

    private List<(string Id, string Label)> BuildVoiceOptions(TtsMode mode, string? currentId)
    {
        var options = new List<(string Id, string Label)>
        {
            (string.Empty, "Авто"),
        };

        if (mode == TtsMode.System)
        {
            for (int i = 0; i < _systemVoices.Count; i++)
            {
                options.Add(_systemVoices[i]);
            }
        }
        else
        {
            foreach (VoiceProfile profile in VoicePresetCatalog.All)
            {
                options.Add((profile.Id, profile.Name));
            }
        }

        string current = TtsCategorySettings.NormalizeVoiceId(currentId);
        if (current.Length > 0 && FindOptionIndex(options, current) < 0)
        {
            options.Add((current, current + " (нет в списке)"));
        }

        return options;
    }

    private static int FindOptionIndex(List<(string Id, string Label)> options, string? id)
    {
        string trimmed = TtsCategorySettings.NormalizeVoiceId(id);
        for (int i = 0; i < options.Count; i++)
        {
            if (string.Equals(options[i].Id, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return 0;
    }

    private void LoadSystemVoices()
    {
        _systemVoices.Clear();
        try
        {
            foreach (Godot.Collections.Dictionary voice in DisplayServer.TtsGetVoices())
            {
                string id = voice.TryGetValue("id", out Variant idValue) ? idValue.AsString() : string.Empty;
                if (id.Length == 0)
                {
                    continue;
                }

                string name = voice.TryGetValue("name", out Variant nameValue) ? nameValue.AsString() : string.Empty;
                string language = voice.TryGetValue("language", out Variant languageValue)
                    ? languageValue.AsString()
                    : string.Empty;
                string label = name.Length > 0 ? name : id;
                if (language.Length > 0)
                {
                    label += " · " + language;
                }

                _systemVoices.Add((id, label));
            }
        }
        catch (Exception)
        {
            // В headless и на части Linux системный TTS недоступен — остаётся «Авто по языку».
        }
    }

    /// <inheritdoc />
    public override void _GuiInput(InputEvent @event)
    {
        if (!_open || !Visible || PointerGestureTracker.IsEmulatedMouse(@event))
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            UpdateHover(motion.Position);
            return;
        }

        if (@event is not InputEventMouseButton mouse || !mouse.Pressed)
        {
            return;
        }

        if (mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            MoveRow(mouse.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
            AcceptEvent();
            return;
        }

        if (mouse.ButtonIndex == MouseButton.Right)
        {
            AcceptEvent();
            RequestClose();
            return;
        }

        if (mouse.ButtonIndex != MouseButton.Left)
        {
            return;
        }

        AcceptEvent();
        if (IsOnCloseButton(mouse.Position, touch: false))
        {
            RequestClose();
            return;
        }

        if (HitTestCell(mouse.Position, out int row, out int field))
        {
            _selectedRow = row;
            if (field >= 0)
            {
                _selectedField = field;
                CycleField(row, field, 1);
            }
            else
            {
                AudioDirector.PlayUi(UiCue.Click);
                QueueRedraw();
            }
        }
    }

    private void UpdateHover(Vector2 local)
    {
        int nextRow = -1;
        int nextField = -1;
        if (HitTestCell(local, out int row, out int field))
        {
            nextRow = row;
            nextField = field;
        }

        bool nextClose = IsOnCloseButton(local, touch: false);
        if (nextRow == _hoverRow && nextField == _hoverField && nextClose == _closeHover)
        {
            return;
        }

        _hoverRow = nextRow;
        _hoverField = nextField;
        _closeHover = nextClose;
        QueueRedraw();
    }

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_open || !Visible)
        {
            return false;
        }

        return IsOnCloseButton(localPosition, touch: false)
            || HitTestCell(localPosition, out _, out _);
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
        DrawTableHeader(font, panel);
        DrawRows(font, panel);
        DrawDetails(font, panel);
        DrawFooter(font, panel);
    }

    private void DrawHeader(Font font, Rect2 panel)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        DrawString(
            font,
            new Vector2(left, panel.Position.Y + 27f),
            "РАСШИРЕННЫЕ НАСТРОЙКИ TTS",
            HorizontalAlignment.Left,
            -1f,
            HeaderTitleFont,
            PsxMenuTheme.Green);
        DrawString(
            font,
            new Vector2(left, panel.Position.Y + 43f),
            "Что озвучивать и каким голосом · категории событий",
            HorizontalAlignment.Left,
            right - left,
            HeaderSubtitleFont,
            PsxMenuTheme.TextDim);
        DrawLine(
            new Vector2(left, panel.Position.Y + 51f),
            new Vector2(right, panel.Position.Y + 51f),
            HeaderLineColor,
            1f);
    }

    private void DrawTableHeader(Font font, Rect2 panel)
    {
        float left = panel.Position.X + ContentLeftOffset;
        float y = panel.Position.Y + TableHeaderOffset;
        DrawString(
            font,
            new Vector2(left + NameTextInset, y),
            "КАТЕГОРИЯ",
            HorizontalAlignment.Left,
            NameWidth - NameTextInset,
            TableHeaderFont,
            PsxMenuTheme.TextDim);
        DrawString(
            font,
            new Vector2(left + NameWidth, y),
            "ОЗВУЧКА",
            HorizontalAlignment.Center,
            EnabledWidth,
            TableHeaderFont,
            PsxMenuTheme.TextDim);
        DrawString(
            font,
            new Vector2(left + NameWidth + EnabledWidth, y),
            "ТИП ГОЛОСА",
            HorizontalAlignment.Center,
            ModeWidth,
            TableHeaderFont,
            PsxMenuTheme.TextDim);
        DrawString(
            font,
            new Vector2(left + NameWidth + EnabledWidth + ModeWidth, y),
            "ГОЛОС",
            HorizontalAlignment.Center,
            VoiceWidth,
            TableHeaderFont,
            PsxMenuTheme.TextDim);
    }

    private void DrawRows(Font font, Rect2 panel)
    {
        SettingsStore.EnsureLoaded();
        TtsSettings tts = SettingsStore.Current.Tts;
        for (int i = 0; i < TtsCategoryCatalog.Count; i++)
        {
            TtsCategoryInfo info = TtsCategoryCatalog.All[i];
            TtsCategorySettings settings = tts.GetCategory(info.Category);
            Rect2 rowRect = GetRowRect(panel, i);
            bool selected = i == _selectedRow;
            bool hovered = i == _hoverRow;

            if (selected)
            {
                DrawRect(rowRect, RowSelectedColor);
                DrawRect(new Rect2(rowRect.Position.X, rowRect.Position.Y, 2f, rowRect.Size.Y), PsxMenuTheme.Green);
            }
            else if (hovered)
            {
                DrawRect(rowRect, RowHoverColor);
            }

            DrawString(
                font,
                new Vector2(rowRect.Position.X + NameTextInset, rowRect.Position.Y + 14f),
                FitText(font, info.Title, RowFont, NameWidth - (NameTextInset * 2f)),
                HorizontalAlignment.Left,
                NameWidth - NameTextInset,
                RowFont,
                selected ? PsxMenuTheme.TextActive : PsxMenuTheme.TextMain);

            DrawCell(font, rowRect, 0, settings.Enabled ? "Вкл" : "Выкл",
                settings.Enabled ? PsxMenuTheme.Green : PsxMenuTheme.TextDim, selected, i);
            DrawCell(font, rowRect, 1, TtsCategoryCatalog.VoiceModeTitle(settings.VoiceMode),
                settings.VoiceMode == TtsVoiceMode.Auto ? PsxMenuTheme.TextMain : Yellow, selected, i);
            DrawCell(font, rowRect, 2, VoiceCellText(tts, info.Category, settings),
                string.IsNullOrEmpty(settings.VoiceId) ? PsxMenuTheme.TextDim : PsxMenuTheme.TextActive, selected, i);
        }
    }

    private void DrawCell(Font font, Rect2 rowRect, int field, string text, Color textColor, bool rowSelected, int row)
    {
        Rect2 cell = GetCellRect(rowRect, field);
        bool fieldSelected = rowSelected && field == _selectedField;
        bool fieldHover = row == _hoverRow && field == _hoverField;
        if (fieldSelected || fieldHover)
        {
            DrawRect(cell, fieldSelected ? RowSelectedColor : CellHoverColor);
        }

        DrawRect(cell, fieldSelected ? CellSelectedBorder : FieldBorder, false, 1f);
        DrawString(
            font,
            new Vector2(cell.Position.X, cell.Position.Y + 14f),
            FitText(font, text, RowFont, cell.Size.X - (CellTextInset * 2f)),
            HorizontalAlignment.Center,
            cell.Size.X,
            RowFont,
            fieldSelected ? PsxMenuTheme.TextActive : textColor);
    }

    private string VoiceCellText(TtsSettings tts, TtsCategory category, TtsCategorySettings settings)
    {
        TtsMode mode = TtsCategoryResolver.ResolveMode(tts, category);
        if (mode == TtsMode.Alien)
        {
            return "Голос расы";
        }

        string id = TtsCategorySettings.NormalizeVoiceId(settings.VoiceId);
        if (id.Length == 0)
        {
            return "Авто";
        }

        return VoiceLabel(mode, id);
    }

    private string VoiceLabel(TtsMode mode, string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return "Авто";
        }

        if (mode == TtsMode.Alien)
        {
            return "Голос расы";
        }

        string trimmed = id.Trim();
        if (mode == TtsMode.System)
        {
            for (int i = 0; i < _systemVoices.Count; i++)
            {
                if (string.Equals(_systemVoices[i].Id, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return _systemVoices[i].Label;
                }
            }

            return trimmed;
        }

        VoiceProfile? preset = VoicePresetCatalog.Find(trimmed);
        return preset is not null ? preset.Name : trimmed;
    }

    private void DrawDetails(Font font, Rect2 panel)
    {
        TtsCategoryInfo info = TtsCategoryCatalog.All[Math.Clamp(_selectedRow, 0, TtsCategoryCatalog.Count - 1)];
        TtsSettings tts = SettingsStore.Current.Tts;
        TtsCategorySettings settings = tts.GetCategory(info.Category);
        TtsVoiceRoute route = TtsCategoryResolver.Resolve(tts, info.Category);
        float left = panel.Position.X + HeaderPaddingX;
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        float top = panel.Position.Y + DetailsTopOffset;

        DrawLine(new Vector2(left, top), new Vector2(right, top), DividerColor, 1f);
        DrawString(
            font,
            new Vector2(left, top + 17f),
            info.Title,
            HorizontalAlignment.Left,
            right - left,
            DetailsTitleFont,
            PsxMenuTheme.Green);
        DrawMultilineString(
            font,
            new Vector2(left, top + 34f),
            info.Description,
            HorizontalAlignment.Left,
            right - left,
            DetailsBodyFont,
            2,
            PsxMenuTheme.TextMain);

        string modeText = settings.VoiceMode == TtsVoiceMode.Auto
            ? "Авто → " + GlobalModeTitle(tts.Mode)
            : TtsCategoryCatalog.VoiceModeTitle(settings.VoiceMode);
        string voiceText;
        if (route.Mode == TtsMode.Alien)
        {
            voiceText = "Голос расы";
        }
        else if (string.IsNullOrEmpty(settings.VoiceId))
        {
            voiceText = route.Mode == TtsMode.System
                ? "Авто по языку"
                : "Авто → " + VoiceLabel(route.Mode, route.VoiceId);
        }
        else
        {
            voiceText = VoiceLabel(route.Mode, settings.VoiceId);
        }

        string mapping = $"Тип: {modeText}  ·  Голос: {voiceText}";
        DrawString(
            font,
            new Vector2(left, top + 78f),
            FitText(font, mapping, DetailsBodyFont, right - left),
            HorizontalAlignment.Left,
            right - left,
            DetailsBodyFont,
            PsxMenuTheme.Cyan);

        string note;
        Color noteColor;
        if (!settings.Enabled)
        {
            note = "Категория выключена: события не озвучиваются и не показываются в субтитрах.";
            noteColor = WarningColor;
        }
        else if (info.Category == TtsCategory.FlightFlavor)
        {
            note = "Синхронизировано с «Только важное» на вкладке ГОЛОС (выкл — флейвор включён).";
            noteColor = PsxMenuTheme.TextDim;
        }
        else if (settings.VoiceMode != TtsVoiceMode.Auto)
        {
            note = "Тип голоса переопределён для этой категории; при недоступности — фолбэк на процедурный.";
            noteColor = PsxMenuTheme.TextDim;
        }
        else
        {
            note = "Тип голоса и голос наследуются из глобальных настроек вкладки ГОЛОС.";
            noteColor = PsxMenuTheme.TextDim;
        }

        DrawString(
            font,
            new Vector2(left, top + 98f),
            FitText(font, note, DetailsNoteFont, right - left),
            HorizontalAlignment.Left,
            right - left,
            DetailsNoteFont,
            noteColor);
    }

    private static string GlobalModeTitle(TtsMode mode) => mode switch
    {
        TtsMode.System => "Системный",
        TtsMode.Alien => "Инопланетный",
        _ => "Процедурный",
    };

    private void DrawFooter(Font font, Rect2 panel)
    {
        float left = panel.Position.X + HeaderPaddingX;
        float right = panel.Position.X + panel.Size.X - HeaderPaddingX;
        float footerLineY = panel.Position.Y + panel.Size.Y - FooterLineFromBottom;
        DrawLine(new Vector2(left, footerLineY), new Vector2(right, footerLineY), FooterLineColor, 1f);

        Rect2 closeButton = GetCloseButtonRect(panel);
        string hint = Controls.Format("{up}/{down} — категория · {left}/{right} — поле · {confirm} — изменить · {back} — назад");
        DrawString(
            font,
            new Vector2(left, panel.Position.Y + panel.Size.Y - 16f),
            FitText(font, hint, HintsFont, closeButton.Position.X - left - 10f),
            HorizontalAlignment.Left,
            closeButton.Position.X - left - 10f,
            HintsFont,
            PsxMenuTheme.TextDim);

        DrawRect(closeButton, _closeHover ? PsxMenuTheme.HoverBg : ButtonBackground);
        DrawRect(closeButton, _closeHover ? PsxMenuTheme.Green : PsxMenuTheme.Cyan, false, _closeHover ? 2f : 1f);
        DrawString(
            font,
            new Vector2(closeButton.Position.X, closeButton.Position.Y + 14f),
            "ЗАКРЫТЬ",
            HorizontalAlignment.Center,
            closeButton.Size.X,
            HintsFont + 1,
            _closeHover ? PsxMenuTheme.Green : PsxMenuTheme.Cyan);
    }

    private bool HitTestCell(Vector2 local, out int row, out int field)
    {
        row = -1;
        field = -1;
        Rect2 panel = GetPanelRect();
        if (!panel.HasPoint(local))
        {
            return false;
        }

        for (int i = 0; i < TtsCategoryCatalog.Count; i++)
        {
            Rect2 rowRect = GetRowRect(panel, i);
            if (!rowRect.HasPoint(local))
            {
                continue;
            }

            row = i;
            if (GetCellRect(rowRect, 0).HasPoint(local))
            {
                field = 0;
            }
            else if (GetCellRect(rowRect, 1).HasPoint(local))
            {
                field = 1;
            }
            else if (GetCellRect(rowRect, 2).HasPoint(local))
            {
                field = 2;
            }

            return true;
        }

        return false;
    }

    private bool IsOnCloseButton(Vector2 local, bool touch)
    {
        Rect2 rect = GetCloseButtonRect(GetPanelRect());
        return touch
            ? rect.ExpandToTouch().HasPoint(local)
            : rect.Grow(4f).HasPoint(local);
    }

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

    private static Rect2 GetRowRect(Rect2 panel, int row)
    {
        float left = panel.Position.X + ContentLeftOffset;
        float top = panel.Position.Y + RowsTopOffset + (row * RowHeight);
        float width = NameWidth + EnabledWidth + ModeWidth + VoiceWidth;
        return new Rect2(left, top, width, RowInnerHeight);
    }

    private static Rect2 GetCellRect(Rect2 rowRect, int field)
    {
        (float offset, float width) = field switch
        {
            0 => (NameWidth, EnabledWidth),
            1 => (NameWidth + EnabledWidth, ModeWidth),
            _ => (NameWidth + EnabledWidth + ModeWidth, VoiceWidth),
        };
        return new Rect2(rowRect.Position.X + offset + 2f, rowRect.Position.Y + 1f, width - 4f, rowRect.Size.Y - 2f);
    }

    private static Rect2 GetCloseButtonRect(Rect2 panel)
        => new(
            panel.Position.X + panel.Size.X - CloseButtonWidth - CloseButtonRightGap,
            panel.Position.Y + panel.Size.Y - CloseButtonHeight - CloseButtonBottomGap,
            CloseButtonWidth,
            CloseButtonHeight);

    private static string FitText(Font font, string text, int fontSize, float maxWidth)
    {
        if (maxWidth <= 0f || string.IsNullOrEmpty(text))
        {
            return text;
        }

        if (font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize).X <= maxWidth)
        {
            return text;
        }

        string trimmed = text;
        while (trimmed.Length > 1)
        {
            trimmed = trimmed[..^1];
            string candidate = trimmed.TrimEnd() + "…";
            if (font.GetStringSize(candidate, HorizontalAlignment.Left, -1f, fontSize).X <= maxWidth)
            {
                return candidate;
            }
        }

        return "…";
    }
}
