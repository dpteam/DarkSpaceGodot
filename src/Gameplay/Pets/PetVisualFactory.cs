using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Pets;
using Godot;

namespace DarkSpace.Gameplay.Pets;

/// <summary>
/// Собирает low-poly модель питомца из детерминированного <see cref="PetVisualPlan"/>:
/// примитивы Godot (куб/сфера/цилиндр/призма) с цветами из каталога, без текстур и ассетов.
/// </summary>
/// <remarks>
/// Фабрика — тонкий слой представления: вся геометрия и палитра уже посчитаны в ядре по
/// <c>(вид, сид экземпляра)</c>. Одинаковый план всегда даёт одинаковую модель (число узлов,
/// имена, цвета), поэтому внешность питомца переживает сохранение/восстановление и пригодна
/// для сетевой синхронизации без передачи мешей.
/// </remarks>
public static class PetVisualFactory
{
    /// <summary>Собирает модель и узлы-суставы для процедурной анимации.</summary>
    /// <param name="plan">Детерминированный план внешности.</param>
    /// <returns>Готовая модель с кэшем суставов и подписью имени.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public static PetVisualRig Build(PetVisualPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var root = new Node3D { Name = "PetModelRoot" };
        var model = new Node3D { Name = "Model", Scale = Vector3.One * (float)plan.Scale };
        root.AddChild(model);

        var socketNodes = new Dictionary<string, Node3D>(StringComparer.Ordinal)
        {
            ["root"] = model,
        };
        foreach (PetVisualSocket socket in plan.Sockets)
        {
            if (socket.Name == "root")
            {
                continue;
            }

            var node = new Node3D
            {
                Name = "S_" + socket.Name,
                Position = new Vector3((float)socket.X, (float)socket.Y, (float)socket.Z),
                RotationDegrees = new Vector3(0.0f, (float)socket.YawDegrees, 0.0f),
            };
            model.AddChild(node);
            socketNodes[socket.Name] = node;
        }

        foreach (PetVisualPart part in plan.Parts)
        {
            if (!socketNodes.TryGetValue(part.Socket, out Node3D? parent))
            {
                continue;
            }

            MeshInstance3D instance = CreatePart(part);
            parent.AddChild(instance);
        }

        var label = new Label3D
        {
            Name = "PetLabel",
            Text = string.Empty,
            FontSize = 44,
            OutlineSize = 10,
            PixelSize = 0.0035f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            Position = new Vector3(0.0f, (float)plan.LabelHeight, 0.0f),
            Modulate = new Color(0.74f, 1.0f, 0.85f),
            OutlineModulate = new Color(0.01f, 0.02f, 0.04f, 0.9f),
        };
        root.AddChild(label);

        return new PetVisualRig(plan, root, model, label, socketNodes);
    }

    /// <summary>Переводит <c>#RRGGBB</c> в цвет Godot; некорректная строка даёт нейтральный серый.</summary>
    /// <param name="hex">Цвет в формате <c>#RRGGBB</c>.</param>
    public static Color ToColor(string hex)
    {
        if (!PetAppearance.IsHexColor(hex)
            || !int.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
        {
            return new Color(0.6f, 0.6f, 0.6f);
        }

        return new Color(
            ((rgb >> 16) & 0xFF) / 255.0f,
            ((rgb >> 8) & 0xFF) / 255.0f,
            (rgb & 0xFF) / 255.0f);
    }

    private static MeshInstance3D CreatePart(PetVisualPart part)
    {
        Color color = ToColor(part.ColorHex);
        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            Roughness = 0.86f,
            Metallic = 0.05f,
        };
        if (part.Unshaded)
        {
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            material.EmissionEnabled = true;
            material.Emission = color;
            material.EmissionEnergyMultiplier = 0.8f;
        }

        var size = new Vector3((float)part.SizeX, (float)part.SizeY, (float)part.SizeZ);
        Mesh mesh;
        Vector3 scale = Vector3.One;
        switch (part.Shape)
        {
            case PetVisualShape.Box:
                mesh = new BoxMesh { Size = size, Material = material };
                break;
            case PetVisualShape.Sphere:
                mesh = new SphereMesh
                {
                    Radius = 0.5f,
                    Height = 1.0f,
                    RadialSegments = 8,
                    Rings = 4,
                    Material = material,
                };
                scale = size;
                break;
            case PetVisualShape.Cylinder:
                mesh = new CylinderMesh
                {
                    TopRadius = 0.5f,
                    BottomRadius = 0.5f,
                    Height = 1.0f,
                    RadialSegments = 6,
                    Rings = 1,
                    Material = material,
                };
                scale = size;
                break;
            default:
                mesh = new PrismMesh { Size = size, LeftToRight = 0.5f, Material = material };
                break;
        }

        return new MeshInstance3D
        {
            Name = "P_" + part.Name,
            Mesh = mesh,
            Position = new Vector3((float)part.X, (float)part.Y, (float)part.Z),
            RotationDegrees = new Vector3(0.0f, (float)part.YawDegrees, 0.0f),
            Scale = scale,
        };
    }
}

