using Godot;

namespace DarkSpace.UI.Overlays;

/// <summary>
/// PS1-постобработка поверх всей игры: пикселизация, квантование цвета и дизеринг.
/// </summary>
/// <remarks>
/// <para>
/// Регистрируется как autoload, поэтому эффект работает во всех сценах (меню, карта, полёт, рынок)
/// без дублирования в каждой сцене. Слой <see cref="OverlayLayer"/> выше любого игрового UI.
/// </para>
/// <para>
/// Эффект читает уже отрисованный экран, поэтому он должен идти последним в кадре.
/// Базовое разрешение проекта — 640×480; на окне 1280×960 при <see cref="PixelSize"/> = 4
/// получается эффективное разрешение 320×240, как на PS1.
/// </para>
/// </remarks>
public partial class Ps1Overlay : Node
{
    /// <summary>Слой CanvasLayer для эффекта; выше игрового HUD.</summary>
    public const int OverlayLayer = 100;

    private CanvasLayer _layer = null!;
    private ColorRect _rect = null!;
    private ShaderMaterial _material = null!;

    /// <summary>Размер «пикселя» в экранных точках (1 — выключить пикселизацию).</summary>
    public int PixelSize
    {
        get => (int)_material.GetShaderParameter("pixel_size");
        set => _material.SetShaderParameter("pixel_size", Mathf.Max(1, value));
    }

    /// <summary>Число уровней яркости на канал.</summary>
    public float ColorLevels
    {
        get => (float)_material.GetShaderParameter("color_levels");
        set => _material.SetShaderParameter("color_levels", Mathf.Max(2.0f, value));
    }

    /// <summary>Сила дизеринга 0..1.</summary>
    public float DitherStrength
    {
        get => (float)_material.GetShaderParameter("dither_strength");
        set => _material.SetShaderParameter("dither_strength", Mathf.Clamp(value, 0.0f, 1.0f));
    }

    /// <summary>Включает или выключает эффект.</summary>
    public bool EffectEnabled
    {
        get => (bool)_material.GetShaderParameter("enabled");
        set => _material.SetShaderParameter("enabled", value);
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        _material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://assets/shaders/ps1_postprocess.gdshader"),
        };

        // Материал не возвращает значения шейдера по умолчанию через GetShaderParameter,
        // поэтому задаём их явно — иначе переключатель в настройках видит «выключено».
        _material.SetShaderParameter("pixel_size", 2);
        _material.SetShaderParameter("color_levels", 14.0f);
        _material.SetShaderParameter("dither_strength", 0.35f);
        _material.SetShaderParameter("enabled", true);
        _material.SetShaderParameter("scanline_strength", 0.03f);
        _material.SetShaderParameter("vignette_strength", 0.16f);

        _rect = new ColorRect
        {
            Name = "Ps1PostProcess",
            Color = Colors.White,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = _material,
        };
        _rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        _layer = new CanvasLayer { Name = "Ps1Layer", Layer = OverlayLayer };
        _layer.AddChild(_rect);
        AddChild(_layer);
    }
}
