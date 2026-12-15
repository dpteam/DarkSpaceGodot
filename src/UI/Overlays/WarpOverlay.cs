using System;
using DarkSpace.Core.UI;
using DarkSpace.Gameplay;
using Godot;

namespace DarkSpace.UI.Overlays;

/// <summary>
/// Постоянный полноэкранный оверлей перехода («синий портал»): текущий кадр затягивается
/// в процедурный фрактальный портал, на пике (портал полностью непрозрачен) можно незаметно
/// сменить сцену, затем портал раскрывает уже новый кадр.
/// </summary>
/// <remarks>
/// <para>
/// Autoload (<c>project.godot</c> → <c>WarpOverlay</c>), живёт на <c>/root/WarpOverlay</c>
/// и переживает <see cref="SceneTree.ChangeSceneToFile"/>. Слой <see cref="OverlayLayer"/> = 90
/// намеренно ниже <see cref="Ps1Overlay"/> (100): так переход попадает под пикселизацию,
/// квантование и дизеринг PS1-постобработки.
/// </para>
/// <para>
/// Шейдер <c>assets/shaders/fractal_portal_transition.gdshader</c> читает кадр под оверлеем
/// через <c>hint_screen_texture</c> (3D + HUD + меню на слоях ниже 90): <c>absorb = 0</c> —
/// исходный кадр 1:1, <c>absorb = 1</c> — чистый портал, между — воронка втягивания.
/// <c>intensity</c> на всём переходе равна 1, плавность задаёт <c>absorb</c>.
/// </para>
/// <para>
/// Таймлайн: <see cref="PlayAbsorb"/> / <see cref="ChangeSceneAbsorb"/> (поглощение →
/// пик/hold → раскрытие), а также раздельные <see cref="BeginAbsorb"/> + <see cref="Release"/>
/// и <see cref="SwapSceneAndRelease"/> для асинхронной загрузки (Continue, внутренние загрузки).
/// </para>
/// </remarks>
public partial class WarpOverlay : CanvasLayer
{
    /// <summary>Слой CanvasLayer оверлея; ниже <see cref="Ps1Overlay.OverlayLayer"/> (100).</summary>
    public const int OverlayLayer = 90;

    /// <summary>Длительность перехода по умолчанию (совместимость со старым <see cref="Play"/>), секунды.</summary>
    public const float DefaultDuration = 1.0f;

    /// <summary>Длительность поглощения по умолчанию, секунды.</summary>
    public const float DefaultAbsorb = 0.35f;

    /// <summary>Удержание непрозрачного портала на пике по умолчанию, секунды.</summary>
    public const float DefaultHold = 0.06f;

    /// <summary>Длительность раскрытия нового кадра по умолчанию, секунды.</summary>
    public const float DefaultRelease = 0.35f;

    /// <summary>Минимально допустимая длительная фаза перехода, секунды.</summary>
    public const float MinDuration = 0.05f;

    private const string ShaderPath = "res://assets/shaders/fractal_portal_transition.gdshader";

    // Стартовые значения uniform-ов (продублированы в шейдере, чтобы C# и GLSL не разъезжались).
    private static int PortalQuality => DarkSpace.Gameplay.PlatformProfile.LowSpec ? 1 : 2; // 20 / 32 / 44 / 50 шагов марша (quality 1..4)
    private const float InitialSpeed = 1.0f;
    private const float InitialExposure = 1.0f;

    private enum TransitionPhase
    {
        Idle,
        Absorbing,
        Holding,
        Releasing,
    }

    private ColorRect? _rect;
    private ShaderMaterial? _material;
    private Viewport? _viewport;

    private TransitionPhase _phase = TransitionPhase.Idle;
    private float _elapsed;
    private float _absorbDuration = DefaultAbsorb;
    private float _holdDuration = DefaultHold;
    private float _releaseDuration = DefaultRelease;
    private bool _holdIndefinitely;
    private float _currentAbsorb;
    private float _releaseStartAbsorb = 1.0f;
    private Action? _onPeak;
    private Action? _onOpaque;
    private Action? _onComplete;

