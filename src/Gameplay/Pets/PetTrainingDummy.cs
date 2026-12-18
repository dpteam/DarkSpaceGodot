using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Pets;
using Godot;

namespace DarkSpace.Gameplay.Pets;

/// <summary>
/// Процедурный тренировочный дрон для проверки боевых команд питомца в хабе: неподвижная
/// низкополигональная мишень с запасом здоровья, детерминированной анимацией и респавном.
/// </summary>
/// <remarks>
/// Это часть того же мира (не отдельная сцена и не телепорт): дрон стоит в зале станции и
/// виден с любого ракурса. Урон приходит только из эффектов <see cref="PetAiModel"/>,
/// никакой скрытой случайности нет — здоровье и респавн зависят от времени и команд.
/// </remarks>
public partial class PetTrainingDummy : Node3D
{
    /// <summary>Идентификатор угрозы в <see cref="PetContext.Hostiles"/>.</summary>
    public const int ThreatId = 9001;

    /// <summary>Максимальное здоровье мишени.</summary>
    public const double MaxHealth = 60.0;

    /// <summary>Время до восстановления после уничтожения, секунды.</summary>
    public const double RespawnSeconds = 8.0;

    private static readonly Color Metal = new(0.32f, 0.36f, 0.44f);
    private static readonly Color DarkMetal = new(0.13f, 0.15f, 0.21f);
    private static readonly Color Accent = new(1.0f, 0.62f, 0.22f);
    private static readonly Color Danger = new(1.0f, 0.25f, 0.22f);

    private Node3D? _spinner;
    private Node3D? _core;
    private Label3D? _label;
    private double _time;
    private double _respawn;
    private Vector3 _home;

    /// <summary>Остаток здоровья мишени (0 — уничтожена, идёт респавн).</summary>
    public double Health { get; private set; } = MaxHealth;

    /// <summary>Мишень активна и может быть целью.</summary>
    public bool IsAlive => Health > 0.0;

    /// <summary>Остаток респавна, секунды (0 — мишень активна).</summary>
    public double RespawnRemaining => Math.Max(0.0, _respawn);

    /// <summary>Строит дрон в заданной локальной точке родителя.</summary>
    /// <param name="localHome">Позиция центра дрона в координатах родителя.</param>
    public void Configure(Vector3 localHome)
    {
        _home = localHome;
        Position = localHome;
        BuildVisual();
        UpdateLabel();
    }

    /// <summary>Наносит урон мишени; возвращает <see langword="true"/>, если она уничтожена этим ударом.</summary>
    /// <param name="amount">Урон (неконечный или ≤ 0 игнорируется).</param>
    public bool TakeDamage(double amount)
    {
        if (!IsAlive || !double.IsFinite(amount) || amount <= 0.0)
        {
            return false;
        }

        Health = Math.Max(0.0, Health - amount);
        if (Health > 0.0)
        {
            UpdateLabel();
            return false;
        }

        _respawn = RespawnSeconds;
        if (_spinner is not null)
        {
            _spinner.Visible = false;
        }

        UpdateLabel();
        return true;
    }

    /// <summary>Восстанавливает мишень немедленно.</summary>
    public void ResetDummy()
    {
        Health = MaxHealth;
        _respawn = 0.0;
        if (_spinner is not null)
        {
            _spinner.Visible = true;
        }

        UpdateLabel();
    }

    /// <summary>Анимирует дрон и отсчитывает респавн; вызывается владельцем раз в кадр.</summary>
    /// <param name="delta">Шаг кадра, секунды.</param>
    public void Tick(double delta)
    {
        double dt = Math.Max(0.0, double.IsFinite(delta) ? delta : 0.0);
        _time += dt;
        if (!IsAlive)
        {
            _respawn -= dt;
            if (_respawn <= 0.0)
            {
                ResetDummy();
            }
        }

        float bob = (float)Math.Sin(_time * 1.4) * 0.06f;
        Position = _home + new Vector3(0.0f, bob, 0.0f);
        if (_spinner is not null && IsInstanceValid(_spinner))
        {
            _spinner.RotateY((float)(dt * (IsAlive ? 0.9 : 0.2)));
        }

        if (_core is not null && IsInstanceValid(_core))
        {
            float pulse = IsAlive ? 1.0f : 0.45f;
            _core.Scale = Vector3.One * pulse;
        }

        UpdateLabel();
    }

