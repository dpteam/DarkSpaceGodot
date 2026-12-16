using System;
using DarkSpace.Core.PlayerEditor;
using DarkSpace.Gameplay;
using DarkSpace.Gameplay.Visuals;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// 3D-сцена превью колобка-пилота для редактора: <see cref="SubViewportContainer"/> +
/// <see cref="SubViewport"/> с собственным миром (<c>OwnWorld3D</c>), тёмным космическим фоном,
/// подиумом, процедурными звёздами, трёхточечным светом (тёплый key, холодный fill, бирюзовый rim)
/// и орбитальной <see cref="Camera3D"/>. Внешних ассетов и шейдеров нет.
/// </summary>
/// <remarks>
/// <para>
/// Контейнер создаётся прозрачным для ввода (<see cref="Control.MouseFilterEnum.Ignore"/>): мышь
/// над областью превью обрабатывает сама панель редактора (вращение/зум), поэтому события не
/// конфликтуют со списком и кнопками. Рендер выключается (<c>RenderTargetUpdateMode = Disabled</c>),
/// пока панель закрыта.
/// </para>
/// <para>
/// На слабых устройствах (<see cref="PlatformProfile.LowSpec"/>) <c>StretchShrink = 2</c> уменьшает
/// разрешение рендера вдвое (пиксельный PS1-вид и меньше нагрузки на GPU), а модель строится с
/// меньшим числом сегментов. В headless-режиме узлы создаются без ошибок (рендер отключён движком).
/// </para>
/// </remarks>
public sealed class PlayerEditorPreview3D
{
    /// <summary>Вертикальный угол обзора камеры превью, градусы.</summary>
    public const float FieldOfView = 34.0f;

    /// <summary>Точка, вокруг которой вращается камера (центр модели).</summary>
    public static readonly Vector3 CameraTarget = new(0.0f, 0.95f, 0.0f);

    private const int StarCountNormal = 30;
    private const int StarCountLowSpec = 12;
    private const float ShadowBaseRadius = 0.54f;
    private const float PodiumRadius = 0.94f;

    private readonly bool _lowSpec;
    private readonly int _shrink;
    private readonly SubViewportContainer _view;
    private readonly SubViewport _viewport;
    private readonly Node3D _world;
    private readonly Camera3D _camera;
    private readonly PilotAvatar3D _avatar;
    private readonly MeshInstance3D _shadow;
    private bool _active;

    /// <summary>Корневой узел превью (<see cref="SubViewportContainer"/>), добавляется в панель.</summary>
    public SubViewportContainer View => _view;

    /// <summary>Процедурная 3D-модель пилота.</summary>
    public PilotAvatar3D Avatar => _avatar;

    /// <summary>Камера 3D-сцены превью.</summary>
    public Camera3D Camera => _camera;

    /// <summary>Используется ли упрощённый режим рендера (<see cref="PlatformProfile.LowSpec"/>).</summary>
    public bool LowSpec => _lowSpec;

