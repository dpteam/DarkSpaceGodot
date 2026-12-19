using System;
using System.Collections.Generic;
using DarkSpace.Core.Population;
using DarkSpace.Core.Station.Crowd;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Gameplay.Hub;
using Godot;

namespace DarkSpace.Gameplay.Station;

// Процедурная толпа 200 жителей в 3D-хабе: MultiMesh-инстансинг вместо 200 Node3D.
// Полные модели (анимированные руки/ноги) — рядом, упрощённые — на средней дистанции,
// билборды — вдали; комнаты за стенами отсекаются по текущей комнате игрока.
// Всё детерминировано от мирового сида: план/позы приходят из DarkSpace.Core.Station.Crowd.
public partial class StationHubView
{
    private const int CrowdBodyPart = 0;
    private const int CrowdArmLeftPart = 1;
    private const int CrowdArmRightPart = 2;
    private const int CrowdLegLeftPart = 3;
    private const int CrowdLegRightPart = 4;

    private const int CrowdBodyFamilyCount = 4;

    // Пивоты конечностей в локальных координатах модели (пол — y = 0).
    private static readonly Vector3 CrowdArmLeftPivot = new(-0.26f, 1.26f, 0.0f);
    private static readonly Vector3 CrowdArmRightPivot = new(0.26f, 1.26f, 0.0f);
    private static readonly Vector3 CrowdLegLeftPivot = new(-0.11f, 0.66f, 0.0f);
    private static readonly Vector3 CrowdLegRightPivot = new(0.11f, 0.66f, 0.0f);

    // Палитры костюмов: те же тёплые/холодные акценты, что у экипажа, но без лишних материалов
    // на LowSpec. Цвет инстанса умножается на нейтральные vertex colors геометрии.
    private static readonly Color[] CrowdPaletteNormal =
    {
        new(1.0f, 0.58f, 0.22f),
        new(0.24f, 0.70f, 0.78f),
        new(0.44f, 0.76f, 0.26f),
        new(0.92f, 0.76f, 0.28f),
    };

    private static readonly Color[] CrowdPaletteLowSpec =
    {
        new(0.96f, 0.62f, 0.26f),
        new(0.28f, 0.72f, 0.78f),
    };

    private sealed class CrowdBuffer
    {
        public MultiMesh Mesh = null!;
        public MultiMeshInstance3D Node = null!;
        public Color[] LastColor = Array.Empty<Color>();
    }

    private Node3D? _crowdRoot;
    private StationCrowdPlan? _crowdPlan;
    private StationCrowdRuntime? _crowdRuntime;
    private StationCrowdRoamPlan? _crowdRoamPlan;
    private StationCrowdRoamRuntime? _crowdRoamRuntime;
    private StationCrowdFrame? _crowdFrame;
    private Color[] _crowdColors = CrowdPaletteNormal;
    private bool _crowdLowSpec;
    private bool _crowdBuilt;
    private bool _crowdEnabled = true;
    private bool _crowdFrameLogged;
    private int _crowdDensity = StationCrowdCatalog.MaxResidents;

    private CrowdBuffer? _crowdArmLeft;
    private CrowdBuffer? _crowdArmRight;
    private CrowdBuffer? _crowdLegLeft;
    private CrowdBuffer? _crowdLegRight;
    private CrowdBuffer? _crowdBillboard;

    private readonly CrowdBuffer?[] _crowdBodies = new CrowdBuffer?[CrowdBodyFamilyCount];
    private readonly CrowdBuffer?[] _crowdSimplifiedBodies = new CrowdBuffer?[CrowdBodyFamilyCount];
    private readonly int[] _crowdBodyVisible = new int[CrowdBodyFamilyCount];
    private readonly int[] _crowdSimplifiedVisible = new int[CrowdBodyFamilyCount];

    /// <summary>
    /// Включена ли процедурная толпа. Выключение скрывает только визуал: план и существующие
    /// NPC/интерактивы не меняются.
    /// </summary>
    public bool CrowdEnabled
    {
        get => _crowdEnabled;
        set
        {
            _crowdEnabled = value;
            if (_crowdRoot != null)
            {
                _crowdRoot.Visible = value;
            }
        }
    }

    /// <summary>
    /// Плотность толпы (0…<see cref="StationCrowdCatalog.MaxResidents"/>). Изменение пересобирает
    /// детерминированный план по текущему сиду, не трогая существующих NPC и интерактивы.
    /// </summary>
    public int CrowdDensity
    {
        get => _crowdDensity;
        set
        {
            int clamped = Mathf.Clamp(value, 0, StationCrowdCatalog.MaxResidents);
            if (_crowdDensity == clamped)
            {
                return;
            }

            _crowdDensity = clamped;
            RebuildCrowd();
        }
    }

    /// <summary>Сколько жителей в текущем плане толпы.</summary>
    public int CrowdResidentCount => _crowdRoamPlan?.Density ?? _crowdPlan?.Density ?? 0;

