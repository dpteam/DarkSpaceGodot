using System.Collections.Generic;
using Godot;

namespace DarkSpace.Gameplay.Visuals;

/// <summary>
/// Процедурная модель «Утренней Звезды» для пристыкованного корабля (вид из окна шлюза хаба и
/// пристыкованный корабль у станции в полёте). Геометрия и палитра едины для обоих видов.
/// </summary>
public sealed class DockedShipModel
{
    /// <summary>Цвет светлого корпуса.</summary>
    public static readonly Color HullColor = new(0.86f, 0.91f, 0.98f);

    /// <summary>Цвет затенённых панелей корпуса.</summary>
    public static readonly Color HullShadeColor = new(0.56f, 0.66f, 0.84f);

    /// <summary>Цвет тёмных деталей (рама фонаря, гондолы).</summary>
    public static readonly Color HullDarkColor = new(0.22f, 0.30f, 0.48f);

    private static readonly Color WhiteColor = new(0.93f, 0.97f, 1.0f);
    private static readonly Color OrangeColor = new(1.0f, 0.60f, 0.24f);
    private static readonly Color OrangeDeepColor = new(0.85f, 0.38f, 0.11f);
    private static readonly Color CyanColor = new(0.15f, 0.89f, 1.0f);
    private static readonly Color CyanBrightColor = new(0.74f, 0.99f, 1.0f);
    private static readonly Color RedColor = new(1.0f, 0.30f, 0.28f);

    private DockedShipModel(Node3D root, List<MeshInstance3D> blinkLights, Label3D? nameLabel)
    {
        Root = root;
        BlinkLights = blinkLights;
        NameLabel = nameLabel;
    }

    /// <summary>Корень модели; нос направлен вдоль локальной оси <c>-X</c> (как в окне шлюза).</summary>
    public Node3D Root { get; }

    /// <summary>Мигающие огни (навигационные огни и сопла) — масштабируются по времени вызывающей стороной.</summary>
    public IReadOnlyList<MeshInstance3D> BlinkLights { get; }

    /// <summary>Подпись «УТРЕННЯЯ ЗВЕЗДА» на борту (или <see langword="null"/>).</summary>
    public Label3D? NameLabel { get; }

