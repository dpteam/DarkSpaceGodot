using System;
using System.Collections.Generic;
using DarkSpace.Core.Interaction.MicroInteractions;
using Godot;

namespace DarkSpace.UI.Overlays;

/// <summary>
/// Самодостаточный PS1-оверлей (виртуальный экран 640×480) для микро-взаимодействий: одна
/// контекстная подсказка «[E] действие · объект» и тост результата с крошечной наградой.
/// </summary>
/// <remarks>
/// <para>
/// Оверлей рисуется процедурно: без сцен, текстур, шейдеров и загружаемых ассетов. Логика
/// целиком в <see cref="MicroInteractionSession"/>; здесь только ввод, раскладка и текст.
/// </para>
/// <para>
/// Один и тот же оверлей обслуживает станцию, корабль и поверхность: контекст переключает
/// вызывающий слой, мировые якоря и расстояния приходят как
/// <see cref="MicroInteractionProximitySample"/>. Никаких переходов между сценами, загрузочных
/// экранов и телепортов — это HUD-слой поверх того же бесшовного мира.
/// </para>
/// <para>
/// Авторитетное время и близость задаёт хост: <see cref="SyncClock"/> и <see cref="SetProximity"/>.
/// Награды возвращаются событием <see cref="InteractionResolved"/> как данные; расходники и
/// диковинки применяет слой-владелец, оверлей не мутирует инвентарь.
/// </para>
/// </remarks>
public partial class MicroInteractionPromptOverlay : Control
{
    /// <summary>Z-индекс над HUD, но ниже меню секретных кодов (40).</summary>
    public const int OverlayZIndex = 38;

    /// <summary>Ширина виртуального экрана PS1.</summary>
    public const float PanelWidth = 640f;

    /// <summary>Высота виртуального экрана PS1.</summary>
    public const float PanelHeight = 480f;

    /// <summary>Сколько секунд показывается тост результата.</summary>
    public const float ToastSeconds = 2.5f;

    private const float PromptX = 150f;
    private const float PromptY = 396f;
    private const float PromptWidth = 340f;
    private const float PromptHeight = 54f;
    private const float ToastX = 140f;
    private const float ToastY = 24f;
    private const float ToastWidth = 360f;
    private const float ToastHeight = 58f;
    private const float ScanlineStep = 4f;

    private static readonly Color PanelBg = new(0.03f, 0.05f, 0.08f, 0.93f);
    private static readonly Color PanelBgDenied = new(0.09f, 0.06f, 0.02f, 0.94f);
    private static readonly Color InnerBg = new(0.05f, 0.08f, 0.12f, 0.96f);
    private static readonly Color Border = new(0.49f, 0.99f, 0f, 1f);
    private static readonly Color BorderDenied = new(1f, 0.72f, 0.22f, 1f);
    private static readonly Color DimBorder = new(0.18f, 0.34f, 0.46f, 1f);
    private static readonly Color Green = new(0.49f, 0.99f, 0f, 1f);
    private static readonly Color Cyan = new(0.3f, 0.9f, 1f, 1f);
    private static readonly Color Amber = new(1f, 0.78f, 0.3f, 1f);
    private static readonly Color TextMain = new(0.83f, 0.9f, 0.96f, 1f);
    private static readonly Color TextDim = new(0.5f, 0.6f, 0.72f, 1f);
    private static readonly Color Scanline = new(1f, 1f, 1f, 0.04f);

    private readonly List<MicroInteractionProximitySample> _samples = new();

    private MicroInteractionSession _session = new();
    private MicroInteractionContext _context = MicroInteractionContext.Station;
    private MicroInteractionHint? _hint;
    private long _gameSecond;
    private double _visualSeconds;
    private string _toastTitle = string.Empty;
    private string _toastBody = string.Empty;
    private string _toastReward = string.Empty;
    private bool _toastDenied;
    private double _toastUntil;

    /// <summary>Текущая сессия микро-взаимодействий.</summary>
    public MicroInteractionSession Session => _session;