    /// <summary>Превращает мишень в угрозу для <see cref="PetContext"/> (или <see langword="null"/>, если уничтожена).</summary>
    public PetThreat? ToThreat()
        => IsAlive
            ? new PetThreat(ThreatId, new Vector3D(Position.X, 0.0, Position.Z), Health)
            : null;

    private void BuildVisual()
    {
        foreach (Node child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }

        var frame = new StandardMaterial3D
        {
            AlbedoColor = Metal,
            Metallic = 0.55f,
            Roughness = 0.42f,
        };
        var dark = new StandardMaterial3D
        {
            AlbedoColor = DarkMetal,
            Metallic = 0.35f,
            Roughness = 0.6f,
        };
        var light = new StandardMaterial3D
        {
            AlbedoColor = Accent,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = Accent,
            EmissionEnergyMultiplier = 1.2f,
        };
        var danger = new StandardMaterial3D
        {
            AlbedoColor = Danger,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = Danger,
            EmissionEnergyMultiplier = 1.4f,
        };

        var spinner = new Node3D { Name = "Spinner", Position = new Vector3(0.0f, 0.0f, 0.0f) };
        AddChild(spinner);
        _spinner = spinner;

        var core = new MeshInstance3D
        {
            Name = "Core",
            Mesh = new SphereMesh
            {
                Radius = 0.20f,
                Height = 0.40f,
                RadialSegments = 8,
                Rings = 4,
                Material = frame,
            },
        };
        spinner.AddChild(core);
        _core = core;

        spinner.AddChild(new MeshInstance3D
        {
            Name = "RingX",
            Mesh = new TorusMesh
            {
                InnerRadius = 0.30f,
                OuterRadius = 0.36f,
                Rings = 8,
                RingSegments = 4,
                Material = dark,
            },
            RotationDegrees = new Vector3(74.0f, 0.0f, 0.0f),
        });
        spinner.AddChild(new MeshInstance3D
        {
            Name = "RingY",
            Mesh = new TorusMesh
            {
                InnerRadius = 0.34f,
                OuterRadius = 0.39f,
                Rings = 8,
                RingSegments = 4,
                Material = frame,
            },
            RotationDegrees = new Vector3(0.0f, 0.0f, 24.0f),
        });

        for (int i = 0; i < 4; i++)
        {
            float angle = Mathf.Tau * i / 4.0f;
            spinner.AddChild(new MeshInstance3D
            {
                Name = "Fin" + i,
                Mesh = new PrismMesh
                {
                    Size = new Vector3(0.08f, 0.22f, 0.05f),
                    LeftToRight = 0.5f,
                    Material = dark,
                },
                Position = new Vector3(Mathf.Cos(angle) * 0.30f, 0.0f, Mathf.Sin(angle) * 0.30f),
                RotationDegrees = new Vector3(0.0f, Mathf.RadToDeg(angle), 0.0f),
            });
        }

        spinner.AddChild(new MeshInstance3D
        {
            Name = "Eye",
            Mesh = new SphereMesh
            {
                Radius = 0.055f,
                Height = 0.11f,
                RadialSegments = 6,
                Rings = 3,
                Material = danger,
            },
            Position = new Vector3(0.0f, 0.0f, 0.17f),
        });

        _label = new Label3D
        {
            Name = "DummyLabel",
            FontSize = 36,
            OutlineSize = 8,
            PixelSize = 0.0035f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            Position = new Vector3(0.0f, 0.58f, 0.0f),
            Modulate = Accent,
            OutlineModulate = new Color(0.01f, 0.015f, 0.03f, 0.9f),
        };
        AddChild(_label);
    }

    private void UpdateLabel()
    {
        if (_label is null)
        {
            return;
        }

        _label.Text = IsAlive
            ? "ТРЕНАЖЁР " + Health.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
            : "ПЕРЕЗАРЯДКА " + RespawnRemaining.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
        _label.Modulate = IsAlive ? Accent : Danger;
    }
}