    /// <summary>
    /// Строит модель «Утренней Звезды» без внешних ассетов (бокс/цилиндры/сферы, палитра PS1).
    /// Детерминирована и не зависит от сида.
    /// </summary>
    /// <param name="includeNameLabel">Добавлять ли подпись с названием корабля на борту.</param>
    public static DockedShipModel Create(bool includeNameLabel = true)
    {
        var root = new Node3D { Name = "DockedShip" };
        var blinkLights = new List<MeshInstance3D>();
        StandardMaterial3D hull = Lit(HullColor);
        StandardMaterial3D hullShade = Lit(HullShadeColor);
        StandardMaterial3D hullDark = Lit(HullDarkColor);
        StandardMaterial3D white = Lit(WhiteColor);
        StandardMaterial3D orange = Lit(OrangeColor, 0.25f);
        StandardMaterial3D orangeDeep = Lit(OrangeDeepColor);
        StandardMaterial3D unshadedOrange = Lit(OrangeColor);

        MeshInstance3D nose = AddMesh(
            root,
            "Nose",
            new CylinderMesh { TopRadius = 0.0f, BottomRadius = 0.42f, Height = 1.5f, RadialSegments = 4, Rings = 1 },
            hull,
            new Vector3(-1.72f, 0.0f, 0.0f),
            new Vector3(0.0f, 0.0f, 90.0f));
        nose.Scale = new Vector3(1.0f, 1.0f, 0.86f);
        AddBox(root, "Hull", new Vector3(0.55f, 0.0f, 0.0f), new Vector3(3.0f, 0.56f, 0.78f), hull);
        AddBox(root, "HullTop", new Vector3(0.45f, 0.295f, 0.0f), new Vector3(2.3f, 0.05f, 0.52f), white);
        AddBox(root, "HullBelly", new Vector3(0.55f, -0.295f, 0.0f), new Vector3(2.7f, 0.06f, 0.66f), hullShade);
        foreach (float sz in new[] { -0.40f, 0.40f })
        {
            AddBox(root, "Livery", new Vector3(0.55f, 0.02f, sz), new Vector3(2.5f, 0.14f, 0.035f), orange);
            AddBox(root, "LiveryNose", new Vector3(-1.25f, 0.02f, sz * 0.72f), new Vector3(0.42f, 0.11f, 0.035f), orangeDeep);
        }

        AddBox(root, "NoseStripe", new Vector3(-0.98f, 0.0f, 0.0f), new Vector3(0.18f, 0.60f, 0.80f), unshadedOrange);
        AddBox(root, "CanopyFrame", new Vector3(-0.58f, 0.36f, 0.0f), new Vector3(1.0f, 0.28f, 0.50f), hullDark);
        AddBox(root, "Canopy", new Vector3(-0.62f, 0.40f, 0.0f), new Vector3(0.78f, 0.18f, 0.38f), Unshaded(CyanColor));
        AddBox(root, "CanopyGlint", new Vector3(-0.80f, 0.455f, 0.06f), new Vector3(0.28f, 0.05f, 0.16f), Unshaded(CyanBrightColor));

        foreach (float side in new[] { -1.0f, 1.0f })
        {
            AddBox(root, "Wing", new Vector3(0.95f, -0.06f, side * 1.15f), new Vector3(0.95f, 0.07f, 1.75f), hullShade, new Vector3(side * -8.0f, 0.0f, 0.0f));
            AddBox(root, "WingTip", new Vector3(1.15f, -0.06f, side * 1.95f), new Vector3(0.55f, 0.085f, 0.34f), orange);
            AddBox(root, "Fin", new Vector3(1.55f, 0.45f, side * 0.36f), new Vector3(0.85f, 0.72f, 0.075f), hullShade, new Vector3(side * 16.0f, 0.0f, -8.0f));
            AddBox(root, "FinTip", new Vector3(1.82f, 0.80f, side * 0.44f), new Vector3(0.34f, 0.16f, 0.08f), orange);
            MeshInstance3D runLight = AddBox(
                root,
                "RunLight",
                new Vector3(1.15f, -0.01f, side * 2.13f),
                new Vector3(0.12f, 0.07f, 0.08f),
                Unshaded(side < 0.0f ? RedColor : CyanBrightColor));
            blinkLights.Add(runLight);
            AddMesh(
                root,
                "Nacelle",
                new CylinderMesh { TopRadius = 0.17f, BottomRadius = 0.20f, Height = 0.55f, RadialSegments = 8, Rings = 1 },
                hullDark,
                new Vector3(1.85f, -0.02f, side * 0.34f),
                new Vector3(0.0f, 0.0f, 90.0f));
            MeshInstance3D nozzle = AddSphere(
                root,
                "Nozzle",
                new Vector3(2.16f, -0.02f, side * 0.34f),
                0.14f,
                Lit(new Color(0.30f, 0.14f, 0.08f), 0.5f),
                8,
                4);
            nozzle.Scale = new Vector3(0.5f, 1.0f, 1.0f);
            blinkLights.Add(nozzle);
        }

        Label3D? nameLabel = null;
        if (includeNameLabel)
        {
            nameLabel = new Label3D
            {
                Name = "ShipNameLabel",
                Text = "УТРЕННЯЯ ЗВЕЗДА",
                FontSize = 30,
                PixelSize = 0.0026f,
                Modulate = new Color(0.16f, 0.10f, 0.06f),
                OutlineSize = 0,
                Shaded = false,
                DoubleSided = false,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                Position = new Vector3(0.45f, 0.02f, 0.422f),
            };
            root.AddChild(nameLabel);
        }

        return new DockedShipModel(root, blinkLights, nameLabel);
    }

    private static StandardMaterial3D Lit(Color color, float emission = 0.0f)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            Roughness = 1.0f,
            Metallic = 0.0f,
            MetallicSpecular = 0.05f,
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

    private static MeshInstance3D AddBox(Node3D parent, string name, Vector3 position, Vector3 size, Material material, Vector3? rotationDegrees = null)
        => AddMesh(parent, name, new BoxMesh { Size = size }, material, position, rotationDegrees);

    private static MeshInstance3D AddSphere(Node3D parent, string name, Vector3 position, float radius, Material material, int segments, int rings)
        => AddMesh(
            parent,
            name,
            new SphereMesh { Radius = radius, Height = radius * 2.0f, RadialSegments = segments, Rings = rings },
            material,
            position);

    private static MeshInstance3D AddMesh(Node3D parent, string name, Mesh mesh, Material material, Vector3 position, Vector3? rotationDegrees = null)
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
}