    /// <summary>Текущий контекст (станция/корабль/поверхность).</summary>
    public MicroInteractionContext Context => _context;

    /// <summary>Текущая подсказка или <see langword="null"/>, если рядом ничего нет.</summary>
    public MicroInteractionHint? CurrentHint => _hint;

    /// <summary>Показывать ли тост прямо сейчас.</summary>
    public bool IsToastVisible => _toastTitle.Length > 0 && _visualSeconds < _toastUntil;

    /// <summary>Заблокирован ли ввод (открыт чат/меню).</summary>
    public bool InputBlocked { get; set; }

    /// <summary>
    /// Забирать ли клавишу взаимодействия. По умолчанию <see langword="false"/>: подсказка
    /// пассивна, а действие запускает хост через <see cref="TriggerCurrent"/>.
    /// </summary>
    public bool CaptureInput { get; set; }

    /// <summary>Результат действия для применяющего слоя (инвентарь, чат, дневник).</summary>
    public event Action<MicroInteractionOutcome>? InteractionResolved;

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        ZIndex = OverlayZIndex;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        SetProcess(true);
        SetProcessInput(true);
        Visible = false;
    }

    /// <summary>
    /// Перенастраивает оверлей на загруженное состояние и контекст (например, после сейва или
    /// при переходе между станцией, кораблём и поверхностью без смены сцены).
    /// </summary>
    /// <param name="state">Состояние модуля или <see langword="null"/> для нового.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="context">Начальный контекст.</param>
    public void Configure(
        MicroInteractionState? state,
        ulong worldSeed = 0UL,
        MicroInteractionContext context = MicroInteractionContext.Station)
    {
        _session = new MicroInteractionSession(worldSeed, MicroInteractionCatalog.Default, state);
        _context = context;
        _samples.Clear();
        _hint = null;
        _gameSecond = 0L;
        _visualSeconds = 0.0;
        _toastTitle = string.Empty;
        _toastBody = string.Empty;
        _toastReward = string.Empty;
        _toastDenied = false;
        _toastUntil = 0.0;
        UpdateVisibility();
        QueueRedraw();
    }

    /// <summary>Переключает контекст и пересчитывает подсказку.</summary>
    /// <param name="context">Новый контекст.</param>
    public void SetContext(MicroInteractionContext context)
    {
        if (_context == context)
        {
            return;
        }

        _context = context;
        RefreshHint();
    }

    /// <summary>Заменяет набор близких объектов (мировые расстояния) и пересчитывает подсказку.</summary>
    /// <param name="samples">Образцы близости; <see langword="null"/> очищает набор.</param>
    public void SetProximity(IEnumerable<MicroInteractionProximitySample>? samples)
    {
        _samples.Clear();
        if (samples is not null)
        {
            foreach (MicroInteractionProximitySample sample in samples)
            {
                if (sample is not null)
                {
                    _samples.Add(sample);
                }
            }
        }

        RefreshHint();
    }

    /// <summary>Очищает набор близких объектов и скрывает подсказку.</summary>
    public void ClearProximity()
    {
        _samples.Clear();
        _hint = null;
        UpdateVisibility();
        QueueRedraw();
    }

    /// <summary>Синхронизирует игровые часы и пересчитывает подсказку при смене секунды.</summary>
    /// <param name="gameSecond">Авторитетная игровая секунда.</param>
    public void SyncClock(long gameSecond)
    {
        long value = gameSecond > 0L ? gameSecond : 0L;
        if (value == _gameSecond)
        {
            return;
        }

        _gameSecond = value;
        _session.TouchClock(value);
        RefreshHint();
    }

    /// <summary>Открывает новый визит (сбрасывает ограничения «раз за визит»).</summary>
    /// <param name="gameSecond">Игровая секунда начала визита.</param>
    public void BeginVisit(long gameSecond)
    {
        _session.BeginVisit(gameSecond);
        _gameSecond = Math.Max(_gameSecond, gameSecond > 0L ? gameSecond : 0L);
        RefreshHint();
    }

    /// <summary>Пересчитывает единственную подсказку по текущему контексту и близости.</summary>
    public void RefreshHint()
    {
        _hint = _session.Hint(_context, _samples, _gameSecond);
        UpdateVisibility();
        QueueRedraw();
    }

    /// <summary>Выполняет текущую подсказку и показывает тост результата.</summary>
    /// <returns><see langword="true"/>, если действие выполнено.</returns>
    public bool TriggerCurrent()
    {
        if (_hint is null)
        {
            return false;
        }

        MicroInteractionOutcome outcome = _session.Attempt(
            _hint.InteractionId,
            _gameSecond,
            _context,
            _hint.DistanceMeters);
        ShowResult(outcome);
        return outcome.Accepted;
    }

    /// <summary>Показывает готовый результат (если действие запустил хост) и обновляет подсказку.</summary>
    /// <param name="outcome">Результат попытки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="outcome"/> равен <see langword="null"/>.</exception>
    public void ShowResult(MicroInteractionOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        _toastTitle = MicroInteractionText.ToastTitle(outcome);
        _toastBody = outcome.ResultText ?? string.Empty;
        _toastReward = outcome.Accepted ? outcome.RewardLine ?? string.Empty : string.Empty;
        _toastDenied = !outcome.Accepted;
        _toastUntil = _visualSeconds + ToastSeconds;
        InteractionResolved?.Invoke(outcome);
        RefreshHint();
        QueueRedraw();
    }

    /// <summary>Скрывает тост досрочно.</summary>
    public void DismissToast()
    {
        if (_toastTitle.Length == 0)
        {
            return;
        }

        _toastTitle = string.Empty;
        _toastBody = string.Empty;
        _toastReward = string.Empty;
        _toastUntil = 0.0;
        UpdateVisibility();
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_visualSeconds < _toastUntil)
        {
            _visualSeconds += Math.Max(0.0, delta);
            if (_visualSeconds >= _toastUntil)
            {
                _toastTitle = string.Empty;
                _toastBody = string.Empty;
                _toastReward = string.Empty;
                UpdateVisibility();
            }

            QueueRedraw();
        }
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!CaptureInput || InputBlocked)
        {
            return;
        }

        bool handled = @event switch
        {
            InputEventKey key when !key.Echo && key.Pressed && IsInteractKey(key) => TriggerCurrent(),
            InputEventJoypadButton joy when joy.Pressed && joy.ButtonIndex == JoyButton.A => TriggerCurrent(),
            _ => false,
        };

        if (handled)
        {
            GetViewport()?.SetInputAsHandled();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        Font? font = ThemeDB.FallbackFont;
        if (font is null)
        {
            return;
        }

        Vector2 origin = PanelOrigin();
        if (_hint is not null)
        {
            DrawPrompt(font, origin, _hint);
        }

        if (IsToastVisible)
        {
            DrawToast(font, origin);
        }
    }

    private static bool IsInteractKey(InputEventKey key)
    {
        Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        return code is Key.E or Key.Enter or Key.Space;
    }

    private Vector2 PanelOrigin()
    {
        Vector2 size = Size;
        if (size.X < 1f || size.Y < 1f)
        {
            size = new Vector2(PanelWidth, PanelHeight);
        }

        return new Vector2(
            Mathf.Round((size.X - PanelWidth) * 0.5f),
            Mathf.Round((size.Y - PanelHeight) * 0.5f));
    }

    private void DrawPrompt(Font font, Vector2 origin, MicroInteractionHint hint)
    {
        Color border = hint.Available ? Border : BorderDenied;
        var box = new Rect2(origin.X + PromptX, origin.Y + PromptY, PromptWidth, PromptHeight);
        DrawRect(box, hint.Available ? PanelBg : PanelBgDenied);
        DrawRect(box, border, false, 1f);
        for (float y = PromptY + 3f; y < PromptY + PromptHeight - 2f; y += ScanlineStep)
        {
            DrawLine(
                new Vector2(origin.X + PromptX + 3f, origin.Y + y),
                new Vector2(origin.X + PromptX + PromptWidth - 3f, origin.Y + y),
                Scanline,
                1f);
        }

        var keyBox = new Rect2(origin.X + PromptX + 8f, origin.Y + PromptY + 9f, 26f, 22f);
        DrawRect(keyBox, InnerBg);
        DrawRect(keyBox, border, false, 1f);
        DrawString(
            font,
            origin + new Vector2(PromptX + 8f, PromptY + 24f),
            "[" + (string.IsNullOrEmpty(hint.KeyHint) ? MicroInteractionText.DefaultKeyHint : hint.KeyHint) + "]",
            HorizontalAlignment.Center,
            26f,
            10,
            hint.Available ? Green : Amber);

        string title = Fit(hint.ActionLine + " · " + hint.Title, 48);
        DrawString(
            font,
            origin + new Vector2(PromptX + 42f, PromptY + 21f),
            title,
            HorizontalAlignment.Left,
            PromptWidth - 50f,
            10,
            hint.Available ? TextMain : Amber);

        string flavor = Fit(hint.FlavorLine, 64);
        DrawString(
            font,
            origin + new Vector2(PromptX + 8f, PromptY + 36f),
            flavor,
            HorizontalAlignment.Left,
            PromptWidth - 16f,
            8,
            TextDim);

        string footer = MicroInteractionText.AvailabilityLine(hint);
        if (footer.Length == 0)
        {
            footer = MicroInteractionText.ContextTitle(hint.Context) + " · "
                + hint.DistanceMeters.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " м";
        }

        DrawString(
            font,
            origin + new Vector2(PromptX + 8f, PromptY + 49f),
            Fit(footer, 64),
            HorizontalAlignment.Left,
            PromptWidth - 16f,
            8,
            hint.Available ? Cyan : Amber);
    }

    private void DrawToast(Font font, Vector2 origin)
    {
        Color border = _toastDenied ? BorderDenied : Border;
        var box = new Rect2(origin.X + ToastX, origin.Y + ToastY, ToastWidth, ToastHeight);
        DrawRect(box, _toastDenied ? PanelBgDenied : PanelBg);
        DrawRect(box, border, false, 1f);
        for (float y = ToastY + 3f; y < ToastY + ToastHeight - 2f; y += ScanlineStep)
        {
            DrawLine(
                new Vector2(origin.X + ToastX + 3f, origin.Y + y),
                new Vector2(origin.X + ToastX + ToastWidth - 3f, origin.Y + y),
                Scanline,
                1f);
        }

        DrawString(
            font,
            origin + new Vector2(ToastX + 8f, ToastY + 14f),
            Fit(_toastTitle, 50),
            HorizontalAlignment.Left,
            ToastWidth - 16f,
            10,
            _toastDenied ? Amber : Green);
        DrawString(
            font,
            origin + new Vector2(ToastX + 8f, ToastY + 29f),
            Fit(_toastBody, 58),
            HorizontalAlignment.Left,
            ToastWidth - 16f,
            8,
            TextMain);
        if (_toastReward.Length > 0)
        {
            DrawString(
                font,
                origin + new Vector2(ToastX + 8f, ToastY + 43f),
                Fit(_toastReward, 58),
                HorizontalAlignment.Left,
                ToastWidth - 16f,
                8,
                Cyan);
            DrawString(
                font,
                origin + new Vector2(ToastX + 8f, ToastY + 53f),
                Fit("тост " + ((int)Math.Ceiling(_toastUntil - _visualSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture) + " с",
                    30),
                HorizontalAlignment.Left,
                ToastWidth - 16f,
                7,
                TextDim);
        }
    }

    private void UpdateVisibility()
    {
        bool visible = _hint is not null || IsToastVisible;
        if (Visible != visible)
        {
            Visible = visible;
        }
    }

    private static string Fit(string? text, int maxChars)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        if (text.Length <= maxChars)
        {
            return text;
        }

        return text[..Math.Max(0, maxChars - 1)] + "…";
    }
}