    /// <summary>Сколько инстансов толпы нарисовано в последнем кадре.</summary>
    public int CrowdDrawnCount => _crowdFrame?.DrawnCount ?? 0;

    /// <summary>Число MultiMesh-узлов толпы (силуэты, конечности, упрощённые, билборды).</summary>
    public int CrowdBatchCount => _crowdBuilt ? (CrowdBodyFamilyCount * 2) + 4 + 1 : 0;

    // ---------------------------------------------------------------------------------------------
    // Сборка геометрии и MultiMesh
    // ---------------------------------------------------------------------------------------------

    private void EnsureCrowdBuilt()
    {
        if (_crowdBuilt || _actors == null)
        {
            return;
        }

        _crowdBuilt = true;
        _crowdLowSpec = PlatformProfile.LowSpec;
        _crowdColors = _crowdLowSpec ? CrowdPaletteLowSpec : CrowdPaletteNormal;

        _crowdRoot = new Node3D { Name = "Crowd" };
        _actors.AddChild(_crowdRoot);
        _crowdRoot.Visible = _crowdEnabled;

        StandardMaterial3D material = CreateCrowdMaterial(billboard: false);
        StandardMaterial3D billboardMaterial = CreateCrowdMaterial(billboard: true);
        int capacity = StationCrowdCatalog.MaxResidents;

        for (int family = 0; family < CrowdBodyFamilyCount; family++)
        {
            StationCrowdBody body = (StationCrowdBody)family;
            _crowdBodies[family] = CreateCrowdBatch(
                _crowdRoot,
                $"CrowdBody{body}",
                BuildCrowdBodyMesh(body),
                material,
                capacity);
            _crowdSimplifiedBodies[family] = CreateCrowdBatch(
                _crowdRoot,
                $"CrowdSimple{body}",
                BuildCrowdSimplifiedMesh(body),
                material,
                capacity);
        }

        _crowdArmLeft = CreateCrowdBatch(_crowdRoot, "CrowdArmL", BuildCrowdArmMesh(), material, capacity);
        _crowdArmRight = CreateCrowdBatch(_crowdRoot, "CrowdArmR", BuildCrowdArmMesh(), material, capacity);
        _crowdLegLeft = CreateCrowdBatch(_crowdRoot, "CrowdLegL", BuildCrowdLegMesh(), material, capacity);
        _crowdLegRight = CreateCrowdBatch(_crowdRoot, "CrowdLegR", BuildCrowdLegMesh(), material, capacity);
        _crowdBillboard = CreateCrowdBatch(_crowdRoot, "CrowdBillboard", BuildCrowdBillboardMesh(), billboardMaterial, capacity);
    }

    private static StandardMaterial3D CreateCrowdMaterial(bool billboard)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = Colors.White,
            VertexColorUseAsAlbedo = true,
            Roughness = 0.92f,
            Metallic = 0.0f,
            MetallicSpecular = 0.04f,
            ShadingMode = billboard ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        if (billboard)
        {
            material.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
        }