    private Vector2 _lastResolution;

    // ---- Лёгкий in-place UI-переход (панели меню, пауза) --------------------
    private readonly UiPortalTimeline _uiTimeline = new();
    private Action? _uiOnPeak;
    private Action? _uiOnComplete;

    /// <summary>Переход начался: поглощение стартует (параметры — absorb и release в секундах).</summary>
    public event Action<float, float>? TransitionStarted;

    /// <summary>Достигнут пик перехода (портал непрозрачен); эмитится до <c>onPeak</c>/<c>onOpaque</c>.</summary>
    public event Action? PeakReached;

    /// <summary>Началось раскрытие: параметры — длительность release и признак абортивного release (без бума).</summary>
    public event Action<float, bool>? ReleaseStarted;

    /// <summary>Раскрытие завершено и состояние сброшено; эмитится до <c>onComplete</c>.</summary>
    public event Action? TransitionCompleted;

    /// <summary>Переход прерван вызовом <see cref="Stop"/> (без завершения и без <c>onComplete</c>).</summary>
    public event Action? TransitionStopped;

    /// <summary>Начался лёгкий in-place UI-переход (<see cref="PlayUi"/>); звуковые события портала сцены не поднимаются.</summary>
    public event Action? UiTransitionStarted;

    /// <summary>Лёгкий in-place UI-переход полностью завершён (до вызова <c>onComplete</c>).</summary>
    public event Action? UiTransitionCompleted;

    /// <summary>Лёгкий in-place UI-переход отменён через <see cref="Stop"/>.</summary>
    public event Action? UiTransitionStopped;

    /// <summary>Длительность текущего (или последнего) полного перехода сцены в секундах.</summary>
    public float Duration { get; private set; } = DefaultDuration;

    /// <summary>Идёт ли переход (сцена или in-place UI, любая фаза) прямо сейчас.</summary>
    public bool IsPlaying => _phase != TransitionPhase.Idle || _uiTimeline.IsActive;

    /// <summary>Синоним <see cref="IsPlaying"/> для сцен, блокирующих ввод на время перехода.</summary>
    public bool IsTransitioning => _phase != TransitionPhase.Idle || _uiTimeline.IsActive;

    /// <summary>Идёт ли сейчас именно лёгкий in-place UI-переход (<see cref="PlayUi"/>).</summary>
    public bool IsUiTransitioning => _uiTimeline.IsActive;

    /// <summary>Портал сейчас полностью непрозрачен и удерживается (под ним можно менять сцену/панель).</summary>
    public bool IsOpaque => (_phase == TransitionPhase.Holding && _currentAbsorb >= 0.999f)
        || (_uiTimeline.IsActive && _uiTimeline.IsOpaque);

    /// <inheritdoc />
    public override void _EnterTree()
    {
        // Повторное добавление в дерево не вызывает _Ready заново — возвращаем подписки на resize.
        if (_rect == null)
        {
            return;
        }

        _viewport = GetViewport();
        _rect.Resized += UpdateResolution;
        _viewport.SizeChanged += UpdateResolution;
        UpdateResolution();
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        Layer = OverlayLayer;
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;

        _material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>(ShaderPath),
        };
        _material.SetShaderParameter("progress", 0.0f);
        _material.SetShaderParameter("intensity", 0.0f);
        _material.SetShaderParameter("absorb", 0.0f);
        _material.SetShaderParameter("quality", PortalQuality);
        _material.SetShaderParameter("speed", InitialSpeed);
        _material.SetShaderParameter("exposure", InitialExposure);

