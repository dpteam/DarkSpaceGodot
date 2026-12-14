using Godot;

namespace DarkSpace.UI.Overlays;

/// <summary>
/// Процедурный фон «гиперпространственный кондуит»: полёт по шестигранному энергетическому
/// туннелю (порт шейдера <c>conduit.hlsl</c> из DEMOMEME).
/// </summary>
/// <remarks>
/// <para>
/// Самодостаточный <see cref="CanvasLayer"/>: сам создаёт полноэкранный <see cref="ColorRect"/> с
/// <see cref="ShaderMaterial"/> (<c>res://assets/shaders/conduit_tunnel.gdshader</c>) и живёт на слое
/// <see cref="BackdropLayer"/> — под <see cref="Ps1Overlay"/> (слой 100), но над 3D-сценой и обычным
/// CanvasLayer (слой 0). Ввод не перехватывает: <see cref="Control.MouseFilterEnum.Ignore"/>.
/// </para>
/// <para>
/// Шейдер не использует <c>TIME</c>: локальное время (<c>time</c>) двигает этот класс в
/// <see cref="_Process"/>, поэтому <see cref="Paused"/> и <see cref="Speed"/> работают предсказуемо.
/// Юниформ <c>resolution</c> обновляется по сигналу <see cref="Viewport.SizeChanged"/>.
/// </para>
/// </remarks>
public partial class ConduitBackdrop : CanvasLayer
{
    /// <summary>Слой CanvasLayer фона: выше мира (0), ниже <see cref="Ps1Overlay.OverlayLayer"/> (100).</summary>
    public const int BackdropLayer = 90;

    /// <summary>Верхняя граница множителя <see cref="Speed"/>.</summary>
    private const float MaxSpeed = 16.0f;

    /// <summary>Предел шага времени за кадр: после подвисания туннель не «прыгает» вперёд.</summary>
    private const float MaxFrameDelta = 0.1f;

    /// <summary>Скорость спада бита (единиц 0..1 в секунду) после <see cref="PulseBeat"/>.</summary>
    private const float BeatDecayPerSecond = 3.0f;

    private const string TunnelShaderPath = "res://assets/shaders/conduit_tunnel.gdshader";

    private static readonly Vector2 DefaultResolution = new(640.0f, 480.0f);

    private ShaderMaterial? _material;
    private Viewport? _viewport;

    private float _time;
    private float _speed = 1.0f;
    private float _progress;
    private float _beat;
    private bool _paused;
    private bool _active = true;

    /// <summary>
    /// Множитель скорости анимации: 1 — обычная, 0 — туннель замирает (кадр остаётся на экране).
    /// Значение ограничено диапазоном 0..<see cref="MaxSpeed"/>.
    /// </summary>
    public float Speed
    {
        get => _speed;
        set => _speed = Mathf.Clamp(value, 0.0f, MaxSpeed);
    }

    /// <summary>Прогресс сцены/загрузки 0..1; на 0.505..0.665 шейдер даёт вспышку гиперпрыжка.</summary>
    public float Progress
    {
        get => _progress;
        set => SetProgress(value);
    }

    /// <summary>Текущий конверт бита 0..1 (пульсация колец, ударная волна, дыхание ядра).</summary>
    public float Beat => _beat;

    /// <summary>Накопленное локальное время шейдера в секундах.</summary>
    public float ElapsedTime => _time;

    /// <summary>Пауза: локальное время и спад бита не двигаются, текущий кадр остаётся на экране.</summary>
    public bool Paused
    {
        get => _paused;
        set
        {
            _paused = value;
            UpdateProcessing();
        }
    }

    /// <summary>Активность фона: неактивный слой скрыт и не тратит кадры на обновление шейдера.</summary>
    public bool Active => _active;

    /// <inheritdoc />
    public override void _EnterTree()
    {
        _viewport = GetViewport();
        if (_viewport != null)
        {
            _viewport.SizeChanged += OnViewportSizeChanged;
        }
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_viewport != null)
        {
            _viewport.SizeChanged -= OnViewportSizeChanged;
        }

        _viewport = null;
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        _material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>(TunnelShaderPath),
        };

        // Материал не отдаёт значения шейдера по умолчанию через GetShaderParameter,
        // поэтому стартовые значения выставляем явно — как в Ps1Overlay.
        _material.SetShaderParameter("time", _time);
        _material.SetShaderParameter("progress", _progress);
        _material.SetShaderParameter("beat", _beat);
        _material.SetShaderParameter("resolution", DefaultResolution);

        var rect = new ColorRect
        {
            Name = "ConduitTunnel",
            Color = Colors.White,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = _material,
        };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(rect);

        Layer = BackdropLayer;
        Visible = _active;

        UpdateResolution();
        UpdateProcessing();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_active || _paused || _material == null)
        {
            return;
        }

        // Ограничиваем шаг: после подвисания или возврата из паузы туннель не телепортируется.
        float dt = Mathf.Min((float)delta, MaxFrameDelta);
        _time += dt * _speed;
        _material.SetShaderParameter("time", _time);

        if (_beat > 0.0f)
        {
            _beat = Mathf.Max(0.0f, _beat - (dt * BeatDecayPerSecond));
            _material.SetShaderParameter("beat", _beat);
        }
    }

    /// <summary>Задаёт прогресс 0..1 (значение обрезается по диапазону).</summary>
    /// <param name="p">Доля выполнения: 0 — начало, 1 — конец.</param>
    public void SetProgress(float p)
    {
        _progress = Mathf.Clamp(p, 0.0f, 1.0f);
        _material?.SetShaderParameter("progress", _progress);
    }

    /// <summary>Задаёт конверт бита 0..1 напрямую (например, от метронома или таймера).</summary>
    /// <param name="value">Сила бита: 0 — покой, 1 — пик.</param>
    public void SetBeat(float value)
    {
        _beat = Mathf.Clamp(value, 0.0f, 1.0f);
        _material?.SetShaderParameter("beat", _beat);
    }

    /// <summary>
    /// Даёт бит-импульс: конверт поднимается до <paramref name="strength"/> и затем сам спадает
    /// в <see cref="_Process"/> со скоростью <see cref="BeatDecayPerSecond"/>.
    /// </summary>
    /// <param name="strength">Начальная сила импульса 0..1.</param>
    public void PulseBeat(float strength = 1.0f)
    {
        SetBeat(Mathf.Max(_beat, strength));
    }

    /// <summary>Включает или выключает фон: скрывает слой и останавливает обновление времени.</summary>
    /// <param name="active"><see langword="true"/> — показывать и анимировать; <see langword="false"/> — скрыть.</param>
    public void SetActive(bool active)
    {
        _active = active;
        Visible = active;
        UpdateProcessing();
    }

    private void UpdateProcessing()
    {
        SetProcess(_active && !_paused);
    }

    private void OnViewportSizeChanged()
    {
        UpdateResolution();
    }

    private void UpdateResolution()
    {
        if (_material == null)
        {
            return;
        }

        Vector2 size = _viewport != null ? _viewport.GetVisibleRect().Size : DefaultResolution;
        _material.SetShaderParameter(
            "resolution",
            new Vector2(Mathf.Max(1.0f, size.X), Mathf.Max(1.0f, size.Y)));
    }
}
