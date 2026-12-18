using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Diagnostics;
using DarkSpace.Core.Input;
using DarkSpace.Gameplay.Diagnostics;
using DarkSpace.UI.Input;
using DarkSpace.UI.Widgets;
using Godot;
using GodotFileAccess = Godot.FileAccess;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Полноэкранный PS1-оверлей диагностического журнала (640×480), открывается по <c>F3</c>.
/// </summary>
/// <remarks>
/// <para>
/// Оверлей живёт в собственном <see cref="CanvasLayer"/> поверх игровых слоёв, но под
/// <c>Ps1Overlay</c>. Пока он открыт, дерево ставится на паузу (кроме сети, где полёт
/// продолжается), ввод гасится <c>SetInputAsHandled</c>, а <see cref="InputContext.Pause"/>
/// не даёт полётным действиям сработать в фоне.
/// </para>
/// <para>
/// Вкладки категорий, фильтр уровня, поиск, прокрутка и действия «копировать/экспорт/система/
/// очистить» работают с клавиатуры, мыши, колеса, геймпада и касаний. Вся графика рисуется
/// процедурно в <see cref="_Draw"/> шрифтом <see cref="ThemeDB.FallbackFont"/>.
/// </para>
/// </remarks>
public partial class DiagnosticsOverlay : Control, IUiHandTarget
{
    /// <summary>Слой CanvasLayer: выше игровых HUD (1..40) и портала (90), ниже PS1 (100).</summary>
    public const int LayerIndex = 92;

    /// <summary>Максимум записей в выборке (совпадает с верхней ёмкостью журнала).</summary>
    public const int MaxVisibleEntries = DiagnosticJournal.MaxCapacity;

    private const string LayerName = "DiagnosticsLayer";
    private const string OverlayName = "DiagnosticsOverlay";
    private const int MaxSearchLength = 48;
    private const int VisibleRows = 11;
    private const float RowHeight = 28f;
    private const float ListTop = 84f;
    private const float ListLeft = 8f;
    private const float ListWidth = 620f;
    private const float ListHeight = VisibleRows * RowHeight;
    private const float ToastSeconds = 2.5f;
    private const float JoyNavCooldownSeconds = 0.22f;
    private const float JoyNavThreshold = 0.7f;

    private static readonly Color Backdrop = new(0.008f, 0.012f, 0.026f, 0.94f);
    private static readonly Color BorderColor = new(0.0f, 0.9f, 0.9f, 0.55f);
    private static readonly Color RowSelected = new(0.0f, 0.55f, 0.6f, 0.22f);
    private static readonly Color InfoColor = new(0.72f, 0.84f, 0.94f);
    private static readonly Color WarningColor = new(1.0f, 0.72f, 0.25f);
    private static readonly Color ErrorColor = new(1.0f, 0.38f, 0.34f);

    private static readonly DiagnosticCategory?[] CategoryOrder =
    {
        null,
        DiagnosticCategory.Game,
        DiagnosticCategory.Network,
        DiagnosticCategory.Save,
        DiagnosticCategory.Render,
        DiagnosticCategory.Events,
        DiagnosticCategory.Error,
    };

    private static readonly string[] CategoryLabels =
    {
        "ВСЁ",
        "ИГРА",
        "СЕТЬ",
        "СЕЙВ",
        "РЕНДЕР",
        "СОБЫТИЯ",
        "ОШИБКИ",
    };

    private readonly List<DiagnosticEntry> _view = new();
    private readonly IDiagnosticFileTarget _fileTarget = new GodotFileTarget();
    private readonly IDiagnosticClipboardTarget _clipboard = new GodotClipboardTarget();

    private bool _open;
    private bool _searchMode;
    private bool _pushedPause;
    private bool _pausedByOverlay;
    private bool _pausedBefore;
    private string _search = string.Empty;
    private DiagnosticCategory? _category;
    private DiagnosticLevel? _level;
    private int _selected;
    private int _scroll;
    private long _viewStamp = long.MinValue;
    private string _toast = string.Empty;
    private float _toastTimer;
    private float _joyNavCooldown;