        _rect = new ColorRect
        {
            Name = "WarpRect",
            Color = Colors.White,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = _material,
        };
        _rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_rect);

        _rect.Resized += UpdateResolution;
        _viewport = GetViewport();
        _viewport.SizeChanged += UpdateResolution;
        UpdateResolution();

        // Play()/PlayUi() мог быть вызван до попадания в дерево — досоздаём кадр и включаем процесс.
        if (_phase != TransitionPhase.Idle)
        {
            ApplyTransitionFrame();
        }
        else if (_uiTimeline.IsActive)
        {
            EnsureOverlayShown();
            ApplyUiTransitionFrame();
        }

        SetProcess(_phase != TransitionPhase.Idle || _uiTimeline.IsActive);
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_rect != null)
        {
            _rect.Resized -= UpdateResolution;
        }

        if (_viewport != null)
        {
            _viewport.SizeChanged -= UpdateResolution;
        }

        _viewport = null;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_uiTimeline.IsActive)
        {
            ProcessUiTransition(delta);
            return;
        }

        if (_phase == TransitionPhase.Idle)
        {
            return;
        }

        _elapsed += (float)delta;

        switch (_phase)
        {
            case TransitionPhase.Absorbing:
            {
                float t = _absorbDuration > 0.0f ? _elapsed / _absorbDuration : 1.0f;
                if (t >= 1.0f)
                {
                    _currentAbsorb = 1.0f;
                    _phase = TransitionPhase.Holding;
                    _elapsed = 0.0f;
                    ApplyTransitionFrame();

                    // Пик достигнут: сначала уведомляем слушателей (звук), затем вызываем onPeak/onOpaque
                    // один раз (даже при hold == 0). Смена сцены здесь происходит, пока портал непрозрачен.
                    PeakReached?.Invoke();
                    Action? peak = _onPeak;
                    Action? opaque = _onOpaque;
                    _onPeak = null;
                    _onOpaque = null;
                    peak?.Invoke();
                    opaque?.Invoke();

                    if (_phase == TransitionPhase.Holding && !_holdIndefinitely && _holdDuration <= 0.0f)
                    {
                        BeginReleasePhase();
                    }

                    return;
                }

                _currentAbsorb = Smooth01(t);
                ApplyTransitionFrame();
                return;
            }

            case TransitionPhase.Holding:
            {
                if (_holdIndefinitely)
                {
                    _currentAbsorb = 1.0f;
                    ApplyTransitionFrame();
                    return;
                }

                if (_elapsed >= _holdDuration)
                {
                    BeginReleasePhase();
                }
                else
                {
                    _currentAbsorb = 1.0f;
                    ApplyTransitionFrame();
                }

                return;
            }

            case TransitionPhase.Releasing:
            {
                float t = _releaseDuration > 0.0f ? _elapsed / _releaseDuration : 1.0f;
                if (t >= 1.0f)
                {
                    // Сначала сбрасываем состояние, потом зовём callback: он может сразу запустить новый переход.
                    Action? callback = _onComplete;
                    ResetPlayback();
                    TransitionCompleted?.Invoke();
                    callback?.Invoke();
                    return;
                }

                _currentAbsorb = _releaseStartAbsorb * (1.0f - Smooth01(t));
                ApplyTransitionFrame();
                return;
            }
        }
    }

    /// <summary>
    /// Запускает полный переход: поглощение текущего кадра порталом → удержание непрозрачного
    /// портала (на пике вызывается <paramref name="onPeak"/>) → раскрытие нового кадра.
    /// Если переход уже идёт, вызов игнорируется.
    /// </summary>
    /// <param name="absorbSeconds">Длительность всасывания старого кадра.</param>
    /// <param name="releaseSeconds">Длительность раскрытия нового кадра.</param>
    /// <param name="holdSeconds">Удержание непрозрачного портала на пике (может быть 0).</param>
    /// <param name="onPeak">Вызывается один раз при достижении пика (портал непрозрачен).</param>
    /// <param name="onComplete">Вызывается один раз по завершении раскрытия.</param>
    public void PlayAbsorb(
        float absorbSeconds = DefaultAbsorb,
        float releaseSeconds = DefaultRelease,
        float holdSeconds = DefaultHold,
        Action? onPeak = null,
        Action? onComplete = null)
    {
        if (_phase != TransitionPhase.Idle)
        {
            return;
        }

        // Полноэкранный переход сцены важнее лёгкого UI-перехода: если UI-переход ещё
        // всасывает кадр, его пик (и, при необходимости, завершение) переносим на пик сцены.
        CaptureUiTransitionForScene(out Action? uiPeak, out Action? uiComplete);

        _absorbDuration = SanitizeDuration(absorbSeconds);
        _releaseDuration = SanitizeDuration(releaseSeconds);
        _holdDuration = float.IsFinite(holdSeconds) ? Mathf.Max(holdSeconds, 0.0f) : DefaultHold;
        _holdIndefinitely = false;
        Duration = _absorbDuration + _holdDuration + _releaseDuration;

        StartAbsorbPhase(Combine(uiPeak, onPeak), null, Combine(uiComplete, onComplete));
    }

    /// <summary>
    /// Лёгкий in-place портальный переход интерфейса: короткое поглощение кадра → пик
    /// (портал непрозрачен, вызывается <paramref name="onPeak"/> — здесь панель/пауза
    /// показывается или скрывается) → раскрытие. Не поднимает звуковые события портала
    /// сцены и не конфликтует с ними.
    /// </summary>
    /// <remarks>
    /// <para>
    /// В headless-режиме (dummy renderer) переход не анимируется: <paramref name="onPeak"/>
    /// и <paramref name="onComplete"/> вызываются сразу, метод возвращает <see langword="false"/>.
    /// Если в этот момент уже идёт полноэкранная смена сцены, состояние UI меняется сразу
    /// (без визуального перехода), чтобы панели не застревали в промежуточном состоянии.
    /// </para>
    /// <para>
    /// Повторный вызов во время фазы поглощения объединяет callback-и в один переход; во время
    /// удержания портала <paramref name="onPeak"/> выполняется немедленно под непрозрачным
    /// порталом; во время раскрытия переход плавно разворачивается обратно из текущего
    /// absorb/progress. Длительность — <see cref="UiPortalDurations.ForProfile"/>.
    /// </para>
    /// </remarks>
    /// <param name="onPeak">Вызывается один раз при достижении непрозрачного портала.</param>
    /// <param name="onComplete">Вызывается по завершении раскрытия.</param>
    /// <returns><see langword="true"/>, если запущен/продолжен визуальный переход.</returns>
    public bool PlayUi(Action? onPeak = null, Action? onComplete = null)
    {
        if (IsHeadlessDisplay())
        {
            onPeak?.Invoke();
            onComplete?.Invoke();
            return false;
        }

        if (_phase != TransitionPhase.Idle)
        {
            // Полноэкранная смена сцены уже владеет оверлеем — применяем изменение UI сразу.
            onPeak?.Invoke();
            onComplete?.Invoke();
            return false;
        }

        UiPortalDurations durations = UiPortalDurations.ForProfile(PlatformProfile.LowSpec);

        if (_uiTimeline.IsActive)
        {
            switch (_uiTimeline.Phase)
            {
                case UiPortalPhase.Absorbing:
                    _uiOnPeak = Combine(_uiOnPeak, onPeak);
                    _uiOnComplete = Combine(_uiOnComplete, onComplete);
                    return true;

                case UiPortalPhase.Holding:
                    // Портал уже непрозрачен: меняем UI под ним, не перезапуская раскрытие.
                    if (onPeak != null)
                    {
                        Action peak = onPeak;
                        Action? completeDuringPeak = _uiOnComplete;
                        _uiOnComplete = null;
                        peak.Invoke();
                        _uiOnComplete = Combine(completeDuringPeak, _uiOnComplete);
                    }

                    _uiOnComplete = Combine(_uiOnComplete, onComplete);
                    return true;

                case UiPortalPhase.Releasing:
                {
                    // Реверс из частично раскрытого состояния: продолжаем с текущих значений.
                    float startAbsorb = _uiTimeline.Absorb;
                    float startProgress = _uiTimeline.Progress;
                    Action? interruptedComplete = _uiOnComplete;
                    _uiOnPeak = null;
                    _uiOnComplete = null;
                    _uiTimeline.Start(durations, startAbsorb, startProgress);
                    _uiOnPeak = onPeak;
                    _uiOnComplete = onComplete;
                    EnsureOverlayShown();
                    ApplyUiTransitionFrame();
                    interruptedComplete?.Invoke();
                    return true;
                }
            }
        }

        _uiTimeline.Start(durations, 0.0f, 0.0f);
        _uiOnPeak = onPeak;
        _uiOnComplete = onComplete;
        EnsureOverlayShown();
        ApplyUiTransitionFrame();
        UiTransitionStarted?.Invoke();
        return true;
    }

    /// <summary>
    /// Запускает только фазу поглощения и оставляет портал непрозрачным на удержании.
    /// По достижении непрозрачности вызывается <paramref name="onOpaque"/>; затем нужно вызвать
    /// <see cref="Release"/> или <see cref="SwapSceneAndRelease"/>.
    /// </summary>
    public void BeginAbsorb(float seconds = DefaultAbsorb, Action? onOpaque = null)
    {
        if (_phase != TransitionPhase.Idle)
        {
            return;
        }

        CaptureUiTransitionForScene(out Action? uiPeak, out Action? uiComplete);

        _absorbDuration = SanitizeDuration(seconds);
        _releaseDuration = DefaultRelease;
        _holdDuration = 0.0f;
        _holdIndefinitely = true;
        Duration = _absorbDuration;

        StartAbsorbPhase(null, Combine(uiPeak, onOpaque), uiComplete);
    }

    /// <summary>
    /// Смена сцены на пике портала: всасывает текущий кадр, под непрозрачным порталом меняет
    /// сцену, затем раскрывает новый кадр. Если переход уже идёт, вызов игнорируется.
    /// </summary>
    public void ChangeSceneAbsorb(
        string scenePath,
        float absorbSeconds = DefaultAbsorb,
        float holdSeconds = DefaultHold,
        float releaseSeconds = DefaultRelease,
        Action? onComplete = null)
    {
        if (_phase != TransitionPhase.Idle || string.IsNullOrEmpty(scenePath))
        {
            return;
        }

        PlayAbsorb(
            absorbSeconds,
            releaseSeconds,
            holdSeconds,
            onPeak: () => SwapScene(scenePath),
            onComplete: onComplete);
    }

    /// <summary>
    /// Меняет сцену, пока портал удерживается непрозрачным (<see cref="BeginAbsorb"/>), и сразу
    /// запускает раскрытие нового кадра.
    /// </summary>
    /// <returns><c>true</c>, если сцена успешно поставлена в очередь на смену.</returns>
    public bool SwapSceneAndRelease(string scenePath, float releaseSeconds = DefaultRelease, Action? onComplete = null)
    {
        if (_phase != TransitionPhase.Holding || string.IsNullOrEmpty(scenePath))
        {
            return false;
        }

        bool swapped = SwapScene(scenePath);
        Release(releaseSeconds, onComplete);
        return swapped;
    }

    /// <summary>
    /// Запускает раскрытие (absorb 1→0) из текущего состояния: после <see cref="BeginAbsorb"/>
    /// или для возврата в ту же сцену при ошибке загрузки.
    /// </summary>
    /// <param name="seconds">Длительность раскрытия, секунды.</param>
    /// <param name="onComplete">Callback по завершении раскрытия.</param>
    /// <param name="aborted">
    /// true — абортивный возврат (например, ошибка загрузки Continue): звук не играет бум-стем
    /// портала и мягко гасит переход. Визуально поведение не меняется.
    /// </param>
    public void Release(float seconds = DefaultRelease, Action? onComplete = null, bool aborted = false)
    {
        if (_phase == TransitionPhase.Idle)
        {
            return;
        }

        _releaseDuration = SanitizeDuration(seconds);
        _onComplete = onComplete;
        _onPeak = null;
        _onOpaque = null;
        BeginReleasePhase(aborted);
    }

    /// <summary>
    /// Совместимый вход: полный переход-портал длительностью <paramref name="durationSeconds"/>
    /// (35% поглощение, 30% удержание, 35% раскрытие). <paramref name="onComplete"/> вызывается
    /// по завершении; для смены сцены используйте <see cref="ChangeSceneAbsorb"/>.
    /// </summary>
    public void Play(float durationSeconds = DefaultDuration, Action? onComplete = null)
    {
        float total = float.IsFinite(durationSeconds)
            ? Mathf.Max(durationSeconds, MinDuration * 3.0f)
            : DefaultDuration;

        PlayAbsorb(total * 0.35f, total * 0.35f, total * 0.30f, null, onComplete);
    }

    /// <summary>
    /// Немедленно скрывает оверлей и останавливает переход без вызова callback.
    /// </summary>
    public void Stop()
    {
        if (_uiTimeline.IsActive)
        {
            ResetPlayback();
            UiTransitionStopped?.Invoke();
            return;
        }

        if (_phase == TransitionPhase.Idle)
        {
            return;
        }

        ResetPlayback();
        TransitionStopped?.Invoke();
    }

    /// <summary>
    /// Продвигает лёгкий UI-переход: timeline сам вызывает пик ровно один раз и сообщает о
    /// завершении; под непрозрачным порталом callback успевает подменить панель.
    /// </summary>
    private void ProcessUiTransition(double delta)
    {
        bool completed = _uiTimeline.Advance((float)delta, HandleUiPeakReached);
        if (completed)
        {
            // Сначала сбрасываем состояние, потом зовём callback: он может сразу запустить новый переход.
            Action? callback = _uiOnComplete;
            ResetPlayback();
            UiTransitionCompleted?.Invoke();
            callback?.Invoke();
            return;
        }

        if (_uiTimeline.IsActive)
        {
            ApplyUiTransitionFrame();
        }
    }

    private void HandleUiPeakReached()
    {
        Action? peak = _uiOnPeak;
        _uiOnPeak = null;
        peak?.Invoke();
    }

    private void ApplyUiTransitionFrame()
    {
        if (_material == null)
        {
            return;
        }

        _material.SetShaderParameter("absorb", _uiTimeline.Absorb);
        _material.SetShaderParameter("progress", Mathf.Clamp(_uiTimeline.Progress, 0.0f, 1.0f));
        _material.SetShaderParameter("intensity", 1.0f);
    }

    private void EnsureOverlayShown()
    {
        Visible = true;
        if (_rect != null)
        {
            _rect.MouseFilter = Control.MouseFilterEnum.Stop;
        }

        SetProcess(true);
    }

    /// <summary>
    /// Забирает незавершённый UI-переход под полноэкранную смену сцены: его пик и завершение
    /// будут выполнены в рамках сценного перехода, чтобы панели не остались в старом состоянии.
    /// </summary>
    private void CaptureUiTransitionForScene(out Action? uiPeak, out Action? uiComplete)
    {
        uiPeak = null;
        uiComplete = null;
        if (!_uiTimeline.IsActive)
        {
            return;
        }

        uiPeak = _uiOnPeak;
        uiComplete = _uiOnComplete;
        _uiOnPeak = null;
        _uiOnComplete = null;
        _uiTimeline.Cancel();
    }

    private static Action? Combine(Action? first, Action? second)
    {
        if (first == null)
        {
            return second;
        }

        if (second == null)
        {
            return first;
        }

        return () =>
        {
            first();
            second();
        };
    }

    private static bool IsHeadlessDisplay()
        => string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);

    private void StartAbsorbPhase(Action? onPeak, Action? onOpaque, Action? onComplete)
    {
        _phase = TransitionPhase.Absorbing;
        _elapsed = 0.0f;
        _currentAbsorb = 0.0f;
        _releaseStartAbsorb = 1.0f;
        _onPeak = onPeak;
        _onOpaque = onOpaque;
        _onComplete = onComplete;

        Visible = true;
        if (_rect != null)
        {
            _rect.MouseFilter = Control.MouseFilterEnum.Stop;
        }

        ApplyTransitionFrame();
        SetProcess(true);
        TransitionStarted?.Invoke(_absorbDuration, _releaseDuration);
    }

    private void BeginReleasePhase(bool aborted = false)
    {
        _phase = TransitionPhase.Releasing;
        _elapsed = 0.0f;
        _releaseStartAbsorb = _currentAbsorb;
        _holdIndefinitely = false;
        ReleaseStarted?.Invoke(_releaseDuration, aborted);
        ApplyTransitionFrame();
    }

    private void ApplyTransitionFrame()
    {
        if (_material == null)
        {
            return;
        }

        float progress;
        if (_phase == TransitionPhase.Absorbing)
        {
            progress = 0.5f * _currentAbsorb;
        }
        else if (_phase == TransitionPhase.Releasing && _releaseStartAbsorb > 0.0f)
        {
            float reverse = 1.0f - (_currentAbsorb / _releaseStartAbsorb);
            progress = 0.5f + 0.5f * Smooth01(reverse);
        }
        else
        {
            progress = 0.5f;
        }

        _material.SetShaderParameter("absorb", _currentAbsorb);
        _material.SetShaderParameter("progress", progress);
        _material.SetShaderParameter("intensity", 1.0f);
    }

    private static float Smooth01(float x)
    {
        x = Mathf.Clamp(x, 0.0f, 1.0f);
        return x * x * (3.0f - (2.0f * x));
    }

    private static float SanitizeDuration(float seconds)
    {
        return float.IsFinite(seconds) ? Mathf.Max(seconds, MinDuration) : DefaultAbsorb;
    }

    private bool SwapScene(string scenePath)
    {
        Error error = GetTree().ChangeSceneToFile(scenePath);
        if (error != Error.Ok)
        {
            GD.PushError($"WarpOverlay: не удалось сменить сцену на {scenePath}: {error}");
            return false;
        }

        return true;
    }

    private void ResetPlayback()
    {
        _phase = TransitionPhase.Idle;
        _elapsed = 0.0f;
        _currentAbsorb = 0.0f;
        _releaseStartAbsorb = 1.0f;
        _holdIndefinitely = false;
        _onPeak = null;
        _onOpaque = null;
        _onComplete = null;
        _uiTimeline.Cancel();
        _uiOnPeak = null;
        _uiOnComplete = null;
        SetProcess(false);

        if (_material != null)
        {
            _material.SetShaderParameter("absorb", 0.0f);
            _material.SetShaderParameter("progress", 0.0f);
            _material.SetShaderParameter("intensity", 0.0f);
        }

        if (_rect != null)
        {
            _rect.MouseFilter = Control.MouseFilterEnum.Ignore;
        }

        Visible = false;
    }

    private void UpdateResolution()
    {
        if (_material == null)
        {
            return;
        }

        Vector2 viewportSize = _viewport != null ? _viewport.GetVisibleRect().Size : Vector2.Zero;
        if (viewportSize.X < 1.0f || viewportSize.Y < 1.0f)
        {
            return;
        }

        if (viewportSize.IsEqualApprox(_lastResolution))
        {
            return;
        }

        _lastResolution = viewportSize;
        _material.SetShaderParameter("resolution", viewportSize);
    }
}