        return material;
    }

    private static CrowdBuffer CreateCrowdBatch(Node3D parent, string name, Mesh mesh, Material material, int capacity)
    {
        // UseColors обязан быть выставлен до InstanceCount: иначе Godot не выделит буфер цвета.
        var multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            UseCustomData = false,
            Mesh = mesh,
        };

        var node = new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = multimesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        parent.AddChild(node);
        multimesh.InstanceCount = Math.Max(1, capacity);
        multimesh.VisibleInstanceCount = 0;
        var lastColor = new Color[Math.Max(1, capacity)];
        Array.Fill(lastColor, new Color(0.0f, 0.0f, 0.0f, 0.0f));
        return new CrowdBuffer { Mesh = multimesh, Node = node, LastColor = lastColor };
    }

    private static ArrayMesh BuildCrowdBodyMesh(StationCrowdBody body)
    {
        var builder = new CrowdMeshBuilder();
        AddCrowdBody(builder, body);
        return builder.Build();
    }

    private static ArrayMesh BuildCrowdArmMesh()
    {
        var builder = new CrowdMeshBuilder();
        AddCrowdArm(builder, Vector3.Zero);
        return builder.Build();
    }

    private static ArrayMesh BuildCrowdLegMesh()
    {
        var builder = new CrowdMeshBuilder();
        AddCrowdLeg(builder, Vector3.Zero);
        return builder.Build();
    }

    private static ArrayMesh BuildCrowdSimplifiedMesh(StationCrowdBody body)
    {
        var builder = new CrowdMeshBuilder();
        AddCrowdBody(builder, body);
        if (body != StationCrowdBody.Energy)
        {
            AddCrowdArm(builder, CrowdArmLeftPivot);
            AddCrowdArm(builder, CrowdArmRightPivot);
            AddCrowdLeg(builder, CrowdLegLeftPivot);
            AddCrowdLeg(builder, CrowdLegRightPivot);
        }

        return builder.Build();
    }

    private static ArrayMesh BuildCrowdBillboardMesh()
    {
        var builder = new CrowdMeshBuilder();
        // Два белых квада (корпус и голова) с origin у ног: на дистанции читается силуэт,
        // а цвет задаётся инстансом.
        builder.AddQuad(
            new Vector3(-0.34f, 0.0f, 0.0f),
            new Vector3(0.34f, 0.0f, 0.0f),
            new Vector3(0.30f, 1.24f, 0.0f),
            new Vector3(-0.30f, 1.24f, 0.0f),
            Colors.White);
        builder.AddQuad(
            new Vector3(-0.13f, 1.26f, 0.0f),
            new Vector3(0.13f, 1.26f, 0.0f),
            new Vector3(0.13f, 1.62f, 0.0f),
            new Vector3(-0.13f, 1.62f, 0.0f),
            Colors.White);
        return builder.Build();
    }

    private static void AddCrowdBody(CrowdMeshBuilder builder, StationCrowdBody body)
    {
        switch (body)
        {
            case StationCrowdBody.Alien:
                AddCrowdBodyAlien(builder);
                break;
            case StationCrowdBody.Machine:
                AddCrowdBodyMachine(builder);
                break;
            case StationCrowdBody.Energy:
                AddCrowdBodyEnergy(builder);
                break;
            default:
                AddCrowdBodyOrganic(builder);
                break;
        }
    }

    private static void AddCrowdBodyOrganic(CrowdMeshBuilder builder)
    {
        // Гуманоид без обязательного визора/антенны: лицо, волосы и воротник.
        Color suit = Colors.White;
        Color shade = new(0.72f, 0.74f, 0.78f);
        Color skin = new(0.94f, 0.86f, 0.76f);
        Color hair = new(0.30f, 0.24f, 0.20f);
        Color eye = new(0.12f, 0.14f, 0.20f);
        builder.AddBox(new Vector3(0.0f, 1.02f, 0.0f), new Vector3(0.40f, 0.58f, 0.26f), suit);
        builder.AddBox(new Vector3(0.0f, 1.28f, 0.0f), new Vector3(0.50f, 0.10f, 0.30f), shade);
        builder.AddBox(new Vector3(0.0f, 1.38f, 0.0f), new Vector3(0.14f, 0.08f, 0.14f), skin);
        builder.AddBox(new Vector3(0.0f, 1.50f, 0.0f), new Vector3(0.26f, 0.25f, 0.26f), skin);
        builder.AddBox(new Vector3(0.0f, 1.61f, -0.02f), new Vector3(0.27f, 0.09f, 0.26f), hair);
        builder.AddBox(new Vector3(-0.06f, 1.51f, 0.132f), new Vector3(0.045f, 0.035f, 0.015f), eye);
        builder.AddBox(new Vector3(0.06f, 1.51f, 0.132f), new Vector3(0.045f, 0.035f, 0.015f), eye);
        builder.AddBox(new Vector3(0.0f, 1.44f, 0.136f), new Vector3(0.10f, 0.025f, 0.012f), shade);
        builder.AddBox(new Vector3(0.0f, 1.12f, 0.14f), new Vector3(0.09f, 0.05f, 0.02f), shade);
        builder.AddBox(new Vector3(0.0f, 1.06f, -0.17f), new Vector3(0.22f, 0.28f, 0.10f), shade);
    }

    private static void AddCrowdBodyAlien(CrowdMeshBuilder builder)
    {
        // Ксенос: вытянутая голова, гребень, боковые плавники и три глаза.
        Color suit = Colors.White;
        Color shade = new(0.62f, 0.68f, 0.62f);
        Color skin = new(0.86f, 0.92f, 0.80f);
        Color crest = new(0.92f, 0.76f, 0.42f);
        Color eye = new(0.08f, 0.12f, 0.10f);
        builder.AddBox(new Vector3(0.0f, 1.02f, 0.0f), new Vector3(0.42f, 0.58f, 0.26f), suit);
        builder.AddBox(new Vector3(0.0f, 1.29f, 0.0f), new Vector3(0.52f, 0.10f, 0.30f), shade);
        builder.AddBox(new Vector3(0.0f, 1.39f, 0.0f), new Vector3(0.12f, 0.08f, 0.14f), skin);
        builder.AddBox(new Vector3(0.0f, 1.54f, 0.0f), new Vector3(0.22f, 0.29f, 0.25f), skin);
        builder.AddBox(new Vector3(0.0f, 1.71f, -0.02f), new Vector3(0.06f, 0.16f, 0.22f), crest);
        builder.AddBox(new Vector3(-0.15f, 1.50f, 0.0f), new Vector3(0.06f, 0.16f, 0.18f), skin);
        builder.AddBox(new Vector3(0.15f, 1.50f, 0.0f), new Vector3(0.06f, 0.16f, 0.18f), skin);
        builder.AddBox(new Vector3(-0.07f, 1.55f, 0.128f), new Vector3(0.04f, 0.03f, 0.015f), eye);
        builder.AddBox(new Vector3(0.07f, 1.55f, 0.128f), new Vector3(0.04f, 0.03f, 0.015f), eye);
        builder.AddBox(new Vector3(0.0f, 1.61f, 0.128f), new Vector3(0.035f, 0.028f, 0.015f), eye);
        builder.AddBox(new Vector3(0.0f, 1.12f, 0.14f), new Vector3(0.09f, 0.05f, 0.02f), shade);
        builder.AddBox(new Vector3(0.0f, 1.06f, -0.17f), new Vector3(0.22f, 0.28f, 0.10f), shade);
    }

    private static void AddCrowdBodyMachine(CrowdMeshBuilder builder)
    {
        // Синтетик: визор, корпус-плиты и антенна — роботы остаются в меньшинстве.
        Color suit = Colors.White;
        Color shade = new(0.62f, 0.68f, 0.74f);
        Color visor = new(0.10f, 0.13f, 0.20f);
        builder.AddBox(new Vector3(0.0f, 1.02f, 0.0f), new Vector3(0.40f, 0.58f, 0.26f), suit);
        builder.AddBox(new Vector3(0.0f, 1.28f, 0.0f), new Vector3(0.50f, 0.10f, 0.30f), shade);
        builder.AddBox(new Vector3(0.0f, 1.47f, 0.0f), new Vector3(0.26f, 0.24f, 0.26f), suit);
        builder.AddBox(new Vector3(0.0f, 1.48f, 0.135f), new Vector3(0.20f, 0.10f, 0.03f), visor);
        builder.AddBox(new Vector3(0.05f, 1.50f, 0.152f), new Vector3(0.05f, 0.03f, 0.012f), suit);
        builder.AddBox(new Vector3(0.0f, 1.12f, 0.14f), new Vector3(0.09f, 0.05f, 0.02f), suit);
        builder.AddBox(new Vector3(0.0f, 1.06f, -0.17f), new Vector3(0.22f, 0.28f, 0.10f), shade);
        builder.AddBox(new Vector3(0.10f, 1.66f, 0.0f), new Vector3(0.018f, 0.16f, 0.018f), shade);
        builder.AddBox(new Vector3(0.10f, 1.75f, 0.0f), new Vector3(0.045f, 0.045f, 0.045f), suit);
    }

    private static void AddCrowdBodyEnergy(CrowdMeshBuilder builder)
    {
        // Энергосущность: светящийся столб и ореол; ноги не рисуются (парит).
        Color glow = Colors.White;
        Color core = new(0.86f, 0.96f, 1.0f);
        Color halo = new(0.72f, 0.92f, 1.0f);
        builder.AddBox(new Vector3(0.0f, 0.34f, 0.0f), new Vector3(0.24f, 0.52f, 0.24f), glow);
        builder.AddBox(new Vector3(0.0f, 0.80f, 0.0f), new Vector3(0.32f, 0.44f, 0.32f), core);
        builder.AddBox(new Vector3(0.0f, 1.18f, 0.0f), new Vector3(0.26f, 0.34f, 0.26f), glow);
        builder.AddBox(new Vector3(0.0f, 1.48f, 0.0f), new Vector3(0.22f, 0.26f, 0.22f), core);
        builder.AddBox(new Vector3(-0.20f, 1.76f, 0.0f), new Vector3(0.10f, 0.04f, 0.06f), halo);
        builder.AddBox(new Vector3(0.20f, 1.76f, 0.0f), new Vector3(0.10f, 0.04f, 0.06f), halo);
        builder.AddBox(new Vector3(0.0f, 1.82f, 0.0f), new Vector3(0.08f, 0.04f, 0.08f), halo);
        builder.AddBox(new Vector3(0.0f, 1.76f, -0.20f), new Vector3(0.06f, 0.04f, 0.12f), halo);
        builder.AddBox(new Vector3(0.0f, 1.76f, 0.20f), new Vector3(0.06f, 0.04f, 0.12f), halo);
        builder.AddBox(new Vector3(0.0f, 1.34f, 0.14f), new Vector3(0.10f, 0.05f, 0.02f), core);
    }

    private static void AddCrowdArm(CrowdMeshBuilder builder, Vector3 pivot)
    {
        Color shade = new(0.66f, 0.70f, 0.76f);
        Color glove = new(0.95f, 0.93f, 0.88f);
        builder.AddBox(pivot + new Vector3(0.0f, -0.23f, 0.0f), new Vector3(0.11f, 0.46f, 0.13f), shade);
        builder.AddBox(pivot + new Vector3(0.0f, -0.49f, 0.0f), new Vector3(0.10f, 0.10f, 0.10f), glove);
    }

    private static void AddCrowdLeg(CrowdMeshBuilder builder, Vector3 pivot)
    {
        Color shade = new(0.66f, 0.70f, 0.76f);
        Color boot = new(0.30f, 0.32f, 0.38f);
        builder.AddBox(pivot + new Vector3(0.0f, -0.28f, 0.0f), new Vector3(0.15f, 0.56f, 0.17f), shade);
        builder.AddBox(pivot + new Vector3(0.0f, -0.58f, 0.04f), new Vector3(0.17f, 0.10f, 0.24f), boot);
    }

    // ---------------------------------------------------------------------------------------------
    // План и кадр
    // ---------------------------------------------------------------------------------------------

    private void RebuildCrowd()
    {
        _crowdFrame = null;
        _crowdPlan = null;
        _crowdRuntime = null;
        _crowdRoamPlan = null;
        _crowdRoamRuntime = null;
        _crowdFrameLogged = false;
        if (!_crowdBuilt)
        {
            return;
        }

        PopulationPlan? population = null;
        try
        {
            population = HubPopulationCompanion.BuildStationPlan(
                _worldSeed,
                _stationName,
                _planetType,
                _fanSystemIndex);
        }
        catch (Exception ex)
        {
            Log.Warning("StationHub", $"Толпа: PopulationPlan недоступен ({ex.Message}), план без связи со слотами.");
        }

        // Толпа по всей станции: зоны/ярусы схемы «как построено» (зал, коридоры, комнаты,
        // отсеки, район, галерея) вместо только зала ожидания. План не трогает симуляцию.
        if (_hubScheme != null && population != null)
        {
            try
            {
                StationCrowdRoamPlan roam = StationCrowdRoamPlan.BuildForPopulation(
                    _hubScheme,
                    population,
                    _worldSeed,
                    _crowdDensity);
                _crowdRoamPlan = roam;
                _crowdRoamRuntime = new StationCrowdRoamRuntime(roam, StationCrowdBudget.For(_crowdLowSpec));
                Log.Info(
                    "StationHub",
                    $"Толпа по станции: {roam.Density} жителей, зон {roam.AreaCount}, ярусов {roam.LevelCount}, "
                        + $"на палубах {LevelDistribution(roam)}, LowSpec={_crowdLowSpec}, сид 0x{_worldSeed:X16}.");
            }
            catch (Exception ex)
            {
                Log.Warning("StationHub", $"Толпа по станции недоступна ({ex.Message}), используется legacy-план.");
                _crowdRoamPlan = null;
                _crowdRoamRuntime = null;
            }
        }

        if (_crowdRoamRuntime != null)
        {
            return;
        }

        StationCrowdPlan plan;
        try
        {
            // Толпа связана с тем же PopulationPlan, что и панель населения: слоты жителей
            // стабильны и пригодны для имён/диалогов без изменения симуляции и снимка мира.
            plan = HubPopulationCompanion.BuildCrowdPlan(
                _worldSeed,
                _stationName,
                _planetType,
                _crowdDensity,
                _fanSystemIndex);
        }
        catch (Exception ex)
        {
            Log.Warning("StationHub", $"Толпа: PopulationPlan недоступен ({ex.Message}), план без связи со слотами.");
            plan = StationCrowdPlan.Build(_worldSeed, _crowdDensity);
        }

        _crowdPlan = plan;
        _crowdRuntime = new StationCrowdRuntime(_crowdPlan, StationCrowdBudget.For(_crowdLowSpec));
        Log.Info(
            "StationHub",
            $"Толпа: {_crowdPlan.Density} жителей, Population-слотов {_crowdPlan.PopulationSlotCount}, "
                + $"LowSpec={_crowdLowSpec}, MultiMesh-узлов {CrowdBatchCount}, сид 0x{_worldSeed:X16}.");
    }

    private static string LevelDistribution(StationCrowdRoamPlan plan)
    {
        var parts = new List<string>(plan.LevelCount);
        for (int level = 0; level < plan.LevelCount; level++)
        {
            parts.Add($"{level + 1}:{plan.ResidentsOnLevel(level)}");
        }

        return string.Join(" ", parts);
    }

    private void UpdateCrowd(float time)
    {
        if (!_crowdBuilt || _crowdRoot == null)
        {
            return;
        }

        if (!_crowdEnabled)
        {
            _crowdRoot.Visible = false;
            return;
        }

        _crowdRoot.Visible = true;
        if (_crowdRuntime == null && _crowdRoamRuntime == null)
        {
            return;
        }

        Vector3 eye = _player?.Position ?? Vector3.Zero;
        string room = _currentRoomId;
        if (string.IsNullOrEmpty(room))
        {
            if (_crowdRoamPlan != null)
            {
                // В процедурных зонах текущая зона может быть ещё не объявлена — берём реальную
                // зону схемы по координатам и высоте, чтобы толпа не мигала на старте.
                int areaIndex = _crowdRoamPlan.FindAreaAt(eye.X, eye.Z, eye.Y);
                room = areaIndex >= 0 ? _crowdRoamPlan.Areas[areaIndex].ZoneId : string.Empty;
            }
            else
            {
                // Legacy-хаб: зона по координатам зала/комнат.
                int index = StationCrowdCatalog.RoomIndexAt(eye.X, eye.Z);
                room = index >= 0 ? StationCrowdCatalog.Rooms[index].Id : string.Empty;
            }
        }

        StationCrowdFrame frame;
        if (_crowdRoamRuntime != null && _crowdRoamPlan != null)
        {
            int viewerLevel = _crowdRoamPlan.LevelAt(eye.X, eye.Z, eye.Y);
            frame = _crowdRoamRuntime.Evaluate(time, eye.X, eye.Y, eye.Z, room, _crowdLowSpec, viewerLevel);
        }
        else
        {
            frame = _crowdRuntime!.Evaluate(time, eye.X, 0.0f, eye.Z, room, _crowdLowSpec);
        }

        _crowdFrame = frame;
        if (!_crowdFrameLogged)
        {
            _crowdFrameLogged = true;
            Log.Info(
                "StationHub",
                $"Толпа в кадре: {frame.DrawnCount} инстансов (full {frame.Full.Count}, simple {frame.Simplified.Count}, "
                    + $"billboard {frame.Billboard.Count}), зон {frame.VisibleRoomCount}, ярусов {frame.VisibleDeckCount}, "
                    + $"срезано комнатой {frame.CulledByRoom}, бюджетом {frame.CulledByBudget}, дальней палубой {frame.CulledByDeck}.");
        }

        UpdateCrowdFull(frame.Full, time);
        UpdateCrowdSimplified(frame.Simplified, time);
        UpdateCrowdBillboards(frame.Billboard, time);
    }

    /// <summary>
    /// Мягкое сопротивление толпы: 1.0 без контакта, до 0.55 вплотную. Игрок никогда не
    /// останавливается полностью — толпа расступается, а не блокирует проход.
    /// </summary>
    private float CrowdContactSpeedScale(float x, float y, float z)
    {
        float nearestSquared = NearestCrowdDistanceSquared(x, y, z);
        if (nearestSquared >= StationCrowdAvoidance.SoftContactDistance * StationCrowdAvoidance.SoftContactDistance)
        {
            return 1.0f;
        }

        return StationCrowdAvoidance.PlayerSpeedScale(MathF.Sqrt(nearestSquared));
    }

    /// <summary>Крошечный мягкий толчок игрока от ближайшего перекрывающегося жителя.</summary>
    private (float X, float Z) CrowdPlayerPushback(float x, float y, float z)
    {
        StationCrowdFrame? frame = _crowdFrame;
        if (frame == null)
        {
            return (0.0f, 0.0f);
        }

        float best = float.MaxValue;
        float bestX = 0.0f;
        float bestZ = 0.0f;
        AccumulateNearest(frame.Full, x, y, z, ref best, ref bestX, ref bestZ);
        AccumulateNearest(frame.Simplified, x, y, z, ref best, ref bestX, ref bestZ);
        AccumulateNearest(frame.Billboard, x, y, z, ref best, ref bestX, ref bestZ);
        if (best >= StationCrowdAvoidance.PlayerSeparation * StationCrowdAvoidance.PlayerSeparation)
        {
            return (0.0f, 0.0f);
        }

        return StationCrowdAvoidance.PlayerPushback(x, z, bestX, bestZ);
    }

    private float NearestCrowdDistanceSquared(float x, float y, float z)
    {
        StationCrowdFrame? frame = _crowdFrame;
        if (frame == null)
        {
            return float.MaxValue;
        }

        float best = float.MaxValue;
        float ignoredX = 0.0f;
        float ignoredZ = 0.0f;
        AccumulateNearest(frame.Full, x, y, z, ref best, ref ignoredX, ref ignoredZ);
        AccumulateNearest(frame.Simplified, x, y, z, ref best, ref ignoredX, ref ignoredZ);
        AccumulateNearest(frame.Billboard, x, y, z, ref best, ref ignoredX, ref ignoredZ);
        return best;
    }

    private static void AccumulateNearest(
        IReadOnlyList<StationCrowdInstance> instances,
        float x,
        float y,
        float z,
        ref float best,
        ref float bestX,
        ref float bestZ)
    {
        for (int i = 0; i < instances.Count; i++)
        {
            StationCrowdInstance instance = instances[i];
            // Жители на другом ярусе не замедляют и не толкают игрока.
            if (MathF.Abs(instance.Y - y) > 1.2f)
            {
                continue;
            }

            float dx = instance.X - x;
            float dz = instance.Z - z;
            float distanceSquared = (dx * dx) + (dz * dz);
            if (distanceSquared < best)
            {
                best = distanceSquared;
                bestX = instance.X;
                bestZ = instance.Z;
            }
        }
    }

    private void UpdateCrowdFull(IReadOnlyList<StationCrowdInstance> instances, float time)
    {
        if (_crowdArmLeft == null || _crowdArmRight == null
            || _crowdLegLeft == null || _crowdLegRight == null)
        {
            return;
        }

        Array.Clear(_crowdBodyVisible);
        int count = instances.Count;
        for (int i = 0; i < count; i++)
        {
            StationCrowdInstance instance = instances[i];
            float bob = CrowdBob(instance, time);
            Transform3D root = CrowdRootTransform(instance, bob);
            Color color = CrowdColor(instance);
            int family = (int)instance.Body;
            if (family < 0 || family >= CrowdBodyFamilyCount)
            {
                family = 0;
            }

            CrowdBuffer? body = _crowdBodies[family];
            if (body == null)
            {
                continue;
            }

            int bodyIndex = _crowdBodyVisible[family]++;
            WriteCrowdInstance(body, bodyIndex, root, Vector3.Zero, 0.0f, color);

            if (instance.Body == StationCrowdBody.Energy)
            {
                // Энергосущность парит: общие конечности скрываем нулевым масштабом.
                WriteCrowdHidden(_crowdArmLeft, i);
                WriteCrowdHidden(_crowdArmRight, i);
                WriteCrowdHidden(_crowdLegLeft, i);
                WriteCrowdHidden(_crowdLegRight, i);
                continue;
            }

            float legSwing = Mathf.Sin(instance.StepPhase) * 0.55f * instance.WalkBlend;
            float armSwing = Mathf.Sin(instance.StepPhase + Mathf.Pi) * 0.40f * instance.WalkBlend;
            float idleArm = instance.WalkBlend < 0.01f ? 0.05f * Mathf.Sin((time * 1.4f) + instance.StepPhase) : 0.0f;

            WriteCrowdInstance(_crowdArmLeft, i, root, CrowdArmLeftPivot, armSwing + idleArm, color);
            WriteCrowdInstance(_crowdArmRight, i, root, CrowdArmRightPivot, -armSwing - idleArm, color);
            WriteCrowdInstance(_crowdLegLeft, i, root, CrowdLegLeftPivot, legSwing, color);
            WriteCrowdInstance(_crowdLegRight, i, root, CrowdLegRightPivot, -legSwing, color);
        }

        for (int family = 0; family < CrowdBodyFamilyCount; family++)
        {
            if (_crowdBodies[family] is { } buffer)
            {
                SetCrowdVisibleCount(buffer, _crowdBodyVisible[family]);
            }
        }

        SetCrowdVisibleCount(_crowdArmLeft, count);
        SetCrowdVisibleCount(_crowdArmRight, count);
        SetCrowdVisibleCount(_crowdLegLeft, count);
        SetCrowdVisibleCount(_crowdLegRight, count);
    }

    private void UpdateCrowdSimplified(IReadOnlyList<StationCrowdInstance> instances, float time)
    {
        Array.Clear(_crowdSimplifiedVisible);
        int count = instances.Count;
        for (int i = 0; i < count; i++)
        {
            StationCrowdInstance instance = instances[i];
            float bob = CrowdBob(instance, time);
            Transform3D root = CrowdRootTransform(instance, bob);
            Color color = CrowdColor(instance);
            int family = (int)instance.Body;
            if (family < 0 || family >= CrowdBodyFamilyCount)
            {
                family = 0;
            }

            CrowdBuffer? body = _crowdSimplifiedBodies[family];
            if (body == null)
            {
                continue;
            }

            int bodyIndex = _crowdSimplifiedVisible[family]++;
            WriteCrowdInstance(body, bodyIndex, root, Vector3.Zero, 0.0f, color);
        }

        for (int family = 0; family < CrowdBodyFamilyCount; family++)
        {
            if (_crowdSimplifiedBodies[family] is { } buffer)
            {
                SetCrowdVisibleCount(buffer, _crowdSimplifiedVisible[family]);
            }
        }
    }

    private void UpdateCrowdBillboards(IReadOnlyList<StationCrowdInstance> instances, float time)
    {
        if (_crowdBillboard == null)
        {
            return;
        }

        int count = instances.Count;
        for (int i = 0; i < count; i++)
        {
            StationCrowdInstance instance = instances[i];
            float bob = CrowdBob(instance, time);
            float scale = instance.Scale * instance.HeightScale;
            float width = scale * instance.WidthScale;
            var basis = Basis.Identity.Scaled(new Vector3(width, scale, width));
            var transform = new Transform3D(basis, new Vector3(instance.X, instance.Y + bob, instance.Z));
            _crowdBillboard.Mesh.SetInstanceTransform(i, transform);
            SetCrowdInstanceColor(_crowdBillboard, i, CrowdColor(instance));
        }

        SetCrowdVisibleCount(_crowdBillboard, count);
    }

    private static Transform3D CrowdRootTransform(in StationCrowdInstance instance, float bob)
    {
        float height = instance.Scale * instance.HeightScale;
        float width = height * instance.WidthScale;
        Basis basis = new Basis(Vector3.Up, instance.YawRadians)
            .Scaled(new Vector3(width, height, width));
        return new Transform3D(basis, new Vector3(instance.X, instance.Y + bob, instance.Z));
    }

    private Color CrowdColor(in StationCrowdInstance instance)
    {
        StationCrowdRaceProfile profile = StationCrowdRaceCatalog.Profile(instance.Race);
        uint baseRgb = instance.Body == StationCrowdBody.Energy ? profile.SkinRgb : profile.OutfitRgb;
        Color baseColor = RgbColor(baseRgb);
        if (_crowdColors.Length == 0)
        {
            return baseColor;
        }

        int palette = instance.PaletteIndex % _crowdColors.Length;
        if (palette < 0)
        {
            palette += _crowdColors.Length;
        }

        // Палитра слота даёт лёгкую вариацию внутри расы, но не перекрашивает её целиком.
        return baseColor.Lerp(_crowdColors[palette], 0.18f);
    }

    private static Color RgbColor(uint rgb) => new(
        ((rgb >> 16) & 0xFF) / 255.0f,
        ((rgb >> 8) & 0xFF) / 255.0f,
        (rgb & 0xFF) / 255.0f);

    private static float CrowdBob(in StationCrowdInstance instance, float time)
    {
        if (instance.WalkBlend > 0.01f)
        {
            return Mathf.Abs(Mathf.Sin(instance.StepPhase)) * 0.04f * instance.WalkBlend;
        }

        return Mathf.Sin((time * 1.6f) + instance.StepPhase) * 0.012f;
    }

    private void WriteCrowdInstance(
        CrowdBuffer buffer,
        int index,
        Transform3D root,
        Vector3 pivot,
        float swingRadians,
        Color color)
    {
        var local = new Transform3D(new Basis(Vector3.Right, swingRadians), pivot);
        buffer.Mesh.SetInstanceTransform(index, root * local);
        SetCrowdInstanceColor(buffer, index, color);
    }

    private static void WriteCrowdHidden(CrowdBuffer buffer, int index)
    {
        buffer.Mesh.SetInstanceTransform(index, new Transform3D(Basis.Identity.Scaled(Vector3.Zero), Vector3.Zero));
    }

    private void SetCrowdInstanceColor(CrowdBuffer buffer, int index, Color color)
    {
        // Цвет — самый дорогой вызов в кадре; меняем его только при смене цвета/жителя.
        if (buffer.LastColor[index] == color)
        {
            return;
        }

        buffer.Mesh.SetInstanceColor(index, color);
        buffer.LastColor[index] = color;
    }

    private static void SetCrowdVisibleCount(CrowdBuffer buffer, int count)
    {
        int capacity = buffer.Mesh.InstanceCount;
        buffer.Mesh.VisibleInstanceCount = Mathf.Clamp(count, 0, capacity);
    }

    // ---------------------------------------------------------------------------------------------
    // Сборщик нейтральной геометрии (vertex colors белые/серые, цвет костюма — инстансный)
    // ---------------------------------------------------------------------------------------------

    private sealed class CrowdMeshBuilder
    {
        private readonly List<Vector3> _vertices = new();
        private readonly List<Vector3> _normals = new();
        private readonly List<Color> _colors = new();

        public void AddBox(Vector3 center, Vector3 size, Color color)
        {
            float hx = size.X * 0.5f;
            float hy = size.Y * 0.5f;
            float hz = size.Z * 0.5f;
            float x0 = center.X - hx;
            float x1 = center.X + hx;
            float y0 = center.Y - hy;
            float y1 = center.Y + hy;
            float z0 = center.Z - hz;
            float z1 = center.Z + hz;

            AddQuad(
                new Vector3(x1, y0, z0), new Vector3(x1, y0, z1),
                new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), color, Vector3.Right);
            AddQuad(
                new Vector3(x0, y0, z1), new Vector3(x0, y0, z0),
                new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), color, Vector3.Left);
            AddQuad(
                new Vector3(x0, y0, z1), new Vector3(x1, y0, z1),
                new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), color, Vector3.Back);
            AddQuad(
                new Vector3(x1, y0, z0), new Vector3(x0, y0, z0),
                new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), color, Vector3.Forward);
            AddQuad(
                new Vector3(x0, y1, z1), new Vector3(x1, y1, z1),
                new Vector3(x1, y1, z0), new Vector3(x0, y1, z0), color, Vector3.Up);
            AddQuad(
                new Vector3(x0, y0, z0), new Vector3(x1, y0, z0),
                new Vector3(x1, y0, z1), new Vector3(x0, y0, z1), color, Vector3.Down);
        }

        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
            => AddQuad(a, b, c, d, color, Vector3.Back);

        private void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, Vector3 normal)
        {
            Push(a, normal, color);
            Push(b, normal, color);
            Push(c, normal, color);
            Push(a, normal, color);
            Push(c, normal, color);
            Push(d, normal, color);
        }

        private void Push(Vector3 vertex, Vector3 normal, Color color)
        {
            _vertices.Add(vertex);
            _normals.Add(normal);
            _colors.Add(color);
        }

        public ArrayMesh Build()
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _vertices.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }
    }
}