using System;
using DarkSpace.Core.Audio;
using DarkSpace.Core.UI;
using DarkSpace.UI.Menus;
using Godot;

namespace DarkSpace.UI.Overlays;

/// <summary>
/// PS1-постобработка поверх всей игры: пикселизация, квантование палитры, дизеринг,
/// скан-линии, изгиб CRT/экрана, виньетка, зерно, bloom, хроматическая аберрация и смаз движения.
/// </summary>
/// <remarks>
/// <para>
/// Регистрируется как autoload, поэтому эффект работает во всех сценах (меню, карта, полёт, рынок)
/// без дублирования в каждой сцене. Слой <see cref="OverlayLayer"/> выше любого игрового UI.
/// </para>
/// <para>
/// Эффект читает уже отрисованный экран, поэтому он должен идти последним в кадре.
/// Базовое разрешение проекта — 640×480; на окне 1280×960 при <see cref="PixelSize"/> = 2
/// получается эффективное разрешение 320×240, как на PS1.
/// </para>
/// <para>
/// Значения uniform-ов приходят из <see cref="VisualEffectsProfile"/> (настройки игрока):
/// <see cref="Apply(VisualEffectsProfile, bool?)"/> обнуляет выключенные игроком эффекты,
/// поэтому шейдер не рисует их «полувключёнными». Для эффектов, которые нельзя сделать
/// в постобработке (дрожание вершин, Z-глубина PS1, фильтрация текстур), оверлей публикует
/// глобальные hook-параметры <see cref="VertexJitterParameter"/>, <see cref="ZDepthParameter"/>
/// и <see cref="NearestFilterParameter"/> — их читают шейдеры мира/поверхностей.
/// </para>
/// </remarks>
public partial class Ps1Overlay : Node
{
    /// <summary>Слой CanvasLayer для эффекта; выше игрового HUD.</summary>
    public const int OverlayLayer = 100;

    /// <summary>Глобальный hook-параметр: сила дрожания вершин (0 — выключено).</summary>
    public const string VertexJitterParameter = "ds_ps1_vertex_jitter";

    /// <summary>Глобальный hook-параметр: 1 — включён PS1-эффект Z-глубины.</summary>
    public const string ZDepthParameter = "ds_ps1_z_depth";

    /// <summary>Глобальный hook-параметр: 1 — текстуры фильтруются nearest (PS1), 0 — bilinear.</summary>
    public const string NearestFilterParameter = "ds_ps1_nearest_filter";

    private CanvasLayer _layer = null!;
    private ColorRect _rect = null!;
    private ShaderMaterial _material = null!;

    /// <summary>Размер «пикселя» в экранных точках (1 — выключить пикселизацию).</summary>
    public int PixelSize
    {
        get => (int)_material.GetShaderParameter("pixel_size");
        set => _material.SetShaderParameter(
            "pixel_size",
            Mathf.Clamp(value, VisualEffectsSettings.MinPixelSize, VisualEffectsSettings.MaxPixelSize));
    }

    /// <summary>Число уровней яркости на канал (0 или 1 — квантование выключено).</summary>
    public float ColorLevels
    {
        get => (float)_material.GetShaderParameter("color_levels");
        set => _material.SetShaderParameter(
            "color_levels",
            value <= 1f
                ? 0f
                : Mathf.Clamp(value, VisualEffectsSettings.MinColorLevels, VisualEffectsSettings.MaxColorLevels));
    }

    /// <summary>Сила дизеринга 0..1.</summary>
    public float DitherStrength
    {
        get => (float)_material.GetShaderParameter("dither_strength");
        set => _material.SetShaderParameter("dither_strength", Mathf.Clamp(value, 0.0f, 1.0f));
    }

    /// <summary>Включает или выключает эффект целиком (главный переключатель PS1 в настройках).</summary>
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

        RegisterWorldHooks();

        // Материал не возвращает значения шейдера по умолчанию через GetShaderParameter,
        // поэтому задаём их явно — иначе переключатель в настройках видит «выключено».
        Apply(VisualEffectsProfile.From(new VisualEffectsSettings()), enabled: true);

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

        SettingsStore.EnsureLoaded();
        Apply(SettingsStore.Current);
    }

    /// <summary>
    /// Применяет эффективный профиль к uniform-ам шейдера и hook-параметрам мира.
    /// </summary>
    /// <param name="profile">Профиль из настроек игрока (<see cref="VisualEffectsProfile.From"/>).</param>
    /// <param name="enabled">
    /// Главный переключатель PS1-постобработки; <see langword="null"/> — оставить текущее значение.
    /// </param>
    public void Apply(VisualEffectsProfile profile, bool? enabled = null)
    {
        if (_material is null)
        {
            return;
        }

        ArgumentNullException.ThrowIfNull(profile);
        if (enabled.HasValue)
        {
            EffectEnabled = enabled.Value;
        }

        PixelSize = profile.PixelSize;
        ColorLevels = profile.ColorLevels;
        DitherStrength = profile.DitherStrength;
        _material.SetShaderParameter("scanline_strength", profile.ScanlineStrength);
        _material.SetShaderParameter("curvature", profile.CrtCurvature);
        _material.SetShaderParameter("screen_curvature", profile.ScreenCurvature);
        _material.SetShaderParameter("vignette_strength", profile.VignetteStrength);
        _material.SetShaderParameter("grain_strength", profile.GrainStrength);
        _material.SetShaderParameter("bloom_strength", profile.BloomStrength);
        _material.SetShaderParameter("chroma_strength", profile.ChromaticAberration);
        _material.SetShaderParameter("motion_blur", profile.MotionBlur);

        ApplyWorldHooks(profile);
    }

    /// <summary>Применяет профиль из текущих настроек игры (главный переключатель — <c>Ps1Enabled</c>).</summary>
    /// <param name="settings">Настройки игры.</param>
    public void Apply(GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Apply(VisualEffectsProfile.From(settings.VisualEffects), settings.Ps1Enabled);
    }

    /// <summary>Создаёт глобальные параметры шейдеров, которые читают шейдеры мира (один раз за процесс).</summary>
    private static void RegisterWorldHooks()
    {
        AddGlobalFloat(VertexJitterParameter);
        AddGlobalFloat(ZDepthParameter);
        AddGlobalFloat(NearestFilterParameter);
    }

    private static void AddGlobalFloat(string name)
    {
        RenderingServer.GlobalShaderParameterAdd(
            name,
            RenderingServer.GlobalShaderParameterType.Float,
            0f);
    }

    private static void ApplyWorldHooks(VisualEffectsProfile profile)
    {
        RenderingServer.GlobalShaderParameterSet(VertexJitterParameter, profile.VertexJitter);
        RenderingServer.GlobalShaderParameterSet(ZDepthParameter, profile.ZDepthEnabled ? 1f : 0f);
        RenderingServer.GlobalShaderParameterSet(NearestFilterParameter, profile.NearestTextureFiltering ? 1f : 0f);
    }
}