/// <summary>Собранная модель питомца: узлы-суставы, подпись и процедурная анимация.</summary>
/// <remarks>
/// Анимация чисто декоративная и детерминирована от времени/скорости: она не меняет
/// авторитетные координаты <see cref="PetRuntime"/>, только позу мешей.
/// </remarks>
public sealed class PetVisualRig
{
    private readonly List<(Node3D Node, Vector3 Base, int Index)> _legs = new();
    private readonly List<(Node3D Node, Vector3 Base)> _wings = new();
    private readonly Node3D? _tail;
    private readonly Vector3 _tailBase;
    private readonly Node3D? _head;
    private readonly Vector3 _headBase;
    private readonly Node3D _body;
    private readonly Vector3 _bodyBase;
    private readonly Vector3 _bodyBaseScale;
    private readonly PetVisualPlan _plan;

    internal PetVisualRig(
        PetVisualPlan plan,
        Node3D root,
        Node3D model,
        Label3D label,
        IReadOnlyDictionary<string, Node3D> sockets)
    {
        _plan = plan;
        Root = root;
        Model = model;
        Label = label;
        foreach (PetVisualSocket socket in plan.Sockets)
        {
            if (!sockets.TryGetValue(socket.Name, out Node3D? node) || socket.Name == "root")
            {
                continue;
            }

            var baseRotation = new Vector3(0.0f, (float)socket.YawDegrees, 0.0f);
            switch (socket.Kind)
            {
                case PetVisualSocketKind.Leg:
                    _legs.Add((node, baseRotation, socket.Index));
                    break;
                case PetVisualSocketKind.Wing:
                    _wings.Add((node, baseRotation));
                    break;
                case PetVisualSocketKind.Tail:
                    _tail = node;
                    _tailBase = baseRotation;
                    break;
                case PetVisualSocketKind.Head:
                    _head = node;
                    _headBase = baseRotation;
                    break;
            }
        }

        _body = sockets["body"];
        _bodyBase = _body.Position;
        _bodyBaseScale = _body.Scale;
        _legs.Sort((left, right) => left.Index.CompareTo(right.Index));
    }

    /// <summary>Корень модели (позицию задаёт companion).</summary>
    public Node3D Root { get; }

    /// <summary>Узел масштаба/наклона модели (пульс особой способности).</summary>
    public Node3D Model { get; }

    /// <summary>Подпись имени/настроения над моделью.</summary>
    public Label3D Label { get; }

    /// <summary>Высота подписи над моделью в мировых метрах (с учётом вариации размера).</summary>
    public float LabelHeight => (float)_plan.LabelHeight;

    /// <summary>Обновляет текст подписи и цвет настроения.</summary>
    /// <param name="name">Имя питомца.</param>
    /// <param name="moodLabel">Подпись настроения.</param>
    /// <param name="color">Цвет настроения.</param>
    public void SetLabel(string name, string moodLabel, Color color)
    {
        string text = string.IsNullOrWhiteSpace(moodLabel) ? name : name + "\n" + moodLabel;
        if (Label.Text != text)
        {
            Label.Text = text;
        }

        Label.Modulate = color;
    }

    /// <summary>
    /// Анимирует лапы/хвост/крылья/голову по времени и доле движения 0…1; без сознания —
    /// модель оседает и наклоняется. Никакой случайности: поза зависит только от аргументов.
    /// </summary>
    /// <param name="time">Модельное время, секунды.</param>
    /// <param name="moveBlend">Доля движения 0…1 (обычно скорость/макс. скорость).</param>
    /// <param name="downed">Питомец без сознания.</param>
    /// <param name="specialPulse">Яркость пульса особой способности 0…1.</param>
    public void Animate(double time, double moveBlend, bool downed, double specialPulse)
    {
        float t = (float)time;
        float move = Mathf.Clamp((float)moveBlend, 0.0f, 1.0f);
        for (int i = 0; i < _legs.Count; i++)
        {
            (Node3D node, Vector3 baseRotation, int index) = _legs[i];
            float phase = t * (6.5f + (4.0f * move)) + (index * Mathf.Pi);
            node.Rotation = downed
                ? baseRotation + new Vector3(0.9f, 0.0f, 0.0f)
                : baseRotation + new Vector3(Mathf.Sin(phase) * 0.55f * move, 0.0f, 0.0f);
        }

        if (_tail is not null)
        {
            _tail.Rotation = _tailBase + new Vector3(0.0f, Mathf.Sin(t * 3.1f) * (0.22f + (0.35f * move)), 0.0f);
        }

        for (int i = 0; i < _wings.Count; i++)
        {
            (Node3D node, Vector3 baseRotation) = _wings[i];
            float side = i == 0 ? -1.0f : 1.0f;
            float flap = Mathf.Sin(t * (5.0f + (7.0f * move))) * (0.25f + (0.55f * move));
            node.Rotation = baseRotation + new Vector3(0.0f, 0.0f, side * flap);
        }

        if (_head is not null)
        {
            float nod = downed ? 0.55f : Mathf.Sin(t * 1.7f) * 0.04f;
            _head.Rotation = _headBase + new Vector3(nod, 0.0f, 0.0f);
        }

        float bob = downed ? -(float)_plan.HeightMeters * 0.22f : Mathf.Abs(Mathf.Sin(t * (3.0f + (2.0f * move)))) * 0.02f * move;
        _body.Position = _bodyBase + new Vector3(0.0f, bob, 0.0f);
        float tilt = downed ? 0.35f : (Mathf.Sin(t * 2.2f) * 0.015f * (0.3f + move));
        _body.Rotation = new Vector3(tilt, 0.0f, 0.0f);
        float pulse = 1.0f + (0.06f * Mathf.Clamp((float)specialPulse, 0.0f, 1.0f) * Mathf.Sin(t * 16.0f));
        _body.Scale = _bodyBaseScale * pulse;
    }
}