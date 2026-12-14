using System;
using Godot;

namespace DarkSpace.UI.Overlays;

/// <summary>
/// Полноэкранный оверлей гиперпространственного перехода («варп»): процедурный звёздный
/// туннель на шейдере <c>assets/shaders/warp_tunnel.gdshader</c>.
/// </summary>
/// <remarks>
/// <para>
/// Слой <see cref="OverlayLayer"/> = 90 намеренно ниже <see cref="Ps1Overlay"/> (100):
/// так туннель попадает под пикселизацию, квантование и дизеринг PS1-постобработки.
/// </para>
/// <para>
/// Оверлей самодостаточен: сцена содержит только корневой <see cref="CanvasLayer"/> со скриптом,
/// а <see cref="ColorRect"/> с материалом создаётся в <c>_Ready</c>. Поэтому он работает
/// и как ребёнок сцены / autoload, и при ручном создании через <c>new WarpOverlay()</c>.
/// </para>
/// <para>
/// Переход анимируется в <c>_Process</c>: <c>progress</c> растёт линейно 0..1, а <c>intensity</c>
/// (альфа оверлея) плавно нарастает первые 25% времени, держится на 1 и плавно гаснет последние
/// 25%. По завершении оверлей скрывается и один раз вызывает callback.
/// </para>
/// </remarks>
public partial class WarpOverlay : CanvasLayer
{
    /// <summary>Слой CanvasLayer оверлея; ниже <see cref="Ps1Overlay.OverlayLayer"/> (100).</summary>
    public const int OverlayLayer = 90;

    /// <summary>Длительность перехода по умолчанию, секунды.</summary>
    public const float DefaultDuration = 1.0f;

    /// <summary>Минимально допустимая длительность перехода, секунды.</summary>
    public const float MinDuration = 0.05f;

    private const string ShaderPath = "res://assets/shaders/warp_tunnel.gdshader";

    // Доли таймлайна: 0..0.25 — плавное появление, 0.25..0.75 — удержание, 0.75..1 — затухание.
    private const float FadeInEnd = 0.25f;
    private const float FadeOutStart = 0.75f;

    // Стартовые значения uniform-ов (продублированы в шейдере, чтобы C# и GLSL не разъезжались).
    private const float InitialTravelSpeed = 3.0f;
    private const float InitialStreakBrightness = 1.7f;
    private const float InitialRayStrength = 0.45f;
    private const float InitialBandStrength = 0.55f;
    private const float InitialCenterGlow = 1.4f;

    private ColorRect? _rect;
    private ShaderMaterial? _material;
    private Viewport? _viewport;

    private Action? _onComplete;
    private float _elapsed;
    private bool _playing;
    private Vector2 _lastResolution;

    /// <summary>Длительность текущего (или последнего) перехода в секундах.</summary>
    public float Duration { get; private set; } = DefaultDuration;

    /// <summary>Идёт ли переход прямо сейчас.</summary>
    public bool IsPlaying => _playing;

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
        Visible = _playing;

        _material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>(ShaderPath),
        };
        _material.SetShaderParameter("progress", 0.0f);
        _material.SetShaderParameter("intensity", 0.0f);
        _material.SetShaderParameter("travel_speed", InitialTravelSpeed);
        _material.SetShaderParameter("streak_brightness", InitialStreakBrightness);
        _material.SetShaderParameter("ray_strength", InitialRayStrength);
        _material.SetShaderParameter("band_strength", InitialBandStrength);
        _material.SetShaderParameter("center_glow", InitialCenterGlow);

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

        // Play() мог быть вызван до попадания в дерево — досоздаём кадр и включаем процесс.
        if (_playing)
        {
            ApplyFrame(0.0f);
        }

        SetProcess(_playing);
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
        if (!_playing)
        {
            return;
        }

        _elapsed += (float)delta;
        float timeline = _elapsed / Duration;
        if (timeline >= 1.0f)
        {
            // Сначала сбрасываем состояние, потом зовём callback: он может сразу запустить новый Play().
            Action? callback = _onComplete;
            ResetPlayback();
            callback?.Invoke();
            return;
        }

        ApplyFrame(timeline);
    }

    /// <summary>
    /// Запускает переход-варп. Если переход уже шёл, он перезапускается с начала, а предыдущий
    /// callback отменяется (не вызывается).
    /// </summary>
    /// <param name="durationSeconds">
    /// Длительность в секундах; нечисловые значения заменяются на <see cref="DefaultDuration"/>,
    /// слишком малые поднимаются до <see cref="MinDuration"/>.
    /// </param>
    /// <param name="onComplete">Обратный вызов по завершении перехода; вызывается один раз.</param>
    public void Play(float durationSeconds = DefaultDuration, Action? onComplete = null)
    {
        Duration = float.IsFinite(durationSeconds) ? Mathf.Max(durationSeconds, MinDuration) : DefaultDuration;
        _onComplete = onComplete;
        _elapsed = 0.0f;
        _playing = true;
        Visible = true;

        if (_material != null)
        {
            ApplyFrame(0.0f);
        }

        SetProcess(true);
    }

    /// <summary>
    /// Немедленно скрывает оверлей и останавливает переход без вызова callback.
    /// </summary>
    public void Stop()
    {
        ResetPlayback();
    }

    // Альфа оверлея: smoothstep-нарастание первые 25%, удержание, smoothstep-затухание последние 25%.
    private static float ComputeEnvelope(float timeline)
    {
        if (timeline < FadeInEnd)
        {
            return Smooth01(timeline / FadeInEnd);
        }

        if (timeline > FadeOutStart)
        {
            return 1.0f - Smooth01((timeline - FadeOutStart) / (1.0f - FadeOutStart));
        }

        return 1.0f;
    }

    private static float Smooth01(float x)
    {
        x = Mathf.Clamp(x, 0.0f, 1.0f);
        return x * x * (3.0f - (2.0f * x));
    }

    private void ApplyFrame(float timeline)
    {
        if (_material == null)
        {
            return;
        }

        _material.SetShaderParameter("progress", timeline);
        _material.SetShaderParameter("intensity", ComputeEnvelope(timeline));
    }

    private void ResetPlayback()
    {
        _playing = false;
        _onComplete = null;
        _elapsed = 0.0f;
        SetProcess(false);

        if (_material != null)
        {
            _material.SetShaderParameter("progress", 0.0f);
            _material.SetShaderParameter("intensity", 0.0f);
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