    /// <summary>Единственный установленный экземпляр оверлея или <see langword="null"/>.</summary>
    public static DiagnosticsOverlay? Instance { get; private set; }

    /// <summary>
    /// Ставить ли дерево на паузу при открытии. Полёт в сети выставляет <see langword="false"/>,
    /// чтобы не останавливать получение снимков.
    /// </summary>
    public static bool PauseWorld { get; set; } = true;

    /// <summary>Открыт ли журнал сейчас.</summary>
    public static bool IsOpen => Instance is { _open: true };

    /// <summary>
    /// Гарантирует наличие оверлея в корне дерева и возвращает его.
    /// </summary>
    /// <param name="context">Любой узел в дереве (меню, полёт, хаб).</param>
    /// <returns>Существующий или только что созданный оверлей.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> равен <see langword="null"/>.</exception>
    public static DiagnosticsOverlay EnsureInstalled(Node context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (Instance is { } existing && GodotObject.IsInstanceValid(existing))
        {
            return existing;
        }

        Node? root = context.GetTree()?.Root;
        if (root is null)
        {
            throw new InvalidOperationException("Оверлей диагностики нельзя создать вне дерева Godot.");
        }

        var layer = new CanvasLayer
        {
            Name = LayerName,
            Layer = LayerIndex,
        };
        var overlay = new DiagnosticsOverlay { Name = OverlayName };
        layer.AddChild(overlay);
        Instance = overlay;
        // MainMenu._Ready ещё занят настройкой детей корня: откладываем вставку на ближайший кадр.
        root.CallDeferred(Node.MethodName.AddChild, layer);
        return overlay;
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        Instance = this;
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_open)
        {
            return;
        }

        float dt = (float)Math.Max(0.0, delta);
        _joyNavCooldown = Math.Max(0f, _joyNavCooldown - dt);
        if (_toastTimer > 0f)
        {
            _toastTimer = Math.Max(0f, _toastTimer - dt);
        }