    /// <summary>Строит 3D-сцену превью (узлы ещё не в дереве; добавьте <see cref="View"/> в панель).</summary>
    public PlayerEditorPreview3D()
    {
        _lowSpec = PlatformProfile.LowSpec;
        _shrink = _lowSpec ? 2 : 1;

        _view = new SubViewportContainer
        {
            Name = "PreviewView",
            Stretch = true,
            StretchShrink = _shrink,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            FocusMode = Control.FocusModeEnum.None,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };

        _viewport = new SubViewport
        {
            Name = "PreviewViewport",
            Size = new Vector2I(262, 234),
            OwnWorld3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
            Msaa3D = Viewport.Msaa.Disabled,
            ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled,
            GuiDisableInput = true,
            HandleInputLocally = false,
        };
        _view.AddChild(_viewport);

        _world = new Node3D { Name = "PreviewWorld" };
        _viewport.AddChild(_world);

        var environmentNode = new WorldEnvironment { Name = "PreviewEnvironment" };
        environmentNode.Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.016f, 0.023f, 0.048f, 1.0f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.32f, 0.39f, 0.58f, 1.0f),
            AmbientLightEnergy = 0.52f,
            TonemapMode = Godot.Environment.ToneMapper.Linear,
            GlowEnabled = false,
            SsaoEnabled = false,
            SsilEnabled = false,
            FogEnabled = false,
        };
        _world.AddChild(environmentNode);

        AddLight("KeyLight", new Color(1.0f, 0.86f, 0.68f), 1.28f, new Vector3(-42.0f, 32.0f, 0.0f));
        AddLight("FillLight", new Color(0.38f, 0.68f, 1.0f), 0.58f, new Vector3(-16.0f, -115.0f, 0.0f));
        AddLight("RimLight", new Color(0.20f, 0.86f, 1.0f), 0.90f, new Vector3(-26.0f, 168.0f, 0.0f));

        BuildPodium(out _shadow);
        BuildStars();

        _avatar = new PilotAvatar3D(_lowSpec);
        _world.AddChild(_avatar.Root);

        _camera = new Camera3D
        {
            Name = "PreviewCamera",
            Current = true,
            Fov = FieldOfView,
            Near = 0.05f,
            Far = 80.0f,
        };
        _world.AddChild(_camera);
    }

    /// <summary>Задаёт прямоугольник (в логических координатах панели), занимаемый 3D-вьюпортом.</summary>
    /// <param name="rect">Область внутри рамки превью.</param>
    public void SetBounds(Rect2 rect)
    {
        if (rect.Size.X < 1.0f || rect.Size.Y < 1.0f)
        {
            return;
        }

        Vector2 position = new(MathF.Round(rect.Position.X), MathF.Round(rect.Position.Y));
        Vector2 size = new(MathF.Round(rect.Size.X), MathF.Round(rect.Size.Y));
        _view.Position = position;
        _view.Size = size;
        var resolution = new Vector2I(
            Math.Max(1, (int)MathF.Round(size.X / _shrink)),
            Math.Max(1, (int)MathF.Round(size.Y / _shrink)));
        if (_viewport.Size != resolution)
        {
            _viewport.Size = resolution;
        }
    }

    /// <summary>Включает или выключает обновление рендера внутреннего вьюпорта.</summary>
    /// <param name="active">Рендерить ли 3D-сцену.</param>
    public void SetActive(bool active)
    {
        if (_active == active)
        {
            return;
        }

        _active = active;
        _viewport.RenderTargetUpdateMode = active ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
    }

    /// <summary>Пересобирает 3D-модель под внешность пилота и масштабирует тень на подиуме.</summary>
    /// <param name="appearance">Внешность пилота.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="appearance"/> равен <see langword="null"/>.</exception>
    public void SetAppearance(PilotAppearance appearance) => SetAppearance(appearance, null);

    /// <summary>
    /// Пересобирает 3D-модель под внешность и надетые секретные предметы (находки из мира).
    /// </summary>
    /// <param name="appearance">Внешность пилота.</param>
    /// <param name="secrets">Коллекция находок (может быть <see langword="null"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="appearance"/> равен <see langword="null"/>.</exception>
    public void SetAppearance(PilotAppearance appearance, SecretCosmeticsState? secrets)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        _avatar.Apply(appearance, secrets);
        float shadowScale = Math.Clamp(0.86f * appearance.BodyScale * (0.82f + (0.20f * appearance.BodyThickness)), 0.65f, 1.25f);
        _shadow.Scale = new Vector3(shadowScale, 1.0f, shadowScale);
    }

    /// <summary>Применяет состояние орбитальной камеры (позиция и направление взгляда на цель).</summary>
    /// <param name="state">Чистое состояние камеры превью.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public void UpdateCamera(PilotPreviewCamera state)
    {
        ArgumentNullException.ThrowIfNull(state);
        (float x, float y, float z) = state.OrbitOffset();
        Vector3 eye = CameraTarget + new Vector3(x, y, z);
        Vector3 forward = (CameraTarget - eye).Normalized();
        Vector3 right = forward.Cross(Vector3.Up);
        if (right.LengthSquared() < 0.000001f)
        {
            right = Vector3.Right;
        }

        right = right.Normalized();
        Vector3 up = right.Cross(forward).Normalized();
        _camera.Transform = new Transform3D(new Basis(right, up, -forward), eye);
    }

    /// <summary>Продвигает лёгкую idle-анимацию модели (дыхание, моргание).</summary>
    /// <param name="seconds">Время анимации, с.</param>
    public void Advance(float seconds) => _avatar.Advance(seconds);

    private void AddLight(string name, Color color, float energy, Vector3 rotationDegrees)
    {
        var light = new DirectionalLight3D
        {
            Name = name,
            LightColor = color,
            LightEnergy = energy,
            ShadowEnabled = false,
            RotationDegrees = rotationDegrees,
        };
        _world.AddChild(light);
    }

    private void BuildPodium(out MeshInstance3D shadow)
    {
        StandardMaterial3D podiumMat = Lit(new Color(0.075f, 0.11f, 0.20f, 1.0f));
        StandardMaterial3D podiumBaseMat = Lit(new Color(0.045f, 0.065f, 0.12f, 1.0f));
        StandardMaterial3D rimMat = Lit(new Color(0.16f, 0.86f, 0.95f, 1.0f), 0.85f);
        StandardMaterial3D ringMat = Lit(new Color(0.10f, 0.36f, 0.48f, 1.0f), 0.35f);
        StandardMaterial3D shadowMat = new()
        {
            AlbedoColor = new Color(0.012f, 0.018f, 0.036f, 1.0f),
            Roughness = 1.0f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };

        var podium = new MeshInstance3D
        {
            Name = "Podium",
            Mesh = new CylinderMesh
            {
                TopRadius = PodiumRadius,
                BottomRadius = PodiumRadius * 0.96f,
                Height = 0.10f,
                RadialSegments = _lowSpec ? 12 : 24,
                Rings = 1,
            },
            MaterialOverride = podiumMat,
            Position = new Vector3(0.0f, -0.05f, 0.0f),
        };
        _world.AddChild(podium);

        var baseStep = new MeshInstance3D
        {
            Name = "PodiumBase",
            Mesh = new CylinderMesh
            {
                TopRadius = PodiumRadius * 1.10f,
                BottomRadius = PodiumRadius * 1.16f,
                Height = 0.09f,
                RadialSegments = _lowSpec ? 12 : 24,
                Rings = 1,
            },
            MaterialOverride = podiumBaseMat,
            Position = new Vector3(0.0f, -0.145f, 0.0f),
        };
        _world.AddChild(baseStep);

        var rim = new MeshInstance3D
        {
            Name = "PodiumRim",
            Mesh = new TorusMesh
            {
                InnerRadius = PodiumRadius - 0.035f,
                OuterRadius = PodiumRadius + 0.035f,
                Rings = _lowSpec ? 12 : 28,
                RingSegments = _lowSpec ? 4 : 6,
            },
            MaterialOverride = rimMat,
            Position = new Vector3(0.0f, 0.0f, 0.0f),
        };
        _world.AddChild(rim);

        var innerRing = new MeshInstance3D
        {
            Name = "PodiumRing",
            Mesh = new TorusMesh
            {
                InnerRadius = 0.68f,
                OuterRadius = 0.715f,
                Rings = _lowSpec ? 10 : 24,
                RingSegments = 4,
            },
            MaterialOverride = ringMat,
            Position = new Vector3(0.0f, 0.003f, 0.0f),
        };
        _world.AddChild(innerRing);

        shadow = new MeshInstance3D
        {
            Name = "AvatarShadow",
            Mesh = new CylinderMesh
            {
                TopRadius = ShadowBaseRadius,
                BottomRadius = ShadowBaseRadius,
                Height = 0.012f,
                RadialSegments = _lowSpec ? 10 : 20,
                Rings = 1,
            },
            MaterialOverride = shadowMat,
            Position = new Vector3(0.0f, 0.008f, 0.0f),
        };
        _world.AddChild(shadow);
    }

    private void BuildStars()
    {
        int count = _lowSpec ? StarCountLowSpec : StarCountNormal;
        var center = new Vector3(0.0f, 0.95f, 0.0f);
        Color[] colors =
        {
            new(0.82f, 0.90f, 1.0f),
            new(0.56f, 0.84f, 0.98f),
            new(1.0f, 0.86f, 0.66f),
            new(0.66f, 0.74f, 0.92f),
        };
        for (int i = 0; i < count; i++)
        {
            // Детерминированное «золотое» распределение точек по сфере (без ГПСЧ).
            float angle = i * 2.3999632f;
            float zFraction = 1.0f - (2.0f * (i + 0.5f) / count);
            float ringRadius = MathF.Sqrt(MathF.Max(0.0f, 1.0f - (zFraction * zFraction)));
            var direction = new Vector3(
                MathF.Cos(angle) * ringRadius,
                zFraction,
                MathF.Sin(angle) * ringRadius);
            float distance = 15.0f + ((i % 5) * 1.4f);
            float size = 0.035f + ((i % 4) * 0.018f);
            Color color = colors[i % colors.Length];
            var star = new MeshInstance3D
            {
                Name = "Star",
                Mesh = new SphereMesh
                {
                    Radius = size,
                    Height = size * 2.0f,
                    RadialSegments = 4,
                    Rings = 2,
                },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = color,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                },
                Position = center + (direction * distance),
            };
            _world.AddChild(star);
        }
    }

    private static StandardMaterial3D Lit(Color color, float emission = 0.0f)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            Roughness = 0.95f,
            Metallic = 0.0f,
            MetallicSpecular = 0.08f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel,
        };
        if (emission > 0.0f)
        {
            material.EmissionEnabled = true;
            material.Emission = color;
            material.EmissionEnergyMultiplier = emission;
        }

        return material;
    }
}
