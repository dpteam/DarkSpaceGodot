using System;
using System.Collections.Generic;
using DarkSpace.Core.ShipMarket;
using DarkSpace.Core.Shipyard;
using DarkSpace.Gameplay;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// 3D-сцена превью корабля для панели верфи: <see cref="SubViewportContainer"/> +
/// <see cref="SubViewport"/> с собственным миром, тёмным космосом, подиумом, звёздами,
/// трёхточечным светом и орбитальной камерой. Модель корабля строится процедурно из
/// примитивов по <see cref="ShipBuild"/> (корпус, кабина, двигатель, крылья, навеска, окраска,
/// эмблема-глиф). Внешних ассетов и шейдеров нет.
/// </summary>
/// <remarks>
/// Контейнер прозрачен для ввода (<see cref="Control.MouseFilterEnum.Ignore"/>): вращение и зум
/// обрабатывает сама панель. На слабых устройствах (<see cref="PlatformProfile.LowSpec"/>)
/// разрешение рендера уменьшается вдвое, а модель строится с меньшим числом сегментов.
/// </remarks>
internal sealed class ShipyardPreviewScene
{
    private const int StarCountNormal = 28;
    private const int StarCountLowSpec = 12;
    private const float PodiumRadius = 1.12f;

    private static readonly Vector3 CameraTarget = new(0.0f, 0.04f, 0.0f);

    private readonly bool _lowSpec;
    private readonly int _shrink;
    private readonly SubViewportContainer _view;
    private readonly SubViewport _viewport;
    private readonly Node3D _world;
    private readonly Camera3D _camera;
    private Node3D? _model;
    private string _signature = string.Empty;
    private bool _active;

    /// <summary>Корневой узел превью (<see cref="SubViewportContainer"/>), добавляется в панель.</summary>
    public SubViewportContainer View => _view;

    /// <summary>Камера 3D-сцены превью.</summary>
    public Camera3D Camera => _camera;

    /// <summary>Используется ли упрощённый режим рендера.</summary>
    public bool LowSpec => _lowSpec;

