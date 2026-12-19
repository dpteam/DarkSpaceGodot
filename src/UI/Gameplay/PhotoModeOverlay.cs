using System;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;
using DarkSpace.Core.Photo;
using DarkSpace.Core.UI;
using DarkSpace.UI.Gameplay.Hub;
using DarkSpace.UI.Gameplay.Photo;
using DarkSpace.UI.Input;
using Godot;
using GodotInput = Godot.Input;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// PS1-оверлей фоторежима полёта (640×480): минимальная панель подсказок и состояния,
/// сетка третей, вспышка и сообщение о сохранении скриншота. Рисуется процедурно в
/// <see cref="_Draw"/> без внешних ассетов; фильтр кадра — отдельный экранный слой владельца.
/// </summary>
/// <remarks>
/// <para>
/// Ввод фоторежима захватывает панель целиком (контекст <see cref="InputContext.PhotoMode"/>):
/// мышь — обзор (относительное движение), WASD/стрелки/левый стик — обзор, колесо/Q/E/триггеры —
/// зум/FOV, F/Tab/RB/LB — фильтр, V/X — кабина/внешний вид, G/Back — сетка третей,
/// H/Y — скрыть панель для чистого кадра, Enter/ЛКМ/Space/A — скриншот, Esc/F10/B/Start — выход.
/// Стиль кадра: P — поза, R — рамка, T — стикер, L — логотип, K — штамп позы; O (клавиатура) или
/// R3 (геймпад) — галерея кадров, которая получает ввод через <see cref="GalleryPanel"/>.
/// </para>
/// <para>
/// Как и у колеса эмоций, <see cref="Control.MouseFilter"/> = <see cref="Control.MouseFilterEnum.Ignore"/>:
/// события читаются в <see cref="_Input"/> и гасятся <c>SetInputAsHandled</c>, чтобы не конфликтовать
/// с паузой, колесом эмоций и пингами. На время кадра скриншота панель скрывается
/// (<see cref="BeginCapture"/>), а затем возвращается с вспышкой и подтверждением.
/// </para>
/// </remarks>
public partial class PhotoModeOverlay : Control
{
    private const float OpenAnimSecondsInv = 7.0f;
    private const float StickDeadzone = 0.18f;

    private readonly PhotoModeModel _model = new();
    private readonly PhotoStyleState _style = new();
    // Общий на сессию альбом: кадры полёта, станции, поверхности и интерьера видны в одной галерее.
    private readonly PhotoGalleryModel _album = PhotoAlbumSession.Shared;
    private bool _open;
    private bool _captureHidden;
    private float _openAnim;

    /// <summary>Чистая модель состояния фоторежима (обзор, FOV, фильтр, точка съёмки, таймеры).</summary>
    public PhotoModeModel Model => _model;

    /// <summary>Стиль кадра: поза, рамка, стикер, логотип и штамп позы (общий с слоем оформления).</summary>
    public PhotoStyleState Style => _style;

    /// <summary>Альбом кадров сессии (общий с панелью галереи).</summary>
    public PhotoGalleryModel Album => _album;

    /// <summary>Панель галереи, которой оверлей передаёт ввод; назначается владельцем слоя.</summary>
    public PhotoGalleryPanel? GalleryPanel { get; set; }

    /// <summary>Открыт ли фоторежим.</summary>
    public bool IsOpen => _open;

    /// <summary>Скрыта ли панель на время захвата кадра (скриншот без интерфейса).</summary>
    public bool CaptureHidden => _captureHidden;

    /// <summary>Игрок запросил выход из фоторежима (Esc/F10/B/Start).</summary>
    public event Action? ExitRequested;

    /// <summary>Игрок запросил сохранить скриншот (Enter/ЛКМ/Space/A).</summary>
    public event Action? CaptureRequested;