        RefreshView(force: false);
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open)
        {
            if (@event is InputEventKey key && key.Pressed && !key.Echo && IsToggleKey(key))
            {
                Open();
                GetViewport()?.SetInputAsHandled();
            }

            return;
        }

        bool handled = false;
        switch (@event)
        {
            case InputEventKey key when key.Pressed && !key.Echo:
                HandleKey(key);
                handled = true;
                break;

            case InputEventMouseButton button:
                HandleMouseButton(button);
                handled = true;
                break;

            case InputEventMouseMotion:
                // Мышь в оверлее только для наведения/кликов: обзор камеры не крутим.
                handled = true;
                break;

            case InputEventJoypadButton joy when joy.Pressed:
                HandleJoyButton(joy.ButtonIndex);
                handled = true;
                break;

            case InputEventJoypadMotion motion:
                if (HandleJoyMotion(motion))
                {
                    handled = true;
                }

                break;

            case InputEventScreenTouch touch:
                if (touch.Pressed)
                {
                    HandlePointer(touch.Position);
                }

                handled = true;
                break;

            case InputEventScreenDrag:
                handled = true;
                break;
        }

        if (handled)
        {
            GetViewport()?.SetInputAsHandled();
        }
    }

    private static bool IsToggleKey(InputEventKey key)
    {
        Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        return code is Key.F3 or Key.F12;
    }

    /// <summary>
    /// Открывает журнал: пауза (если разрешена), пуш <see cref="InputContext.Pause"/>, звук и
    /// обновление выборки. Повторный вызов при открытом журнале — no-op.
    /// </summary>
    public void Open()
    {
        if (_open)
        {
            return;
        }

        _open = true;
        _searchMode = false;
        _selected = 0;
        _scroll = 0;
        _toast = string.Empty;
        _toastTimer = 0f;
        _joyNavCooldown = 0f;
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;

        _pausedBefore = GetTree().Paused;
        _pausedByOverlay = PauseWorld && !_pausedBefore;
        if (_pausedByOverlay)
        {
            GetTree().Paused = true;
        }

        _pushedPause = false;
        if (Controls.Instance is not null
            && Controls.Current is InputContext.Flight or InputContext.FlightLanding
                or InputContext.StationRoam or InputContext.ShipInterior or InputContext.PhotoMode)
        {
            Controls.Push(InputContext.Pause);
            _pushedPause = true;
        }

        DiagnosticsRuntime.Journal.Append(
            DiagnosticCategory.Game,
            DiagnosticLevel.Info,
            "Открыт диагностический журнал (F3).");
        RefreshView(force: true);
        AudioDirector.PlayUi(UiCue.PanelOpen, -4f);
        QueueRedraw();
    }

    /// <summary>
    /// Закрывает журнал: снимает паузу и контекст, если их ставил оверлей, пишет запись и звук.
    /// Повторный вызов при закрытом журнале — no-op.
    /// </summary>
    public void Close()
    {
        if (!_open)
        {
            return;
        }

        _open = false;
        _searchMode = false;
        _search = string.Empty;
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;

        if (_pushedPause && Controls.Instance is not null && Controls.In(InputContext.Pause))
        {
            Controls.Pop(InputContext.Pause);
        }

        _pushedPause = false;
        if (_pausedByOverlay)
        {
            GetTree().Paused = _pausedBefore;
            _pausedByOverlay = false;
        }

        DiagnosticsRuntime.Journal.Append(
            DiagnosticCategory.Game,
            DiagnosticLevel.Info,
            "Диагностический журнал закрыт.");
        AudioDirector.PlayUi(UiCue.PanelClose, -4f);
        QueueRedraw();
    }

    private void HandleKey(InputEventKey key)
    {
        Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;

        if (IsToggleKey(key))
        {
            Close();
            return;
        }

        if (_searchMode)
        {
            switch (code)
            {
                case Key.Escape:
                case Key.Enter:
                case Key.KpEnter:
                    _searchMode = false;
                    _search = string.Empty;
                    MarkViewDirty();
                    return;

                case Key.Backspace:
                    if (_search.Length > 0)
                    {
                        _search = _search[..^1];
                        MarkViewDirty();
                    }

                    return;

                case Key.Up:
                    MoveSelection(-1);
                    return;

                case Key.Down:
                    MoveSelection(1);
                    return;

                case Key.Pageup:
                    MoveSelection(-VisibleRows);
                    return;

                case Key.Pagedown:
                    MoveSelection(VisibleRows);
                    return;

                case Key.Home:
                    _selected = 0;
                    EnsureSelectionVisible();
                    return;

                case Key.End:
                    _selected = Math.Max(0, _view.Count - 1);
                    EnsureSelectionVisible();
                    return;
            }

            long unicode = key.Unicode;
            if (unicode >= 32 && unicode != 127 && _search.Length < MaxSearchLength)
            {
                char c = (char)unicode;
                if (!char.IsControl(c))
                {
                    _search += c;
                    MarkViewDirty();
                }
            }

            return;
        }

        switch (code)
        {
            case Key.Escape:
                Close();
                return;

            case Key.Up:
                MoveSelection(-1);
                return;

            case Key.Down:
                MoveSelection(1);
                return;

            case Key.Pageup:
                MoveSelection(-VisibleRows);
                return;

            case Key.Pagedown:
                MoveSelection(VisibleRows);
                return;

            case Key.Home:
                _selected = 0;
                EnsureSelectionVisible();
                return;

            case Key.End:
                _selected = Math.Max(0, _view.Count - 1);
                EnsureSelectionVisible();
                return;

            case Key.Left:
            case Key.Q:
                CycleCategory(-1);
                return;

            case Key.Right:
                CycleCategory(1);
                return;

            case Key.Tab:
                CycleCategory(key.ShiftPressed ? -1 : 1);
                return;

            case Key.Slash:
            case Key.KpDivide:
                _searchMode = true;
                return;

            case Key.L:
                CycleLevel();
                return;

            case Key.C:
                CopyJournal();
                return;

            case Key.E:
                ExportJournal();
                return;

            case Key.I:
                RecordSystemInfo();
                return;

            case Key.Delete:
                ClearJournal();
                return;
        }
    }

    private void HandleMouseButton(InputEventMouseButton button)
    {
        if (!button.Pressed)
        {
            return;
        }

        switch (button.ButtonIndex)
        {
            case MouseButton.WheelUp:
                MoveSelection(-3);
                return;

            case MouseButton.WheelDown:
                MoveSelection(3);
                return;

            case MouseButton.Left:
                HandlePointer(button.Position);
                return;
        }
    }

    private void HandlePointer(Vector2 position)
    {
        if (position.Y >= ListTop && position.Y < ListTop + ListHeight
            && position.X >= ListLeft && position.X < ListLeft + ListWidth)
        {
            int row = (int)((position.Y - ListTop) / RowHeight);
            int index = _scroll + row;
            if (index >= 0 && index < _view.Count)
            {
                _selected = index;
                EnsureSelectionVisible();
            }

            return;
        }

        for (int i = 0; i < CategoryOrder.Length; i++)
        {
            if (TabRect(i).HasPoint(position))
            {
                _category = CategoryOrder[i];
                _selected = 0;
                _scroll = 0;
                MarkViewDirty();
                AudioDirector.PlayUi(UiCue.Hover, -8f);
                return;
            }
        }

        if (LevelRect().HasPoint(position))
        {
            CycleLevel();
            return;
        }

        if (SearchRect().HasPoint(position))
        {
            _searchMode = true;
            return;
        }

        for (int i = 0; i < 5; i++)
        {
            if (!ButtonRect(i).HasPoint(position))
            {
                continue;
            }

            switch (i)
            {
                case 0:
                    CopyJournal();
                    return;
                case 1:
                    ExportJournal();
                    return;
                case 2:
                    RecordSystemInfo();
                    return;
                case 3:
                    ClearJournal();
                    return;
                default:
                    Close();
                    return;
            }
        }
    }

    private void HandleJoyButton(JoyButton button)
    {
        switch (button)
        {
            case JoyButton.DpadUp:
                MoveSelection(-1);
                break;
            case JoyButton.DpadDown:
                MoveSelection(1);
                break;
            case JoyButton.DpadLeft:
            case JoyButton.LeftShoulder:
                CycleCategory(-1);
                break;
            case JoyButton.DpadRight:
            case JoyButton.RightShoulder:
                CycleCategory(1);
                break;
            case JoyButton.Y:
                CopyJournal();
                break;
            case JoyButton.X:
                ExportJournal();
                break;
            case JoyButton.A:
                _searchMode = true;
                break;
            case JoyButton.B:
            case JoyButton.Back:
            case JoyButton.Start:
                Close();
                break;
        }
    }

    private bool HandleJoyMotion(InputEventJoypadMotion motion)
    {
        if (motion.Axis is not (JoyAxis.LeftY or JoyAxis.RightY))
        {
            return false;
        }

        if (Math.Abs(motion.AxisValue) < JoyNavThreshold || _joyNavCooldown > 0f)
        {
            return false;
        }

        _joyNavCooldown = JoyNavCooldownSeconds;
        MoveSelection(motion.AxisValue > 0f ? 1 : -1);
        return true;
    }

    private void MoveSelection(int delta)
    {
        if (_view.Count == 0)
        {
            return;
        }

        _selected = Math.Clamp(_selected + delta, 0, _view.Count - 1);
        EnsureSelectionVisible();
        AudioDirector.PlayUi(UiCue.Hover, -10f);
    }

    private void EnsureSelectionVisible()
    {
        if (_view.Count == 0)
        {
            _selected = 0;
            _scroll = 0;
            return;
        }

        _selected = Math.Clamp(_selected, 0, _view.Count - 1);
        int maxScroll = Math.Max(0, _view.Count - VisibleRows);
        if (_selected < _scroll)
        {
            _scroll = _selected;
        }
        else if (_selected >= _scroll + VisibleRows)
        {
            _scroll = _selected - VisibleRows + 1;
        }

        _scroll = Math.Clamp(_scroll, 0, maxScroll);
    }

    private void CycleCategory(int direction)
    {
        int current = 0;
        for (int i = 0; i < CategoryOrder.Length; i++)
        {
            if (CategoryOrder[i] == _category)
            {
                current = i;
                break;
            }
        }

        int next = (current + direction + CategoryOrder.Length) % CategoryOrder.Length;
        _category = CategoryOrder[next];
        _selected = 0;
        _scroll = 0;
        MarkViewDirty();
        AudioDirector.PlayUi(UiCue.Hover, -8f);
    }

    private void CycleLevel()
    {
        _level = _level switch
        {
            null => DiagnosticLevel.Info,
            DiagnosticLevel.Info => DiagnosticLevel.Warning,
            DiagnosticLevel.Warning => DiagnosticLevel.Error,
            _ => null,
        };
        _selected = 0;
        _scroll = 0;
        MarkViewDirty();
        AudioDirector.PlayUi(UiCue.ToggleOn, -8f);
    }

    private void MarkViewDirty()
    {
        _viewStamp = long.MinValue;
        RefreshView(force: true);
    }

    private void RefreshView(bool force)
    {
        DiagnosticJournal journal = DiagnosticsRuntime.Journal;
        long stamp = journal.TotalAppended * 397L
            + journal.DroppedCount
            + (long)(_category ?? (DiagnosticCategory)(-1)) * 7L
            + (long)(_level ?? (DiagnosticLevel)(-1)) * 131L
            + _search.GetHashCode(StringComparison.Ordinal);
        if (!force && stamp == _viewStamp)
        {
            return;
        }

        _viewStamp = stamp;
        _view.Clear();
        IReadOnlyList<DiagnosticEntry> entries = journal.Query(new DiagnosticQuery
        {
            Category = _category,
            MinLevel = _level,
            Search = _search,
            Limit = MaxVisibleEntries,
        });

        for (int i = 0; i < entries.Count; i++)
        {
            _view.Add(entries[i]);
        }

        EnsureSelectionVisible();
    }

    private void CopyJournal()
    {
        IReadOnlyList<DiagnosticEntry> entries = DiagnosticsRuntime.Journal.Snapshot();
        if (DiagnosticFormatter.TryCopy(entries, _clipboard, out string? error))
        {
            ShowToast("ЖУРНАЛ СКОПИРОВАН В БУФЕР");
            AudioDirector.PlayUi(UiCue.Confirm, -4f);
            return;
        }

        ShowToast("НЕ УДАЛОСЬ СКОПИРОВАТЬ: " + (error ?? "буфер недоступен").ToUpperInvariant());
        AudioDirector.PlayUi(UiCue.Denied, -4f);
    }

    private void ExportJournal()
    {
        IReadOnlyList<DiagnosticEntry> entries = DiagnosticsRuntime.Journal.Snapshot();
        long dropped = DiagnosticsRuntime.Journal.DroppedCount;
        DiagnosticExportResult text = DiagnosticFormatter.Export(
            entries, _fileTarget, DiagnosticExportFormat.Text, droppedCount: dropped);
        if (!text.Success)
        {
            ShowToast("ЭКСПОРТ НЕ УДАЛСЯ: " + (text.Error ?? "ошибка").ToUpperInvariant());
            AudioDirector.PlayUi(UiCue.Denied, -4f);
            return;
        }

        string baseName = System.IO.Path.GetFileNameWithoutExtension(text.FileName);
        DiagnosticExportResult json = DiagnosticFormatter.Export(
            entries, _fileTarget, DiagnosticExportFormat.Json, baseName, dropped);
        ShowToast(json.Success
            ? "ЭКСПОРТ: user://" + text.FileName + " + .json"
            : "ЭКСПОРТ: user://" + text.FileName + " (JSON не записан)");
        AudioDirector.PlayUi(UiCue.Confirm, -4f);
    }

    private void RecordSystemInfo()
    {
        DiagnosticsRuntime.RecordSystemInfo();
        ShowToast("СИСТЕМНАЯ ИНФОРМАЦИЯ ДОБАВЛЕНА В ЖУРНАЛ");
        AudioDirector.PlayUi(UiCue.ToggleOn, -4f);
        MarkViewDirty();
    }

    private void ClearJournal()
    {
        DiagnosticsRuntime.Journal.Clear();
        DiagnosticsRuntime.Journal.Append(
            DiagnosticCategory.Game,
            DiagnosticLevel.Info,
            "Журнал очищен игроком.");
        _selected = 0;
        _scroll = 0;
        MarkViewDirty();
        ShowToast("ЖУРНАЛ ОЧИЩЕН");
        AudioDirector.PlayUi(UiCue.ToggleOff, -4f);
    }

    private void ShowToast(string message)
    {
        _toast = message;
        _toastTimer = ToastSeconds;
        QueueRedraw();
    }

    private static Rect2 TabRect(int index) => new(8f + (index * 88f), 42f, 86f, 17f);

    private static Rect2 LevelRect() => new(8f, 62f, 150f, 16f);

    private static Rect2 SearchRect() => new(162f, 62f, 470f, 16f);

    private static Rect2 ButtonRect(int index) => new(8f + (index * 124f), 426f, 122f, 18f);

    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_open || !Visible)
        {
            return false;
        }

        if (localPosition.Y >= ListTop && localPosition.Y < ListTop + ListHeight
            && localPosition.X >= ListLeft && localPosition.X < ListLeft + ListWidth)
        {
            return true;
        }

        for (int i = 0; i < CategoryOrder.Length; i++)
        {
            if (TabRect(i).HasPoint(localPosition))
            {
                return true;
            }
        }

        if (LevelRect().HasPoint(localPosition) || SearchRect().HasPoint(localPosition))
        {
            return true;
        }

        for (int i = 0; i < 5; i++)
        {
            if (ButtonRect(i).HasPoint(localPosition))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_open)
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

        DrawRect(new Rect2(Vector2.Zero, size), Backdrop);
        DrawRect(new Rect2(2f, 2f, size.X - 4f, size.Y - 4f), BorderColor, filled: false, width: 1f);

        DiagnosticJournal journal = DiagnosticsRuntime.Journal;
        DrawString(font, new Vector2(8f, 18f), "ДИАГНОСТИЧЕСКИЙ ЖУРНАЛ",
            HorizontalAlignment.Left, -1f, 13, PsxMenuTheme.Green);
        DrawString(font, new Vector2(size.X - 168f, 17f), "F3 / F12 · Esc — закрыть",
            HorizontalAlignment.Right, 160f, 8, PsxMenuTheme.TextDim);

        string counters = string.Create(
            CultureInfo.InvariantCulture,
            $"ВСЕГО {journal.Count} · INFO {journal.CountOf(DiagnosticLevel.Info)}"
            + $" · WARN {journal.CountOf(DiagnosticLevel.Warning)}"
            + $" · ERR {journal.CountOf(DiagnosticLevel.Error)}"
            + $" · ВЫТЕСНЕНО {journal.DroppedCount}"
            + $" · ПОКАЗАНО {_view.Count}");
        DrawString(font, new Vector2(8f, 34f), counters,
            HorizontalAlignment.Left, -1f, 8, PsxMenuTheme.TextDim);

        DrawTabs(font);
        DrawFilters(font);
        DrawEntries(font);
        DrawFooter(font, size);
    }

    private void DrawTabs(Font font)
    {
        for (int i = 0; i < CategoryLabels.Length; i++)
        {
            Rect2 rect = TabRect(i);
            bool active = CategoryOrder[i] == _category;
            DrawRect(rect, active
                ? new Color(0.0f, 0.45f, 0.4f, 0.55f)
                : new Color(0.02f, 0.04f, 0.06f, 0.75f));
            DrawRect(rect, active ? PsxMenuTheme.Green : BorderColor, filled: false, width: 1f);
            DrawString(font, new Vector2(rect.Position.X + 5f, rect.Position.Y + 12f),
                CategoryLabels[i], HorizontalAlignment.Left, -1f, 8,
                active ? PsxMenuTheme.Green : PsxMenuTheme.TextMain);
        }
    }

    private void DrawFilters(Font font)
    {
        Rect2 level = LevelRect();
        DrawRect(level, new Color(0.02f, 0.04f, 0.06f, 0.75f));
        DrawRect(level, BorderColor, filled: false, width: 1f);
        string levelText = _level switch
        {
            DiagnosticLevel.Info => "УРОВЕНЬ: INFO+  [L]",
            DiagnosticLevel.Warning => "УРОВЕНЬ: WARN+  [L]",
            DiagnosticLevel.Error => "УРОВЕНЬ: ERR  [L]",
            _ => "УРОВЕНЬ: ВСЕ  [L]",
        };
        DrawString(font, new Vector2(level.Position.X + 5f, level.Position.Y + 12f),
            levelText, HorizontalAlignment.Left, -1f, 8, PsxMenuTheme.TextMain);

        Rect2 search = SearchRect();
        DrawRect(search, new Color(0.02f, 0.04f, 0.06f, 0.75f));
        DrawRect(search, _searchMode ? PsxMenuTheme.Green : BorderColor, filled: false, width: 1f);
        string searchText = _searchMode
            ? "ПОИСК: " + _search + "_"
            : _search.Length > 0
                ? "ПОИСК: " + _search + "  [/] изменить"
                : "ПОИСК: [/]";
        DrawString(font, new Vector2(search.Position.X + 5f, search.Position.Y + 12f),
            Fit(font, searchText, search.Size.X - 8f, 8),
            HorizontalAlignment.Left, -1f, 8,
            _searchMode ? PsxMenuTheme.Green : PsxMenuTheme.TextDim);
    }

    private void DrawEntries(Font font)
    {
        DrawRect(new Rect2(ListLeft, ListTop, ListWidth, ListHeight),
            new Color(0.01f, 0.02f, 0.035f, 0.8f));
        DrawRect(new Rect2(ListLeft, ListTop, ListWidth, ListHeight), BorderColor, filled: false, width: 1f);

        if (_view.Count == 0)
        {
            DrawString(font, new Vector2(ListLeft + 10f, ListTop + 18f),
                "Записей нет. Фильтр слишком узкий или журнал пуст.",
                HorizontalAlignment.Left, -1f, 8, PsxMenuTheme.TextDim);
            return;
        }

        int last = Math.Min(_view.Count, _scroll + VisibleRows);
        for (int i = _scroll; i < last; i++)
        {
            DiagnosticEntry entry = _view[i];
            float rowTop = ListTop + ((i - _scroll) * RowHeight);
            var row = new Rect2(ListLeft + 1f, rowTop + 1f, ListWidth - 2f, RowHeight - 2f);
            if (i == _selected)
            {
                DrawRect(row, RowSelected);
                DrawRect(row, PsxMenuTheme.Cyan, filled: false, width: 1f);
            }

            Color levelColor = entry.Level switch
            {
                DiagnosticLevel.Warning => WarningColor,
                DiagnosticLevel.Error => ErrorColor,
                _ => InfoColor,
            };

            string head = "[" + DiagnosticTitles.FormatTime(entry.TimeSeconds) + "] "
                + DiagnosticTitles.LevelShort(entry.Level) + " "
                + DiagnosticTitles.CategoryShort(entry.Category);
            DrawString(font, new Vector2(ListLeft + 5f, rowTop + 11f), head,
                HorizontalAlignment.Left, -1f, 8, levelColor);
            DrawString(font, new Vector2(ListLeft + 128f, rowTop + 11f),
                Fit(font, entry.Message, ListWidth - 136f, 8),
                HorizontalAlignment.Left, -1f, 8, PsxMenuTheme.TextMain);

            string detail = BuildDetail(entry);
            DrawString(font, new Vector2(ListLeft + 5f, rowTop + 22f),
                Fit(font, detail, ListWidth - 10f, 7),
                HorizontalAlignment.Left, -1f, 7, PsxMenuTheme.TextDim);
        }

        int maxScroll = Math.Max(0, _view.Count - VisibleRows);
        if (maxScroll > 0)
        {
            float trackX = ListLeft + ListWidth - 4f;
            DrawRect(new Rect2(trackX, ListTop + 2f, 2f, ListHeight - 4f),
                new Color(0.2f, 0.3f, 0.35f, 0.5f));
            float thumbHeight = Math.Max(12f, (ListHeight - 4f) * VisibleRows / _view.Count);
            float thumbY = ListTop + 2f
                + ((ListHeight - 4f - thumbHeight) * _scroll / maxScroll);
            DrawRect(new Rect2(trackX, thumbY, 2f, thumbHeight), PsxMenuTheme.Cyan);
        }
    }

    private static string BuildDetail(DiagnosticEntry entry)
    {
        var builder = new StringBuilder(96);
        string coordinates = entry.Coordinates.ToDisplayText();
        if (coordinates.Length > 0)
        {
            builder.Append(coordinates);
        }

        int fields = 0;
        for (int i = 0; i < entry.Context.Count && fields < 6; i++)
        {
            if (builder.Length > 0)
            {
                builder.Append(" · ");
            }

            builder.Append(entry.Context[i].Key).Append('=').Append(entry.Context[i].Value);
            fields++;
        }

        if (!string.IsNullOrWhiteSpace(entry.Exception))
        {
            if (builder.Length > 0)
            {
                builder.Append(" · ");
            }

            builder.Append("ИСКЛ: ").Append(DiagnosticMasking.Mask(entry.Exception, 120));
        }

        return builder.Length == 0 ? "—" : builder.ToString();
    }

    private void DrawFooter(Font font, Vector2 size)
    {
        if (_toastTimer > 0f && _toast.Length > 0)
        {
            DrawString(font, new Vector2(8f, 414f), Fit(font, _toast, size.X - 16f, 8),
                HorizontalAlignment.Left, -1f, 8, PsxMenuTheme.Green);
        }

        string[] labels =
        {
            "КОПИРОВАТЬ [C]",
            "ЭКСПОРТ [E]",
            "СИСТЕМА [I]",
            "ОЧИСТИТЬ [Del]",
            "ЗАКРЫТЬ [Esc]",
        };

        for (int i = 0; i < labels.Length; i++)
        {
            Rect2 rect = ButtonRect(i);
            DrawRect(rect, new Color(0.02f, 0.04f, 0.06f, 0.82f));
            DrawRect(rect, i == labels.Length - 1 ? PsxMenuTheme.Cyan : BorderColor,
                filled: false, width: 1f);
            DrawString(font, new Vector2(rect.Position.X + 6f, rect.Position.Y + 12f),
                Fit(font, labels[i], rect.Size.X - 10f, 8),
                HorizontalAlignment.Left, -1f, 8, PsxMenuTheme.TextMain);
        }

        DrawString(font, new Vector2(8f, 455f),
            "↑↓ PgUp/PgDn — записи · ←→/Tab/LB/RB — категории · колесо/стик — прокрутка",
            HorizontalAlignment.Left, size.X - 16f, 7, PsxMenuTheme.TextDim);
        DrawString(font, new Vector2(8f, 468f),
            "ЛКМ/тап — выбор · / — поиск · L — уровень · геймпад: Y копия, X экспорт, B выход",
            HorizontalAlignment.Left, size.X - 16f, 7, PsxMenuTheme.TextDim);
    }

    private static string Fit(Font font, string text, float maxWidth, int fontSize)
    {
        if (text.Length == 0 || maxWidth <= 0f)
        {
            return string.Empty;
        }

        if (font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize).X <= maxWidth)
        {
            return text;
        }

        int low = 1;
        int high = text.Length;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            float width = font.GetStringSize(
                text[..middle], HorizontalAlignment.Left, -1f, fontSize).X;
            if (width <= maxWidth)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return text[..Math.Max(1, low)] + "…";
    }

    private sealed class GodotFileTarget : IDiagnosticFileTarget
    {
        private const string UserPrefix = "user://";

        public bool Exists(string fileName) => GodotFileAccess.FileExists(UserPrefix + fileName);

        public bool TryWrite(string fileName, string content, out string? error)
        {
            try
            {
                using GodotFileAccess? file = GodotFileAccess.Open(
                    UserPrefix + fileName, GodotFileAccess.ModeFlags.Write);
                if (file is null)
                {
                    error = GodotFileAccess.GetOpenError().ToString();
                    return false;
                }

                file.StoreString(content);
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }

    private sealed class GodotClipboardTarget : IDiagnosticClipboardTarget
    {
        public bool TrySetText(string text, out string? error)
        {
            if (string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
            {
                error = "headless: буфер обмена недоступен";
                return false;
            }

            try
            {
                DisplayServer.ClipboardSet(text);
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}