    /// <summary>Строит 3D-сцену превью (узлы ещё не в дереве; добавьте <see cref="View"/> в панель).</summary>
    public ShipyardPreviewScene()
    {
        _lowSpec = PlatformProfile.LowSpec;
        _shrink = _lowSpec ? 2 : 1;

        _view = new SubViewportContainer
        {
            Name = "ShipPreviewView",
            Stretch = true,
            StretchShrink = _shrink,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            FocusMode = Control.FocusModeEnum.None,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };

        _viewport = new SubViewport
        {
            Name = "ShipPreviewViewport",
            Size = new Vector2I(270, 160),
            OwnWorld3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
            Msaa3D = Viewport.Msaa.Disabled,
            ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled,
            GuiDisableInput = true,
            HandleInputLocally = false,
        };
        _view.AddChild(_viewport);

        _world = new Node3D { Name = "ShipPreviewWorld" };
        _viewport.AddChild(_world);

        var environmentNode = new WorldEnvironment { Name = "ShipPreviewEnvironment" };
        environmentNode.Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.014f, 0.022f, 0.045f, 1.0f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.34f, 0.42f, 0.60f, 1.0f),
            AmbientLightEnergy = 0.55f,
            TonemapMode = Godot.Environment.ToneMapper.Linear,
            GlowEnabled = false,
            SsaoEnabled = false,
            SsilEnabled = false,
            FogEnabled = false,
        };
        _world.AddChild(environmentNode);

        AddLight("KeyLight", new Color(1.0f, 0.86f, 0.68f), 1.25f, new Vector3(-40.0f, 34.0f, 0.0f));
        AddLight("FillLight", new Color(0.38f, 0.68f, 1.0f), 0.55f, new Vector3(-18.0f, -112.0f, 0.0f));
        AddLight("RimLight", new Color(0.20f, 0.86f, 1.0f), 0.85f, new Vector3(-28.0f, 164.0f, 0.0f));

        BuildPodium();
        BuildStars();

        _camera = new Camera3D
        {
            Name = "ShipPreviewCamera",
            Current = true,
            Fov = 34.0f,
            Near = 0.05f,
            Far = 90.0f,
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

    /// <summary>Применяет состояние орбитальной камеры к <see cref="Camera3D"/>.</summary>
    /// <param name="state">Чистое состояние камеры превью.</param>
    public void UpdateCamera(ShipyardPreviewCamera state)
    {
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

    /// <summary>
    /// Пересобирает модель корабля, если сборка изменилась (сравнение по сигнатуре JSON).
    /// </summary>
    /// <param name="build">Сборка корабля или <see langword="null"/> — показать эталон.</param>
    /// <returns><see langword="true"/>, если модель была перестроена.</returns>
    public bool UpdateModel(ShipBuild? build)
    {
        ShipBuild source = build ?? ShipyardSystem.CreateDefault();
        string signature = ShipyardSystem.ToJson(source);
        if (_model is not null && string.Equals(signature, _signature, StringComparison.Ordinal))
        {
            return false;
        }

        if (_model is not null)
        {
            _world.RemoveChild(_model);
            _model.QueueFree();
        }

        _signature = signature;
        _model = BuildModel(source, _lowSpec);
        _world.AddChild(_model);
        return true;
    }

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

    private void BuildPodium()
    {
        StandardMaterial3D padMat = Lit(new Color(0.07f, 0.10f, 0.18f, 1.0f));
        StandardMaterial3D baseMat = Lit(new Color(0.04f, 0.06f, 0.11f, 1.0f));
        StandardMaterial3D rimMat = Lit(new Color(0.16f, 0.86f, 0.95f, 1.0f), 0.85f);
        StandardMaterial3D ringMat = Lit(new Color(0.10f, 0.36f, 0.48f, 1.0f), 0.35f);

        var pad = new MeshInstance3D
        {
            Name = "ShipPad",
            Mesh = new CylinderMesh
            {
                TopRadius = PodiumRadius,
                BottomRadius = PodiumRadius * 0.96f,
                Height = 0.10f,
                RadialSegments = _lowSpec ? 12 : 24,
                Rings = 1,
            },
            MaterialOverride = padMat,
            Position = new Vector3(0.0f, -0.66f, 0.0f),
        };
        _world.AddChild(pad);

        var baseStep = new MeshInstance3D
        {
            Name = "ShipPadBase",
            Mesh = new CylinderMesh
            {
                TopRadius = PodiumRadius * 1.10f,
                BottomRadius = PodiumRadius * 1.18f,
                Height = 0.10f,
                RadialSegments = _lowSpec ? 12 : 24,
                Rings = 1,
            },
            MaterialOverride = baseMat,
            Position = new Vector3(0.0f, -0.77f, 0.0f),
        };
        _world.AddChild(baseStep);

        var rim = new MeshInstance3D
        {
            Name = "ShipPadRim",
            Mesh = new TorusMesh
            {
                InnerRadius = PodiumRadius - 0.035f,
                OuterRadius = PodiumRadius + 0.035f,
                Rings = _lowSpec ? 12 : 28,
                RingSegments = _lowSpec ? 4 : 6,
            },
            MaterialOverride = rimMat,
            Position = new Vector3(0.0f, -0.61f, 0.0f),
        };
        _world.AddChild(rim);

        var innerRing = new MeshInstance3D
        {
            Name = "ShipPadRing",
            Mesh = new TorusMesh
            {
                InnerRadius = 0.72f,
                OuterRadius = 0.75f,
                Rings = _lowSpec ? 10 : 24,
                RingSegments = 4,
            },
            MaterialOverride = ringMat,
            Position = new Vector3(0.0f, -0.608f, 0.0f),
        };
        _world.AddChild(innerRing);
    }

    private void BuildStars()
    {
        int count = _lowSpec ? StarCountLowSpec : StarCountNormal;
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
            float distance = 20.0f + ((i % 5) * 1.8f);
            float size = 0.045f + ((i % 4) * 0.022f);
            var star = new MeshInstance3D
            {
                Name = "ShipPreviewStar",
                Mesh = new SphereMesh
                {
                    Radius = size,
                    Height = size * 2.0f,
                    RadialSegments = 4,
                    Rings = 2,
                },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = colors[i % colors.Length],
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                },
                Position = direction * distance,
            };
            _world.AddChild(star);
        }
    }

    /// <summary>Строит процедурную низкополигональную модель корабля по сборке.</summary>
    /// <param name="build">Сборка корабля.</param>
    /// <param name="lowSpec">Упрощённая геометрия для слабых устройств.</param>
    public static Node3D BuildModel(ShipBuild build, bool lowSpec)
    {
        var root = new Node3D { Name = "ShipModel" };
        HullModule hull = ShipyardCatalog.FindHull(build.HullId) ?? ShipyardCatalog.Hulls[0];
        PaintPalette palette = ShipyardCatalog.FindPalette(build.Paint.PaletteId)
            ?? ShipyardCatalog.FindPalette(ShipyardCatalog.DefaultPaletteId)!;

        Color primary = ColorFromRgb(palette.Colors[ClampIndex(build.Paint.PrimaryColorIndex, palette.Colors.Count)]);
        Color secondary = ColorFromRgb(palette.Colors[ClampIndex(build.Paint.SecondaryColorIndex, palette.Colors.Count)]);
        Color accent = ColorFromRgb(palette.Colors[ClampIndex(build.Paint.AccentColorIndex, palette.Colors.Count)]);

        Material hullMat = Lit(primary);
        Material secondaryMat = Lit(secondary);
        Material accentMat = Lit(accent, 0.35f);
        Material darkMat = Lit(new Color(0.09f, 0.11f, 0.15f, 1.0f));
        Material glassMat = Lit(new Color(0.14f, 0.62f, 0.80f, 1.0f), 0.45f);
        Material glowMat = Lit(new Color(1.0f, 0.62f, 0.26f, 1.0f), 0.8f);
        Material redMat = Unshaded(new Color(1.0f, 0.30f, 0.28f, 1.0f));
        Material cyanMat = Unshaded(new Color(0.74f, 0.99f, 1.0f, 1.0f));

        (float length, float halfHeight, float halfWidth, float noseLength) = HullDimensions(hull);
        float segments = lowSpec ? 4.0f : 6.0f;

        // Корпус и нос.
        AddBox(root, "Hull", new Vector3(0.0f, 0.0f, 0.0f), new Vector3(length, halfHeight * 2.0f, halfWidth * 2.0f), hullMat);
        AddBox(root, "HullTop", new Vector3(0.08f, halfHeight + 0.02f, 0.0f), new Vector3(length * 0.66f, 0.04f, halfWidth * 1.45f), secondaryMat);
        AddBox(root, "HullBelly", new Vector3(0.0f, -halfHeight - 0.015f, 0.0f), new Vector3(length * 0.78f, 0.03f, halfWidth * 1.1f), accentMat);
        AddBox(root, "HullBand", new Vector3(-length * 0.18f, 0.0f, 0.0f), new Vector3(0.08f, halfHeight * 2.0f + 0.03f, halfWidth * 2.0f + 0.03f), accentMat);
        MeshInstance3D nose = AddCylinder(
            root,
            "Nose",
            new Vector3(-(length * 0.5f) + (noseLength * 0.5f) - 0.02f, 0.0f, 0.0f),
            0.0f,
            MathF.Min(halfHeight, halfWidth) * 1.18f,
            noseLength,
            hullMat,
            new Vector3(0.0f, 0.0f, 90.0f),
            lowSpec ? 4 : 6);
        nose.Scale = new Vector3(1.0f, 0.88f, 1.0f);

        // Кабина.
        BuildCabin(root, build.CabinId, length, halfHeight, halfWidth, darkMat, secondaryMat, glassMat, accentMat);

        // Двигатель.
        BuildEngine(root, build.EngineId, length, halfHeight, halfWidth, darkMat, glowMat, secondaryMat, segments);

        // Крылья.
        BuildWings(root, build.WingsId, length, halfHeight, halfWidth, secondaryMat, accentMat, darkMat, redMat, cyanMat);

        // Навесное оборудование.
        BuildUtilities(root, build, length, halfHeight, halfWidth, secondaryMat, accentMat, darkMat, glowMat, segments);

        // Эмблема-глиф на бортах.
        EmblemGlyph? emblem = ShipyardCatalog.FindEmblem(build.Paint.EmblemId);
        if (emblem is not null)
        {
            float emblemSize = MathF.Max(0.062f, halfHeight * 0.42f);
            AddLabel(root, "EmblemRight", new Vector3(0.22f, 0.0f, halfWidth + 0.012f), emblem.Glyph, 64, emblemSize * 0.0014f, accent);
            AddLabel(root, "EmblemLeft", new Vector3(0.22f, 0.0f, -halfWidth - 0.012f), emblem.Glyph, 64, emblemSize * 0.0014f, accent, new Vector3(0.0f, 180.0f, 0.0f));        }

        return root;
    }

    private static void BuildCabin(
        Node3D root,
        string cabinId,
        float length,
        float halfHeight,
        float halfWidth,
        Material darkMat,
        Material secondaryMat,
        Material glassMat,
        Material accentMat)
    {
        float cabinX = -length * 0.24f;
        float cabinY = halfHeight + 0.10f;
        float cabinWidth = halfWidth * 0.86f;
        AddBox(root, "CabinFrame", new Vector3(cabinX, cabinY, 0.0f), new Vector3(length * 0.26f, 0.16f, cabinWidth), darkMat);
        AddBox(root, "Canopy", new Vector3(cabinX - 0.02f, cabinY + 0.09f, 0.0f), new Vector3(length * 0.20f, 0.06f, cabinWidth * 0.78f), glassMat);

        if (string.Equals(cabinId, ShipyardCatalog.ArmoredCabinId, StringComparison.Ordinal))
        {
            AddBox(root, "ArmorPlateA", new Vector3(cabinX + 0.02f, cabinY - 0.02f, cabinWidth * 0.55f), new Vector3(length * 0.30f, 0.20f, 0.07f), secondaryMat);
            AddBox(root, "ArmorPlateB", new Vector3(cabinX + 0.02f, cabinY - 0.02f, -cabinWidth * 0.55f), new Vector3(length * 0.30f, 0.20f, 0.07f), secondaryMat);
            AddBox(root, "ArmorBrow", new Vector3(cabinX - (length * 0.13f), cabinY + 0.04f, 0.0f), new Vector3(0.07f, 0.18f, cabinWidth * 1.12f), secondaryMat);
        }
        else if (string.Equals(cabinId, ShipyardCatalog.PanoramicCabinId, StringComparison.Ordinal))
        {
            AddBox(root, "PanoramaGlass", new Vector3(cabinX - 0.04f, cabinY + 0.075f, 0.0f), new Vector3(length * 0.32f, 0.10f, cabinWidth * 1.02f), glassMat);
            AddBox(root, "PanoramaRib", new Vector3(cabinX + (length * 0.06f), cabinY + 0.08f, 0.0f), new Vector3(0.045f, 0.12f, cabinWidth * 1.05f), accentMat);
        }
    }

    private static void BuildEngine(
        Node3D root,
        string engineId,
        float length,
        float halfHeight,
        float halfWidth,
        Material darkMat,
        Material glowMat,
        Material secondaryMat,
        float segments)
    {
        float radius = engineId switch
        {
            ShipyardCatalog.LightEngineId => 0.085f,
            ShipyardCatalog.HeavyEngineId => 0.21f,
            _ => 0.14f,
        };
        float rearX = (length * 0.5f) + (radius * 0.9f);
        AddCylinder(root, "EngineBlock", new Vector3(length * 0.5f + 0.06f, 0.0f, 0.0f), radius * 1.25f, radius * 1.25f, 0.16f, darkMat, new Vector3(0.0f, 0.0f, 90.0f), (int)MathF.Max(6.0f, segments));
        foreach (float side in new[] { -1.0f, 1.0f })
        {
            float z = side * halfWidth * 0.62f;
            AddCylinder(root, "Nozzle" + (side < 0.0f ? "L" : "R"), new Vector3(rearX, -0.01f, z), radius * 0.78f, radius * 0.95f, 0.34f, darkMat, new Vector3(0.0f, 0.0f, 90.0f), (int)MathF.Max(6.0f, segments));
            MeshInstance3D glow = AddSphere(root, "NozzleGlow", new Vector3(rearX + 0.18f, -0.01f, z), radius * 0.62f, glowMat, 6, 3);
            glow.Scale = new Vector3(0.45f, 1.0f, 1.0f);
        }

        AddBox(root, "EngineFairing", new Vector3(length * 0.5f - 0.02f, halfHeight * 0.45f, 0.0f), new Vector3(0.14f, 0.06f, halfWidth * 1.5f), secondaryMat);
    }

    private static void BuildWings(
        Node3D root,
        string wingsId,
        float length,
        float halfHeight,
        float halfWidth,
        Material secondaryMat,
        Material accentMat,
        Material darkMat,
        Material redMat,
        Material cyanMat)
    {
        float span;
        float chord;
        float thickness;
        float sweepDegrees;
        if (string.Equals(wingsId, ShipyardCatalog.SweptWingsId, StringComparison.Ordinal))
        {
            span = 1.05f;
            chord = 0.92f;
            thickness = 0.05f;
            sweepDegrees = 22.0f;
        }
        else if (string.Equals(wingsId, ShipyardCatalog.BracedWingsId, StringComparison.Ordinal))
        {
            span = 0.95f;
            chord = 0.80f;
            thickness = 0.10f;
            sweepDegrees = 0.0f;
        }
        else if (string.Equals(wingsId, ShipyardCatalog.VectorWingsId, StringComparison.Ordinal))
        {
            span = 1.15f;
            chord = 0.52f;
            thickness = 0.06f;
            sweepDegrees = -18.0f;
        }
        else
        {
            span = 0.58f;
            chord = 0.72f;
            thickness = 0.06f;
            sweepDegrees = 0.0f;
        }

        float baseX = 0.12f;
        float baseY = -halfHeight * 0.10f;
        foreach (float side in new[] { -1.0f, 1.0f })
        {
            string tag = side < 0.0f ? "L" : "R";
            float centerZ = side * (halfWidth + (span * 0.5f) - 0.04f);
            var wing = new Node3D
            {
                Name = "Wing" + tag,
                Position = new Vector3(baseX, baseY, centerZ),
                RotationDegrees = new Vector3(0.0f, side * sweepDegrees, 0.0f),
            };
            root.AddChild(wing);
            AddBox(wing, "WingPlate", Vector3.Zero, new Vector3(chord, thickness, span), secondaryMat);
            AddBox(wing, "WingTip", new Vector3(0.0f, 0.0f, side * (span * 0.5f - 0.05f)), new Vector3(chord * 0.55f, thickness + 0.02f, 0.14f), accentMat);
            MeshInstance3D runLight = AddBox(
                wing,
                "RunLight",
                new Vector3(0.0f, 0.02f, side * (span * 0.5f + 0.025f)),
                new Vector3(0.10f, 0.05f, 0.05f),
                side < 0.0f ? redMat : cyanMat);
            runLight.Name = "RunLight" + tag;

            if (string.Equals(wingsId, ShipyardCatalog.BracedWingsId, StringComparison.Ordinal))
            {
                AddBox(wing, "Strut", new Vector3(0.0f, 0.05f, side * (span * 0.22f)), new Vector3(0.10f, 0.10f, span * 0.36f), darkMat, new Vector3(side * 12.0f, 0.0f, 0.0f));
            }
            else if (string.Equals(wingsId, ShipyardCatalog.VectorWingsId, StringComparison.Ordinal))
            {
                AddBox(wing, "VectorFin", new Vector3(chord * 0.34f, 0.12f, side * (span * 0.30f)), new Vector3(0.30f, 0.24f, 0.055f), accentMat, new Vector3(side * 14.0f, 0.0f, -8.0f));
            }
        }
    }

    private static void BuildUtilities(
        Node3D root,
        ShipBuild build,
        float length,
        float halfHeight,
        float halfWidth,
        Material secondaryMat,
        Material accentMat,
        Material darkMat,
        Material glowMat,
        float segments)
    {
        int cargoIndex = 0;
        float bellyY = -halfHeight - 0.02f;
        for (int i = 0; i < build.UtilityModuleIds.Count; i++)
        {
            UtilityModule? utility = ShipyardCatalog.FindUtility(build.UtilityModuleIds[i]);
            if (utility is null)
            {
                continue;
            }

            switch (utility.Kind)
            {
                case UtilityKind.Cargo:
                {
                    float x = -0.25f - (cargoIndex * 0.42f);
                    float z = (cargoIndex % 2 == 0) ? -halfWidth * 0.52f : halfWidth * 0.52f;
                    AddBox(root, "CargoPod", new Vector3(x, bellyY - 0.08f, z), new Vector3(0.42f, 0.16f, 0.22f), secondaryMat);
                    AddBox(root, "CargoStripe", new Vector3(x, bellyY - 0.08f, z), new Vector3(0.10f, 0.17f, 0.23f), accentMat);
                    cargoIndex++;
                    break;
                }
                case UtilityKind.FuelTank:
                {
                    float x = 0.28f + ((i % 2) * 0.38f);
                    AddCylinder(root, "FuelTank", new Vector3(x, bellyY - 0.10f, 0.0f), 0.10f, 0.10f, 0.46f, accentMat, new Vector3(0.0f, 0.0f, 90.0f), (int)MathF.Max(6.0f, segments));
                    AddBox(root, "FuelBand", new Vector3(x, bellyY - 0.10f, 0.0f), new Vector3(0.06f, 0.22f, 0.22f), darkMat);
                    break;
                }
                case UtilityKind.Scanner:
                {
                    float mastX = -length * 0.30f;
                    AddCylinder(root, "ScannerMast", new Vector3(mastX, halfHeight + 0.12f, 0.0f), 0.022f, 0.026f, 0.18f, darkMat, null, 6);
                    AddCylinder(root, "ScannerDish", new Vector3(mastX, halfHeight + 0.24f, 0.0f), 0.03f, 0.17f, 0.10f, secondaryMat, new Vector3(28.0f, 0.0f, 0.0f), (int)MathF.Max(8.0f, segments + 2.0f));
                    break;
                }
                case UtilityKind.Shield:
                {
                    float ringRadius = MathF.Max(halfWidth, halfHeight) * 1.50f;
                    var ring = new MeshInstance3D
                    {
                        Name = "ShieldRing",
                        Mesh = new TorusMesh
                        {
                            InnerRadius = ringRadius,
                            OuterRadius = ringRadius + 0.028f,
                            Rings = 18,
                            RingSegments = 4,
                        },
                        MaterialOverride = accentMat,
                        Position = new Vector3(0.0f, 0.0f, 0.0f),
                        Scale = new Vector3((length * 0.62f) / ringRadius, 1.0f, 1.0f),
                    };
                    root.AddChild(ring);
                    break;
                }
                case UtilityKind.Weapon:
                {
                    bool beam = utility.Weapon is not null && string.Equals(utility.Id, ShipyardCatalog.BeamCutterId, StringComparison.Ordinal);
                    float gunLength = beam ? 0.62f : 0.44f;
                    float gunRadius = beam ? 0.055f : 0.042f;
                    float gunX = -(length * 0.34f);
                    foreach (float side in new[] { -1.0f, 1.0f })
                    {
                        float z = side * halfWidth * 0.78f;
                        AddCylinder(root, "GunBarrel", new Vector3(gunX, -halfHeight * 0.25f, z), gunRadius, gunRadius, gunLength, darkMat, new Vector3(0.0f, 0.0f, 90.0f), 6);
                        AddBox(root, "GunMuzzle", new Vector3(gunX - (gunLength * 0.5f) - 0.015f, -halfHeight * 0.25f, z), new Vector3(0.05f, 0.06f, 0.06f), glowMat);
                    }

                    break;
                }
                case UtilityKind.Tug:
                {
                    foreach (float side in new[] { -1.0f, 1.0f })
                    {
                        AddBox(root, "TugClamp", new Vector3(length * 0.5f + 0.22f, 0.0f, side * halfWidth * 0.88f), new Vector3(0.22f, 0.16f, 0.12f), accentMat);
                    }

                    break;
                }
                case UtilityKind.Drill:
                {
                    float drillX = -(length * 0.5f) - 0.14f;
                    AddCylinder(root, "DrillBase", new Vector3(drillX + 0.10f, -halfHeight * 0.66f, 0.0f), 0.10f, 0.12f, 0.18f, darkMat, new Vector3(0.0f, 0.0f, 90.0f), 8);
                    AddCylinder(root, "DrillCone", new Vector3(drillX - 0.18f, -halfHeight * 0.66f, 0.0f), 0.0f, 0.10f, 0.44f, accentMat, new Vector3(0.0f, 0.0f, 90.0f), 6);
                    break;
                }
            }
        }
    }

    private static (float Length, float HalfHeight, float HalfWidth, float NoseLength) HullDimensions(HullModule hull)
    {
        if (string.Equals(hull.Id, ShipyardCatalog.ScoutHullId, StringComparison.Ordinal))
        {
            return (1.70f, 0.16f, 0.24f, 0.56f);
        }

        if (string.Equals(hull.Id, ShipyardCatalog.FrigateHullId, StringComparison.Ordinal))
        {
            return (2.70f, 0.28f, 0.42f, 0.82f);
        }

        if (string.Equals(hull.Id, ShipyardCatalog.CruiserHullId, StringComparison.Ordinal))
        {
            return (3.20f, 0.34f, 0.52f, 0.96f);
        }

        return (2.20f, 0.22f, 0.34f, 0.66f);
    }

    private static int ClampIndex(int index, int count)
    {
        if (count <= 0)
        {
            return 0;
        }

        return Math.Clamp(index, 0, count - 1);
    }

    private static Color ColorFromRgb(uint rgb)
    {
        float r = ((rgb >> 16) & 0xFF) / 255.0f;
        float g = ((rgb >> 8) & 0xFF) / 255.0f;
        float b = (rgb & 0xFF) / 255.0f;
        // Немного поднимаем яркость, чтобы тёмные палитры читались на тёмном фоне превью.
        return new Color(0.10f + (r * 0.90f), 0.10f + (g * 0.90f), 0.12f + (b * 0.88f), 1.0f);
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

    private static StandardMaterial3D Unshaded(Color color) => new()
    {
        AlbedoColor = color,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };

    private static MeshInstance3D AddBox(
        Node3D parent,
        string name,
        Vector3 position,
        Vector3 size,
        Material material,
        Vector3? rotationDegrees = null)
        => AddMesh(parent, name, new BoxMesh { Size = size }, material, position, rotationDegrees);

    private static MeshInstance3D AddSphere(
        Node3D parent,
        string name,
        Vector3 position,
        float radius,
        Material material,
        int segments,
        int rings)
        => AddMesh(
            parent,
            name,
            new SphereMesh
            {
                Radius = radius,
                Height = radius * 2.0f,
                RadialSegments = segments,
                Rings = rings,
            },
            material,
            position);

    private static MeshInstance3D AddCylinder(
        Node3D parent,
        string name,
        Vector3 position,
        float topRadius,
        float bottomRadius,
        float height,
        Material material,
        Vector3? rotationDegrees = null,
        int radialSegments = 8)
        => AddMesh(
            parent,
            name,
            new CylinderMesh
            {
                TopRadius = topRadius,
                BottomRadius = bottomRadius,
                Height = height,
                RadialSegments = Math.Max(3, radialSegments),
                Rings = 1,
            },
            material,
            position,
            rotationDegrees);

    private static MeshInstance3D AddMesh(
        Node3D parent,
        string name,
        Mesh mesh,
        Material material,
        Vector3 position,
        Vector3? rotationDegrees = null)
    {
        var instance = new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            MaterialOverride = material,
            Position = position,
        };
        if (rotationDegrees.HasValue)
        {
            instance.RotationDegrees = rotationDegrees.Value;
        }

        parent.AddChild(instance);
        return instance;
    }

    private static Label3D AddLabel(
        Node3D parent,
        string name,
        Vector3 position,
        string text,
        int fontSize,
        float pixelSize,
        Color modulate,
        Vector3? rotationDegrees = null)
    {
        var label = new Label3D
        {
            Name = name,
            Text = text,
            FontSize = fontSize,
            PixelSize = pixelSize,
            Modulate = modulate,
            OutlineSize = 0,
            Shaded = false,
            DoubleSided = true,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            Position = position,
        };
        if (rotationDegrees.HasValue)
        {
            label.RotationDegrees = rotationDegrees.Value;
        }

        parent.AddChild(label);
        return label;
    }
}