    /// <inheritdoc />
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
    }

    /// <summary>
    /// Открывает фоторежим: сбрасывает обзор/сетку/сообщение, ставит FOV из камеры и
    /// запоминает, продолжается ли симуляция (сеть).
    /// </summary>
    /// <param name="initialFov">Текущий вертикальный FOV камеры, градусы.</param>
    /// <param name="networked"><see langword="true"/> — сетевой полёт (симуляция не встаёт).</param>
    public void Open(float initialFov, bool networked)
    {
        _model.Open(initialFov, networked);
        _album.Close();
        _open = true;
        _captureHidden = false;
        _openAnim = 0f;
        Visible = true;
        QueueRedraw();
    }

    /// <summary>Закрывает фоторежим и сбрасывает временные эффекты.</summary>
    /// <param name="playSound">Проигрывать ли звук закрытия панели.</param>
    public void Close(bool playSound = true)
    {
        if (!_open)
        {
            Visible = false;
            _captureHidden = false;
            return;
        }

        _open = false;
        _captureHidden = false;
        _model.Close();
        _album.Close();
        Visible = false;
        if (playSound)
        {
            AudioDirector.PlayUi(UiCue.PanelClose, -4f);
        }

        QueueRedraw();
    }

    /// <summary>Мгновенно закрывает фоторежим без звука (пауза, сводка, потеря связи, выход).</summary>
    public void Dismiss()
    {
        _open = false;
        _captureHidden = false;
        _model.Close();
        _album.Close();
        Visible = false;
        QueueRedraw();
    }

    /// <summary>Скрывает панель на время захвата кадра: на скриншоте не должно быть интерфейса.</summary>
    public void BeginCapture()
    {
        if (!_open)
        {
            return;
        }

        _album.Close();
        _captureHidden = true;
        Visible = false;
    }

    /// <summary>
    /// Возвращает панель после захвата и показывает вспышку/сообщение о результате.
    /// </summary>
    /// <param name="success">Сохранён ли скриншот.</param>
    /// <param name="message">Текст подтверждения или ошибки.</param>
    public void EndCapture(bool success, string message)
    {
        if (!_open)
        {
            return;
        }

        _captureHidden = false;
        Visible = true;
        _model.ShowResult(success, message);
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        if (!_open || _captureHidden)
        {
            return;
        }

        if (_album.IsOpen)
        {
            // Галерея — модальная панель внутри фоторежима: весь ввод уходит ей, чтобы
            // навигация по альбому не крутила камеру и не меняла фильтр.
            if (GalleryPanel is not null && GalleryPanel.HandleInput(@event))
            {
                GetViewport()?.SetInputAsHandled();
            }

            return;
        }

        switch (@event)
        {
            case InputEventKey key when key.Pressed && !key.Echo:
                Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
                HandleKey(code, key.ShiftPressed);
                GetViewport()?.SetInputAsHandled();
                break;

            case InputEventMouseMotion motion:
                float sensitivity = Mathf.Clamp(Controls.Settings.MouseSensitivity, 0.5f, 2.0f);
                Vector2 lookDelta = MouseLookMotion.Delta(motion);
                _model.AddLookDelta(lookDelta.X, lookDelta.Y, sensitivity);
                GetViewport()?.SetInputAsHandled();
                break;

            case InputEventMouseButton button when button.Pressed:
                if (button.ButtonIndex == MouseButton.Left)
                {
                    CaptureRequested?.Invoke();
                }
                else if (button.ButtonIndex == MouseButton.WheelUp)
                {
                    _model.ZoomBySteps(1);
                    AudioDirector.PlayUi(UiCue.Hover, -8f);
                    QueueRedraw();
                }
                else if (button.ButtonIndex == MouseButton.WheelDown)
                {
                    _model.ZoomBySteps(-1);
                    AudioDirector.PlayUi(UiCue.Hover, -8f);
                    QueueRedraw();
                }

                GetViewport()?.SetInputAsHandled();
                break;

            case InputEventJoypadButton joy when joy.Pressed:
                HandleJoyButton(joy.ButtonIndex);
                GetViewport()?.SetInputAsHandled();
                break;
        }
    }

    private void HandleKey(Key code, bool shift)
    {
        switch (code)
        {
            case Key.Escape:
            case Key.F10:
                ExitRequested?.Invoke();
                return;

            case Key.Enter:
            case Key.KpEnter:
            case Key.Space:
                CaptureRequested?.Invoke();
                return;

            case Key.F:
            case Key.Tab:
                _model.CycleFilter(shift ? -1 : 1);
                AudioDirector.PlayUi(UiCue.ToggleOn, -8f);
                QueueRedraw();
                return;

            case Key.H:
                _model.TogglePanel();
                AudioDirector.PlayUi(UiCue.ToggleOff, -8f);
                QueueRedraw();
                return;

            case Key.G:
                _model.ToggleGrid();
                AudioDirector.PlayUi(UiCue.ToggleOn, -8f);
                QueueRedraw();
                return;

            case Key.V:
                _model.ToggleCameraView();
                AudioDirector.PlayUi(UiCue.Confirm, -6f);
                QueueRedraw();
                return;

            case Key.P:
                _style.CyclePose(shift ? -1 : 1);
                AudioDirector.PlayUi(UiCue.ToggleOn, -8f);
                QueueRedraw();
                return;

            case Key.R:
                _style.CycleFrame(shift ? -1 : 1);
                AudioDirector.PlayUi(UiCue.ToggleOn, -8f);
                QueueRedraw();
                return;

            case Key.T:
                _style.CycleSticker(shift ? -1 : 1);
                AudioDirector.PlayUi(UiCue.ToggleOn, -8f);
                QueueRedraw();
                return;

            case Key.L:
                _style.CycleLogo(shift ? -1 : 1);
                AudioDirector.PlayUi(UiCue.ToggleOn, -8f);
                QueueRedraw();
                return;

            case Key.K:
                _style.TogglePoseStamp();
                AudioDirector.PlayUi(UiCue.ToggleOff, -8f);
                QueueRedraw();
                return;

            case Key.O:
                _album.Open();
                AudioDirector.PlayUi(UiCue.PanelOpen, -6f);
                QueueRedraw();
                return;
        }
    }

    private void HandleJoyButton(JoyButton button)
    {
        switch (button)
        {
            case JoyButton.B:
            case JoyButton.Start:
                ExitRequested?.Invoke();
                break;

            case JoyButton.A:
                CaptureRequested?.Invoke();
                break;

            case JoyButton.RightShoulder:
                _model.CycleFilter(1);
                AudioDirector.PlayUi(UiCue.ToggleOn, -8f);
                QueueRedraw();
                break;

            case JoyButton.LeftShoulder:
                _model.CycleFilter(-1);
                AudioDirector.PlayUi(UiCue.ToggleOn, -8f);
                QueueRedraw();
                break;

            case JoyButton.Y:
                _model.TogglePanel();
                AudioDirector.PlayUi(UiCue.ToggleOff, -8f);
                QueueRedraw();
                break;

            case JoyButton.X:
                _model.ToggleCameraView();
                AudioDirector.PlayUi(UiCue.Confirm, -6f);
                QueueRedraw();
                break;

            case JoyButton.Back:
                _model.ToggleGrid();
                AudioDirector.PlayUi(UiCue.ToggleOn, -8f);
                QueueRedraw();
                break;

            case JoyButton.DpadUp:
                _model.ZoomBySteps(1);
                AudioDirector.PlayUi(UiCue.Hover, -8f);
                QueueRedraw();
                break;

            case JoyButton.DpadDown:
                _model.ZoomBySteps(-1);
                AudioDirector.PlayUi(UiCue.Hover, -8f);
                QueueRedraw();
                break;

            case JoyButton.DpadLeft:
                _style.CyclePose(-1);
                AudioDirector.PlayUi(UiCue.ToggleOn, -8f);
                QueueRedraw();
                break;

            case JoyButton.DpadRight:
                _style.CyclePose(1);
                AudioDirector.PlayUi(UiCue.ToggleOn, -8f);
                QueueRedraw();
                break;

            case JoyButton.LeftStick:
                _style.CycleFrame(1);
                AudioDirector.PlayUi(UiCue.ToggleOn, -8f);
                QueueRedraw();
                break;

            case JoyButton.RightStick:
                _album.Open();
                AudioDirector.PlayUi(UiCue.PanelOpen, -6f);
                QueueRedraw();
                break;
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
        if (!_captureHidden && !_album.IsOpen)
        {
            float lookX = (GodotInput.IsPhysicalKeyPressed(Key.D) || GodotInput.IsPhysicalKeyPressed(Key.Right) ? 1f : 0f)
                - (GodotInput.IsPhysicalKeyPressed(Key.A) || GodotInput.IsPhysicalKeyPressed(Key.Left) ? 1f : 0f);
            float lookY = (GodotInput.IsPhysicalKeyPressed(Key.S) || GodotInput.IsPhysicalKeyPressed(Key.Down) ? 1f : 0f)
                - (GodotInput.IsPhysicalKeyPressed(Key.W) || GodotInput.IsPhysicalKeyPressed(Key.Up) ? 1f : 0f);
            float zoom = (GodotInput.IsPhysicalKeyPressed(Key.E) ? 1f : 0f)
                - (GodotInput.IsPhysicalKeyPressed(Key.Q) ? 1f : 0f);

            // Геймпад: левый стик — обзор, триггеры — зум/FOV (первое подключённое устройство).
            foreach (int device in GodotInput.GetConnectedJoypads())
            {
                float stickX = Deadzone(GodotInput.GetJoyAxis(device, JoyAxis.LeftX));
                float stickY = Deadzone(GodotInput.GetJoyAxis(device, JoyAxis.LeftY));
                if (MathF.Abs(stickX) > MathF.Abs(lookX))
                {
                    lookX = stickX;
                }

                if (MathF.Abs(stickY) > MathF.Abs(lookY))
                {
                    lookY = stickY;
                }

                float trigger = Deadzone(GodotInput.GetJoyAxis(device, JoyAxis.TriggerRight))
                    - Deadzone(GodotInput.GetJoyAxis(device, JoyAxis.TriggerLeft));
                if (MathF.Abs(trigger) > MathF.Abs(zoom))
                {
                    zoom = trigger;
                }

                break;
            }

            _model.ApplyLookAxis(lookX, lookY, dt);
            _model.AdjustZoom(zoom, dt);
        }

        _model.Advance(dt);
        _openAnim = MathF.Min(1f, _openAnim + (dt * OpenAnimSecondsInv));
        QueueRedraw();
    }

    private static float Deadzone(float value)
    {
        if (!float.IsFinite(value))
        {
            return 0f;
        }

        float magnitude = MathF.Abs(value);
        if (magnitude <= StickDeadzone)
        {
            return 0f;
        }

        return MathF.Sign(value) * MathF.Min(1f, (magnitude - StickDeadzone) / (1f - StickDeadzone));
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        if (!_open || _album.IsOpen)
        {
            // Открытая галерея рисует собственный непрозрачный фон и подсказки.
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

        if (_model.Flash > 0.001f)
        {
            DrawRect(new Rect2(Vector2.Zero, size), new Color(1f, 1f, 1f, Mathf.Clamp(_model.Flash, 0f, 1f) * 0.82f));
        }

        if (_model.ShowPanel)
        {
            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp(_openAnim, 0f, 1f), 3f);
            DrawViewfinder(font, size, ease);
        }

        if (_model.ToastVisible)
        {
            DrawToast(font, size);
        }
    }

    private void DrawViewfinder(Font font, Vector2 size, float alpha)
    {
        // Уголки видоискателя: минимальная рамка, не мешающая кадру.
        var corner = new Color(0.80f, 0.95f, 1f, 0.72f * alpha);
        const float inset = 10f;
        const float len = 18f;
        DrawLine(new Vector2(inset, inset + len), new Vector2(inset, inset), corner, 1.5f);
        DrawLine(new Vector2(inset, inset), new Vector2(inset + len, inset), corner, 1.5f);
        DrawLine(new Vector2(size.X - inset - len, inset), new Vector2(size.X - inset, inset), corner, 1.5f);
        DrawLine(new Vector2(size.X - inset, inset), new Vector2(size.X - inset, inset + len), corner, 1.5f);
        DrawLine(new Vector2(inset, size.Y - inset - len), new Vector2(inset, size.Y - inset), corner, 1.5f);
        DrawLine(new Vector2(inset, size.Y - inset), new Vector2(inset + len, size.Y - inset), corner, 1.5f);
        DrawLine(new Vector2(size.X - inset - len, size.Y - inset), new Vector2(size.X - inset, size.Y - inset), corner, 1.5f);
        DrawLine(new Vector2(size.X - inset, size.Y - inset), new Vector2(size.X - inset, size.Y - inset - len), corner, 1.5f);

        if (_model.ShowGrid)
        {
            var grid = new Color(1f, 1f, 1f, 0.34f * alpha);
            float thirdW = size.X / 3f;
            float thirdH = size.Y / 3f;
            DrawLine(new Vector2(thirdW, 0f), new Vector2(thirdW, size.Y), grid, 1f);
            DrawLine(new Vector2(thirdW * 2f, 0f), new Vector2(thirdW * 2f, size.Y), grid, 1f);
            DrawLine(new Vector2(0f, thirdH), new Vector2(size.X, thirdH), grid, 1f);
            DrawLine(new Vector2(0f, thirdH * 2f), new Vector2(size.X, thirdH * 2f), grid, 1f);
        }

        // Верхняя строка состояния.
        DrawString(font, new Vector2(18f, 24f), "ФОТОРЕЖИМ", HorizontalAlignment.Left, -1f, 13, new Color(0.86f, 0.97f, 1f, alpha));
        string modeText = _model.Networked ? "СЕТЬ · СИМУЛЯЦИЯ ИДЁТ" : "СИМУЛЯЦИЯ НА ПАУЗЕ";
        DrawString(font, new Vector2(18f, 37f), modeText, HorizontalAlignment.Left, -1f, 8, new Color(0.62f, 0.76f, 0.86f, alpha));

        string info = $"ФИЛЬТР: {PhotoModeCatalog.FilterTitle(_model.Filter)}  ·  FOV {Mathf.RoundToInt(_model.Fov)}\u00B0  ·  "
            + PhotoModeCatalog.ViewTitle(_model.CameraView);
        DrawString(font, new Vector2(size.X - 18f - 360f, 24f), info, HorizontalAlignment.Right, 360f, 9, new Color(0.86f, 0.96f, 1f, alpha));
        string sub = $"ПОЗА: {PhotoPoseCatalog.Title(_style.Pose).ToUpperInvariant()}  ·  РАМКА: "
            + $"{PhotoFrameCatalog.FrameTitle(_style.Frame).ToUpperInvariant()}  ·  {_album.Count}/{_album.Capacity} КАДРОВ";
        DrawString(font, new Vector2(size.X - 18f - 360f, 37f), sub, HorizontalAlignment.Right, 360f, 8, new Color(0.55f, 0.70f, 0.80f, alpha));
        DrawString(
            font,
            new Vector2(18f, 50f),
            _model.ShowGrid ? "СЕТКА ТРЕТЕЙ: ВКЛ" : "СЕТКА ТРЕТЕЙ: ВЫКЛ",
            HorizontalAlignment.Left,
            -1f,
            7,
            new Color(0.50f, 0.64f, 0.74f, alpha));

        // Нижняя панель подсказок.
        const float panelH = 70f;
        float panelTop = size.Y - panelH;
        DrawRect(new Rect2(0f, panelTop, size.X, panelH), new Color(0.012f, 0.018f, 0.034f, 0.88f * alpha));
        DrawRect(new Rect2(0f, panelTop, size.X, 1f), new Color(0.30f, 0.72f, 0.86f, 0.6f * alpha));

        bool pad = Controls.HintDevice != InputDeviceKind.KeyboardMouse;
        string hint = pad
            ? "D-pad/стик — обзор · RT/LT — зум · X — вид · RB/LB — фильтр · Y — панель\n"
                + "D-pad ←/→ — поза · L3 — рамка · R3 — галерея · Back — сетка\n"
                + "A — скриншот · B/Start — выход"
            : "WASD/мышь — обзор · колесо/Q/E — зум · V — вид · F/Tab — фильтр · G — сетка\n"
                + "P — поза · R — рамка · T — стикер · L — логотип · K — штамп позы · H — панель\n"
                + "Enter/ЛКМ/Space — скриншот · O — галерея · Esc/F10 — выход";
        DrawMultilineString(
            font,
            new Vector2(16f, panelTop + 17f),
            hint,
            HorizontalAlignment.Left,
            size.X - 32f,
            8,
            3,
            new Color(0.82f, 0.92f, 0.98f, alpha));
    }

    private void DrawToast(Font font, Vector2 size)
    {
        float fade = Mathf.Clamp(_model.ToastRemaining01 * 3f, 0f, 1f);
        string text = StationHubUiTheme.FitSingleLine(font, _model.ToastText, size.X - 80f, 11);
        Vector2 textSize = font.GetStringSize(text, HorizontalAlignment.Left, -1f, 11);
        float width = Mathf.Clamp(textSize.X + 32f, 220f, size.X - 40f);
        const float height = 34f;
        float x = (size.X - width) * 0.5f;
        float y = _model.ShowPanel ? size.Y - 118f : size.Y - 54f;
        var box = new Rect2(x, y, width, height);
        Color accent = _model.ToastSuccess ? new Color(0.49f, 0.99f, 0.30f) : new Color(1f, 0.45f, 0.38f);
        DrawRect(box, new Color(0.015f, 0.022f, 0.04f, 0.94f * fade));
        DrawRect(box, new Color(accent.R, accent.G, accent.B, 0.85f * fade), false, 1.5f);
        DrawRect(new Rect2(x, y, 4f, height), new Color(accent.R, accent.G, accent.B, 0.95f * fade));
        DrawString(font, new Vector2(x + 14f, y + 22f), text, HorizontalAlignment.Left, width - 24f, 11, new Color(1f, 1f, 1f, fade));
    }
}
