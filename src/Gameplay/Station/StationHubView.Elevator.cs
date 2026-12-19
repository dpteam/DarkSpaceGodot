using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Station.Elevator;
using DarkSpace.Core.Station.Mega;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Gameplay.Hub;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.Gameplay.Station;

// Лифт станции: шахта, кабина, двери и площадки на всех палубах мега-плана.
// Всё строится в той же сцене хаба рядом с лифтовым холлом района: движение кабины —
// непрерывное, без загрузок, подмены сцен и телепортов. Модель состояния — чистый C#
// (StationElevatorModel), здесь только 3D-адаптер, HUD-подсказки и панель выбора палубы.
public partial class StationHubView
{
    /// <summary>Идентификатор интерактивной точки панели лифта внутри кабины.</summary>
    public const string ElevatorPanelInteractableId = "elevator_panel";

    /// <summary>Префикс идентификатора кнопки вызова лифта на площадке (<c>elevator_call:&lt;code&gt;</c>).</summary>
    public const string ElevatorCallInteractablePrefix = "elevator_call:";

    // Габариты шахты и кабины (метры). Шахта примыкает к лифтовому холлу района с запада,
    // поэтому площадки и проём кабины лежат на плоскости x = ElevatorLobbyMinX.
    private const float ElevatorShaftMinX = 15.8f;
    private const float ElevatorShaftMaxX = MegaHubDistrictBuilder.ElevatorLobbyMinX;
    private const float ElevatorShaftMinZ = MegaHubDistrictBuilder.ElevatorLobbyMinZ;
    private const float ElevatorShaftMaxZ = MegaHubDistrictBuilder.ElevatorLobbyMaxZ;
    private const float ElevatorDoorCenterZ = MegaHubDistrictBuilder.ElevatorLobbyDoorCenterZ;
    private const float ElevatorShaftWallThickness = 0.30f;
    private const float ElevatorLandingHeight = 3.0f;
    private const float ElevatorFloorThickness = 0.30f;
    private const float ElevatorDoorTravel = 0.80f;
    private const float ElevatorDoorPanelWidth = MegaHubDistrictBuilder.ElevatorShaftDoorWidthMeters * 0.5f;

    // Кабина: внутренняя ширина 2.1 м, глубина 2.3 м, высота 2.6 м.
    private const float ElevatorCabinCenterX = 17.0f;
    private const float ElevatorCabinCenterZ = ElevatorDoorCenterZ;
    private const float ElevatorCabinHalfWidth = 1.05f;
    private const float ElevatorCabinHalfDepth = 1.15f;
    private const float ElevatorCabinHeight = 2.6f;

    private StationElevatorPlan? _elevatorPlan;
    private StationElevatorModel? _elevatorModel;
    private Node3D? _elevatorRoot;
    private Node3D? _elevatorCabin;
    private HubInteractable? _elevatorPanelInteractable;
    private StationElevatorPanel? _elevatorPanel;
    private bool _elevatorPanelOpen;

    // Двери площадок: две створки на каждую палубу (двигаются только у текущей остановки).
    private readonly List<Node3D> _elevatorDoorLeft = new();
    private readonly List<Node3D> _elevatorDoorRight = new();
    private readonly List<Vector3> _elevatorDoorLeftBase = new();
    private readonly List<Vector3> _elevatorDoorRightBase = new();
    private readonly List<OmniLight3D> _elevatorDeckLights = new();

    // Поездка: игрок стоит в кабине, управление движением заморожено до открытия дверей.
    private bool _elevatorRiding;
    private int _elevatorRideDeck = -1;
    private Vector3 _elevatorRideOffset = Vector3.Zero;
    private ElevatorMotionState _elevatorLastState = ElevatorMotionState.Idle;

    /// <summary>План лифта текущей станции (или <see langword="null"/> до постройки).</summary>
    public StationElevatorPlan? ElevatorPlan => _elevatorPlan;

    /// <summary>Детерминированная модель лифта текущей станции (или <see langword="null"/>).</summary>
    public StationElevatorModel? ElevatorModel => _elevatorModel;

    /// <summary>Идёт ли поездка в кабине (управление движением заморожено до остановки).</summary>
    public bool IsElevatorRiding => _elevatorRiding;

    /// <summary>Число палуб-остановок лифта (0, если лифт не построен).</summary>
    public int ElevatorDeckCount => _elevatorPlan?.DeckCount ?? 0;

    /// <summary>Игрок находится внутри кабины лифта (по фактической геометрии сцены).</summary>
    /// <param name="position">Позиция игрока в локальных координатах станции.</param>
    public bool IsInsideElevatorCabin(Vector3 position)
    {
        if (_elevatorModel is null)
        {
            return false;
        }

        float dy = Mathf.Abs(position.Y - (float)_elevatorModel.CarY);
        return dy <= 1.6f
            && position.X >= ElevatorCabinCenterX - ElevatorCabinHalfWidth
            && position.X <= ElevatorCabinCenterX + ElevatorCabinHalfWidth
            && position.Z >= ElevatorCabinCenterZ - ElevatorCabinHalfDepth
            && position.Z <= ElevatorCabinCenterZ + ElevatorCabinHalfDepth;
    }

    /// <summary>
    /// Строит лифт по мега-плану и бесшовной привязке: шахту, кабину, площадки на всех палубах,
    /// двери, указатели, кнопки вызова и интерактивную панель. Вызывается из
    /// <c>BuildMegaHubAnnexes</c> до первого кадра прогулки.
    /// </summary>
    /// <param name="plan">Мега-план станции.</param>
    /// <param name="binding">Бесшовная привязка якорей того же плана.</param>
    private void BuildElevator(MegaStationPlan plan, MegaStationSeamlessBinding binding)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(binding);
        ClearElevator();
        if (_world is null)
        {
            return;
        }

        StationElevatorPlan elevator = StationElevatorPlanner.Build(
            plan,
            binding,
            new StationElevatorOptions
            {
                ShaftId = "main",
                LowSpec = PlatformProfile.LowSpec,
            });
        var model = new StationElevatorModel(elevator);

        _elevatorPlan = elevator;
        _elevatorModel = model;
        _elevatorRoot = new Node3D { Name = "StationElevator" };
        _world.AddChild(_elevatorRoot);

        BuildElevatorShaft();
        BuildElevatorCabin();
        for (int i = 0; i < elevator.Decks.Count; i++)
        {
            BuildElevatorLanding(elevator.Decks[i], isGroundLobby: i == 0);
        }

        // Указатель из восточного кольцевого коридора к лифтовому холлу (над проёмом).
        AddDoorwaySign(
            _elevatorRoot,
            "ElevatorLobbySign",
            new Vector3(MegaHubDistrictBuilder.ElevatorLobbyMaxX + 0.05f, 2.55f, ElevatorDoorCenterZ),
            90.0f,
            "ЛИФТ · ВСЕ ПАЛУБЫ",
            ColCyanBright,
            2.2f);

        // Панель в кабине: подсказка «[E] Панель лифта», выбор палубы.
        _elevatorPanelInteractable = new HubInteractable
        {
            Id = ElevatorPanelInteractableId,
            Kind = HubInteractableKind.ElevatorPanel,
            Label = "Панель лифта · выбор палубы",
            Position = new Vector3(ElevatorCabinCenterX, 0.0f, ElevatorCabinCenterZ),
            Radius = 0.1f,
        };
        RegisterMegaInteractable(_elevatorPanelInteractable);

        ApplyElevatorVisuals();
        Log.Info(
            "StationHub",
            $"Лифт «{elevator.ShaftCode}»: палуб {elevator.DeckCount}, шахта до {elevator.TopFloorY + ElevatorLandingHeight:0.0} м, "
            + $"старт на палубе {elevator.Decks[model.CurrentDeckIndex].Code}.");
    }

    /// <summary>Удаляет узлы лифта, его интерактивные точки и закрывает панель прошлого запуска.</summary>
    private void ClearElevator()
    {
        if (_elevatorRoot is not null && _world is not null)
        {
            foreach (HubInteractable item in _elevatorInteractables)
            {
                _interactables.Remove(item);
            }

            if (_elevatorPanelInteractable is not null)
            {
                _interactables.Remove(_elevatorPanelInteractable);
            }

            _world.RemoveChild(_elevatorRoot);
            _elevatorRoot.QueueFree();
        }

        _elevatorInteractables.Clear();
        _elevatorDoorLeft.Clear();
        _elevatorDoorRight.Clear();
        _elevatorDoorLeftBase.Clear();
        _elevatorDoorRightBase.Clear();
        _elevatorDeckLights.Clear();
        _elevatorRoot = null;
        _elevatorCabin = null;
        _elevatorPlan = null;
        _elevatorModel = null;
        _elevatorPanelInteractable = null;
        _elevatorRiding = false;
        _elevatorRideDeck = -1;
        _elevatorLastState = ElevatorMotionState.Idle;
        _elevatorPanelOpen = false;
        _elevatorPanel?.Close();
    }

    private readonly List<HubInteractable> _elevatorInteractables = new();

    private void BuildElevatorShaft()
    {
        if (_elevatorRoot is null || _elevatorPlan is null)
        {
            return;
        }

        float top = (float)(_elevatorPlan.TopFloorY + ElevatorLandingHeight) + 0.4f;
        Color wall = new(0.055f, 0.08f, 0.15f);
        Color trim = ColSteel;
        float midY = (top - 0.4f) * 0.5f;
        float height = top + 0.4f;
        float width = ElevatorShaftMaxX - ElevatorShaftMinX;
        float depth = ElevatorShaftMaxZ - ElevatorShaftMinZ;

        // Стенки шахты: север/юг/запад. Восточная сторона собрана из стен площадок с проёмами дверей.
        AddSolidBox(
            _elevatorRoot,
            "ShaftNorth",
            new Vector3((ElevatorShaftMinX + ElevatorShaftMaxX) * 0.5f, midY, ElevatorShaftMinZ - (ElevatorShaftWallThickness * 0.5f)),
            new Vector3(width + ElevatorShaftWallThickness, height, ElevatorShaftWallThickness),
            Lit(wall));
        AddSolidBox(
            _elevatorRoot,
            "ShaftSouth",
            new Vector3((ElevatorShaftMinX + ElevatorShaftMaxX) * 0.5f, midY, ElevatorShaftMaxZ + (ElevatorShaftWallThickness * 0.5f)),
            new Vector3(width + ElevatorShaftWallThickness, height, ElevatorShaftWallThickness),
            Lit(wall));
        AddSolidBox(
            _elevatorRoot,
            "ShaftWest",
            new Vector3(ElevatorShaftMinX - (ElevatorShaftWallThickness * 0.5f), midY, ElevatorCabinCenterZ),
            new Vector3(ElevatorShaftWallThickness, height, depth + ElevatorShaftWallThickness),
            Lit(wall));
        AddSolidBox(
            _elevatorRoot,
            "ShaftCap",
            new Vector3((ElevatorShaftMinX + ElevatorShaftMaxX) * 0.5f, top, ElevatorCabinCenterZ),
            new Vector3(width + 0.3f, 0.25f, depth + 0.3f),
            Lit(wall.Lerp(ColSteelDark, 0.4f)));

        // Направляющие и служебные полосы внутри шахты: читается вертикаль без лишних источников света.
        for (int side = -1; side <= 1; side += 2)
        {
            AddBox(
                _elevatorRoot,
                "ShaftRail",
                new Vector3(ElevatorCabinCenterX + (side * (ElevatorCabinHalfWidth + 0.12f)), midY, ElevatorCabinCenterZ),
                new Vector3(0.07f, height - 0.6f, 0.07f),
                Lit(trim));
        }

        AddBox(
            _elevatorRoot,
            "ShaftBottomGlow",
            new Vector3((ElevatorShaftMinX + ElevatorShaftMaxX) * 0.5f, -0.02f, ElevatorCabinCenterZ),
            new Vector3(width - 0.4f, 0.02f, 0.10f),
            Unshaded(ColAmber));
    }

    private void BuildElevatorCabin()
    {
        if (_elevatorRoot is null)
        {
            return;
        }

        var cabin = new Node3D
        {
            Name = "ElevatorCabin",
            Position = new Vector3(ElevatorCabinCenterX, 0.0f, ElevatorCabinCenterZ),
        };
        _elevatorRoot.AddChild(cabin);
        _elevatorCabin = cabin;

        Color shell = new(0.10f, 0.16f, 0.28f);
        Color trim = ColSteel;
        Color floor = new(0.09f, 0.13f, 0.22f);
        float halfW = ElevatorCabinHalfWidth;
        float halfD = ElevatorCabinHalfDepth;

        AddBox(cabin, "CabinFloor", new Vector3(0.05f, -0.10f, 0.0f), new Vector3((halfW * 2.0f) + 0.20f, 0.20f, halfD * 2.0f), Lit(floor));
        AddColliderBox(cabin, "CabinFloorCollider", new Vector3(0.05f, -0.20f, 0.0f), new Vector3((halfW * 2.0f) + 0.20f, 0.40f, halfD * 2.0f));
        AddBox(cabin, "CabinCeiling", new Vector3(0.0f, ElevatorCabinHeight + 0.08f, 0.0f), new Vector3(halfW * 2.0f, 0.16f, halfD * 2.0f), Lit(shell));
        AddColliderBox(cabin, "CabinCeilingCollider", new Vector3(0.0f, ElevatorCabinHeight + 0.16f, 0.0f), new Vector3(halfW * 2.0f, 0.16f, halfD * 2.0f));

        // Стены: север/юг/запад; восток — проём дверей (перемычка сверху и стойки).
        AddSolidBox(cabin, "CabinWallNorth", new Vector3(0.0f, ElevatorCabinHeight * 0.5f, -halfD), new Vector3(halfW * 2.0f, ElevatorCabinHeight, 0.12f), Lit(shell));
        AddSolidBox(cabin, "CabinWallSouth", new Vector3(0.0f, ElevatorCabinHeight * 0.5f, halfD), new Vector3(halfW * 2.0f, ElevatorCabinHeight, 0.12f), Lit(shell));
        AddSolidBox(cabin, "CabinWallWest", new Vector3(-halfW, ElevatorCabinHeight * 0.5f, 0.0f), new Vector3(0.12f, ElevatorCabinHeight, halfD * 2.0f), Lit(shell));
        AddSolidBox(
            cabin,
            "CabinDoorLintel",
            new Vector3(halfW, (MegaHubDistrictBuilder.ElevatorShaftDoorHeightMeters + ElevatorCabinHeight) * 0.5f, 0.0f),
            new Vector3(0.12f, ElevatorCabinHeight - MegaHubDistrictBuilder.ElevatorShaftDoorHeightMeters, halfD * 2.0f),
            Lit(shell));

        AddBox(cabin, "CabinTrimBase", new Vector3(0.0f, 0.08f, 0.0f), new Vector3(halfW * 2.0f - 0.08f, 0.05f, halfD * 2.0f - 0.08f), Unshaded(ColCyanBright));
        AddBox(cabin, "CabinCeilingGlow", new Vector3(0.0f, ElevatorCabinHeight - 0.02f, 0.0f), new Vector3(halfW * 1.2f, 0.03f, halfD * 1.0f), Unshaded(ColWhite));
        AddOmni(cabin, "CabinLight", new Vector3(0.0f, ElevatorCabinHeight - 0.35f, 0.0f), ColCyanBright.Lerp(ColWhite, 0.6f), 0.95f, 4.6f);

        // Панель выбора палубы на северной стене: корпус, экран, кнопки-индикаторы.
        var console = new Node3D { Name = "CabinPanel", Position = new Vector3(0.0f, 0.0f, -halfD + 0.02f) };
        cabin.AddChild(console);
        AddBox(console, "Body", new Vector3(0.0f, 1.28f, 0.0f), new Vector3(0.72f, 0.56f, 0.10f), Lit(ColSteelDark));
        AddBox(console, "Screen", new Vector3(0.0f, 1.36f, 0.07f), new Vector3(0.58f, 0.28f, 0.03f), Unshaded(new Color(0.03f, 0.22f, 0.24f)));
        AddBox(console, "ScreenLineA", new Vector3(0.0f, 1.42f, 0.09f), new Vector3(0.46f, 0.02f, 0.01f), Unshaded(ColCyanBright));
        AddBox(console, "ScreenLineB", new Vector3(0.0f, 1.34f, 0.09f), new Vector3(0.30f, 0.02f, 0.01f), Unshaded(ColAmber));
        AddBox(console, "ButtonRow", new Vector3(0.0f, 1.06f, 0.06f), new Vector3(0.54f, 0.08f, 0.03f), Lit(ColSteel));
        foreach (float bx in new[] { -0.20f, -0.10f, 0.0f, 0.10f, 0.20f })
        {
            AddBox(console, "DeckButton", new Vector3(bx, 1.06f, 0.09f), new Vector3(0.05f, 0.04f, 0.02f), Unshaded(ColAmber));
        }

        AddLabel(console, "PanelLabel", new Vector3(0.0f, 1.72f, 0.06f), "ПАНЕЛЬ ЛИФТА", 26, 0.0030f, ColCyanBright);
        AddColliderBox(console, "Collider", new Vector3(0.0f, 1.3f, -0.02f), new Vector3(0.76f, 1.0f, 0.12f));

        // Внутренняя вывеска шахты на западной стене.
        AddDoorwaySign(cabin, "CabinShaftSign", new Vector3(-halfW + 0.10f, 2.30f, 0.0f), 90.0f, "ЛИФТ", ColCyanBright, 1.7f);
    }

    private void BuildElevatorLanding(ElevatorDeckStop stop, bool isGroundLobby)
    {
        if (_elevatorRoot is null || _elevatorPlan is null)
        {
            return;
        }

        float floorY = (float)stop.FloorY;
        MegaHubPocketRect rect = new(
            MegaHubDistrictBuilder.ElevatorLobbyMinX,
            MegaHubDistrictBuilder.ElevatorLobbyMaxX,
            MegaHubDistrictBuilder.ElevatorLobbyMinZ,
            MegaHubDistrictBuilder.ElevatorLobbyMaxZ);
        Color accent = stop.IsSecret ? ColRed : ColAmber;
        Color wall = new(0.06f, 0.095f, 0.17f);
        Color trim = ColSteel;

        var root = new Node3D
        {
            Name = $"ElevatorLanding_{stop.Code}",
            Position = new Vector3(0.0f, floorY, 0.0f),
        };
        _elevatorRoot.AddChild(root);

        if (!isGroundLobby)
        {
            // Верхние площадки: пол, потолок и стены (нижняя площадка уже построена районом).
            AddBox(root, "Floor", new Vector3(rect.CenterX, -ElevatorFloorThickness * 0.5f, rect.CenterZ), new Vector3(rect.Width, ElevatorFloorThickness, rect.Depth), Lit(new Color(0.075f, 0.11f, 0.20f)));
            AddColliderBox(root, "FloorCollider", new Vector3(rect.CenterX, -0.25f, rect.CenterZ), new Vector3(rect.Width, 0.50f, rect.Depth));
            AddBox(root, "Ceiling", new Vector3(rect.CenterX, ElevatorLandingHeight + 0.10f, rect.CenterZ), new Vector3(rect.Width + 0.2f, 0.20f, rect.Depth + 0.2f), Lit(new Color(0.03f, 0.045f, 0.10f)));
            AddColliderBox(root, "CeilingCollider", new Vector3(rect.CenterX, ElevatorLandingHeight + 0.10f, rect.CenterZ), new Vector3(rect.Width + 0.2f, 0.20f, rect.Depth + 0.2f));

            BuildWallX(root, "WallNorth", rect.MinZ, rect.MinX, rect.MaxX, ElevatorLandingHeight, wall, trim, accent);
            BuildWallX(root, "WallSouth", rect.MaxZ, rect.MinX, rect.MaxX, ElevatorLandingHeight, wall, trim, accent);
            BuildWallZ(root, "WallEast", rect.MaxX, rect.MinZ, rect.MaxZ, ElevatorLandingHeight, wall, trim, accent);
        }

        // Западная стена площадки с проёмом дверей кабины (у нижнего холла район её не строит).
        BuildWallZ(
            root,
            "WallShaft",
            rect.MinX,
            rect.MinZ,
            rect.MaxZ,
            ElevatorLandingHeight,
            wall,
            trim,
            accent,
            new WallOpening(
                ElevatorDoorCenterZ - (MegaHubDistrictBuilder.ElevatorShaftDoorWidthMeters * 0.5f),
                ElevatorDoorCenterZ + (MegaHubDistrictBuilder.ElevatorShaftDoorWidthMeters * 0.5f),
                MegaHubDistrictBuilder.ElevatorShaftDoorHeightMeters));

        BuildElevatorDoorFrame(root, accent);
        BuildElevatorDoors(root, floorY, stop);
        BuildElevatorLandingSigns(root, stop, accent);
        BuildElevatorCallPanel(root, stop, accent);

        // Полосы на полу: направление к кабине и «вы здесь».
        AddFloorStrip(root, rect.MinX + 0.35f, rect.MinX + 0.75f, ElevatorDoorCenterZ - 0.75f, ElevatorDoorCenterZ + 0.75f, accent, 0.014f);
        AddFloorStrip(root, rect.MaxX - 0.55f, rect.MaxX - 0.30f, rect.MinZ + 0.35f, rect.MaxZ - 0.35f, accent.Darkened(0.25f), 0.014f);

        if (!PlatformProfile.LowSpec)
        {
            AddCeilingTubeLamp(root, new Vector3(rect.CenterX, ElevatorLandingHeight - 0.16f, rect.CenterZ), 0.0f, accent, 1.1f);
        }

        OmniLight3D deckLight = AddOmni(root, "LandingLight", new Vector3(rect.CenterX, ElevatorLandingHeight - 0.45f, rect.CenterZ), accent.Lerp(ColWhite, 0.55f), 0.75f, 5.6f);
        _elevatorDeckLights.Add(deckLight);

        _megaAnnexZones.Insert(0, new RoomZone(
            "elevator:" + stop.Code,
            $"ЛИФТ · ПАЛУБА {stop.Code} · {stop.ThemeLabel}",
            rect.MinX,
            rect.MaxX,
            rect.MinZ,
            rect.MaxZ,
            floorY - 0.4f,
            floorY + ElevatorLandingHeight));
    }

    private void BuildElevatorDoorFrame(Node3D root, Color accent)
    {
        float half = MegaHubDistrictBuilder.ElevatorShaftDoorWidthMeters * 0.5f;
        float doorTop = MegaHubDistrictBuilder.ElevatorShaftDoorHeightMeters;
        AddBox(root, "DoorPostNorth", new Vector3(MegaHubDistrictBuilder.ElevatorLobbyMinX - 0.05f, doorTop * 0.5f, ElevatorDoorCenterZ - half - 0.045f), new Vector3(0.20f, doorTop, 0.09f), Lit(ColSteel));
        AddBox(root, "DoorPostSouth", new Vector3(MegaHubDistrictBuilder.ElevatorLobbyMinX - 0.05f, doorTop * 0.5f, ElevatorDoorCenterZ + half + 0.045f), new Vector3(0.20f, doorTop, 0.09f), Lit(ColSteel));
        AddBox(root, "DoorHeader", new Vector3(MegaHubDistrictBuilder.ElevatorLobbyMinX - 0.05f, doorTop + 0.09f, ElevatorDoorCenterZ), new Vector3(0.22f, 0.18f, (half * 2.0f) + 0.24f), Lit(ColSteelDark));
        AddBox(root, "DoorGlow", new Vector3(MegaHubDistrictBuilder.ElevatorLobbyMinX - 0.14f, doorTop + 0.01f, ElevatorDoorCenterZ), new Vector3(0.03f, 0.04f, (half * 2.0f) - 0.10f), Unshaded(accent));
    }

    private void BuildElevatorDoors(Node3D root, float floorY, ElevatorDeckStop stop)
    {
        float half = MegaHubDistrictBuilder.ElevatorShaftDoorWidthMeters * 0.5f;
        float doorTop = MegaHubDistrictBuilder.ElevatorShaftDoorHeightMeters;
        float x = MegaHubDistrictBuilder.ElevatorLobbyMinX - 0.02f;
        Color panel = ColDoor.Lerp(ColSteel, 0.35f);
        Color seam = stop.IsSecret ? ColRed : ColCyanBright;

        var left = new Node3D
        {
            Name = "DoorLeft",
            Position = new Vector3(x, floorY, ElevatorDoorCenterZ - (half * 0.5f)),
        };
        var right = new Node3D
        {
            Name = "DoorRight",
            Position = new Vector3(x, floorY, ElevatorDoorCenterZ + (half * 0.5f)),
        };
        root.AddChild(left);
        root.AddChild(right);

        AddSolidBox(left, "Panel", new Vector3(0.0f, doorTop * 0.5f, 0.0f), new Vector3(0.09f, doorTop, half), Lit(panel));
        AddSolidBox(right, "Panel", new Vector3(0.0f, doorTop * 0.5f, 0.0f), new Vector3(0.09f, doorTop, half), Lit(panel));
        AddBox(left, "Seam", new Vector3(0.06f, doorTop * 0.5f, half * 0.5f - 0.01f), new Vector3(0.02f, doorTop - 0.12f, 0.02f), Unshaded(seam));
        AddBox(right, "Seam", new Vector3(0.06f, doorTop * 0.5f, -half * 0.5f + 0.01f), new Vector3(0.02f, doorTop - 0.12f, 0.02f), Unshaded(seam));

        _elevatorDoorLeft.Add(left);
        _elevatorDoorRight.Add(right);
        _elevatorDoorLeftBase.Add(left.Position);
        _elevatorDoorRightBase.Add(right.Position);
    }

    private void BuildElevatorLandingSigns(Node3D root, ElevatorDeckStop stop, Color accent)
    {
        MegaHubPocketRect rect = new(
            MegaHubDistrictBuilder.ElevatorLobbyMinX,
            MegaHubDistrictBuilder.ElevatorLobbyMaxX,
            MegaHubDistrictBuilder.ElevatorLobbyMinZ,
            MegaHubDistrictBuilder.ElevatorLobbyMaxZ);

        AddDoorwaySign(
            root,
            "LandingSign",
            new Vector3(MegaHubDistrictBuilder.ElevatorLobbyMinX + 0.35f, 2.60f, ElevatorDoorCenterZ),
            90.0f,
            $"ЛИФТ · ПАЛУБА {stop.Code}",
            accent,
            2.3f);

        // Табло палубы на восточной стене: код, тема и первые комнаты (данные мега-плана).
        var board = new Node3D
        {
            Name = "DeckBoard",
            Position = new Vector3(rect.MaxX - 0.17f, 1.62f, ElevatorDoorCenterZ - 1.15f),
            RotationDegrees = new Vector3(0.0f, -90.0f, 0.0f),
        };
        root.AddChild(board);
        AddBox(board, "Plate", Vector3.Zero, new Vector3(1.75f, 1.02f, 0.04f), Lit(new Color(0.025f, 0.04f, 0.085f)));
        AddBox(board, "PlateTop", new Vector3(0.0f, 0.53f, 0.005f), new Vector3(1.75f, 0.03f, 0.05f), Unshaded(accent));
        AddBox(board, "PlateBottom", new Vector3(0.0f, -0.53f, 0.005f), new Vector3(1.75f, 0.03f, 0.05f), Unshaded(accent));
        AddLabel(
            board,
            "Lines",
            new Vector3(0.0f, 0.0f, 0.035f),
            ElevatorDeckBoardText(stop),
            22,
            0.0025f,
            accent.Lerp(ColWhite, 0.35f));

        // Кнопка вызова у дверей: интерактивная точка на площадке.
        var call = new HubInteractable
        {
            Id = ElevatorCallInteractablePrefix + stop.Code,
            Kind = HubInteractableKind.ElevatorCall,
            Label = stop.IsSecret ? $"Вызвать лифт (палуба {stop.Code})" : $"Вызов лифта · палуба {stop.Code}",
            Position = new Vector3(rect.MinX + 0.95f, (float)stop.FloorY, rect.MaxZ - 0.55f),
            Radius = 1.7f,
        };
        _elevatorInteractables.Add(call);
        RegisterMegaInteractable(call);
    }

    private static string ElevatorDeckBoardText(ElevatorDeckStop stop)
    {
        var builder = new System.Text.StringBuilder(160);
        builder.Append("ПАЛУБА ").Append(stop.Code).Append(" · ").Append(stop.ThemeLabel);
        if (stop.IsSecret)
        {
            builder.Append(" · СКРЫТА");
        }

        builder.Append('\n');
        builder.Append("КОМНАТ: ").Append(stop.RoomIds.Count);
        int shown = Mathf.Min(3, stop.RoomLabels.Count);
        for (int i = 0; i < shown; i++)
        {
            builder.Append('\n').Append(Shorten(stop.RoomLabels[i], 24));
        }

        if (stop.RoomLabels.Count > shown)
        {
            builder.Append("\n+").Append(stop.RoomLabels.Count - shown).Append(" ЕЩЁ");
        }

        return builder.ToString();
    }

    private void BuildElevatorCallPanel(Node3D root, ElevatorDeckStop stop, Color accent)
    {
        MegaHubPocketRect rect = new(
            MegaHubDistrictBuilder.ElevatorLobbyMinX,
            MegaHubDistrictBuilder.ElevatorLobbyMaxX,
            MegaHubDistrictBuilder.ElevatorLobbyMinZ,
            MegaHubDistrictBuilder.ElevatorLobbyMaxZ);
        var console = new Node3D
        {
            Name = "CallPanel",
            Position = new Vector3(rect.MinX + 0.60f, 0.0f, rect.MaxZ - 0.20f),
            RotationDegrees = new Vector3(0.0f, 180.0f, 0.0f),
        };
        root.AddChild(console);
        AddBox(console, "Body", new Vector3(0.0f, 1.15f, 0.0f), new Vector3(0.34f, 0.48f, 0.10f), Lit(ColSteelDark));
        AddBox(console, "Button", new Vector3(0.0f, 1.18f, 0.07f), new Vector3(0.14f, 0.14f, 0.03f), Unshaded(accent));
        AddBox(console, "Led", new Vector3(0.0f, 1.36f, 0.07f), new Vector3(0.05f, 0.02f, 0.02f), Unshaded(ColCyanBright));
        AddLabel(console, "Label", new Vector3(0.0f, 0.86f, 0.07f), "ВЫЗОВ", 20, 0.0024f, accent);
        AddColliderBox(console, "Collider", new Vector3(0.0f, 1.15f, 0.0f), new Vector3(0.38f, 0.52f, 0.14f));
    }

    /// <summary>
    /// Покадровое обновление лифта: тик модели, двери, кабина и «перенос» игрока во время поездки.
    /// Вызывается из <c>_PhysicsProcess</c> до движения игрока.
    /// </summary>
    /// <param name="dt">Шаг физики, секунды.</param>
    private void TickElevator(float dt)
    {
        if (_elevatorModel is null)
        {
            return;
        }

        _elevatorModel.Tick(dt);
        ElevatorMotionState state = _elevatorModel.State;
        if (state != _elevatorLastState)
        {
            if (state == ElevatorMotionState.Opening)
            {
                AudioDirector.PlayHubCue(HubCue.DoorOpen, -4f, 1.0f);
            }
            else if (state == ElevatorMotionState.Closing)
            {
                AudioDirector.PlayHubCue(HubCue.DoorClose, -5f, 0.95f);
            }

            _elevatorLastState = state;
        }

        ApplyElevatorVisuals();

        if (_elevatorRiding)
        {
            FollowElevatorCar();
            if (_elevatorModel.State == ElevatorMotionState.Open)
            {
                CompleteElevatorRide();
            }

            return;
        }

        // Игрок вошёл в кабину, и кабина уже едет (например, после выбора палубы).
        if (_elevatorModel.IsMoving && _player is not null && IsInsideElevatorCabin(_player.Position))
        {
            BeginElevatorRide(_elevatorModel.TargetDeckIndex >= 0 ? _elevatorModel.TargetDeckIndex : _elevatorModel.CurrentDeckIndex);
        }
    }

    private void ApplyElevatorVisuals()
    {
        if (_elevatorModel is null || _elevatorCabin is null)
        {
            return;
        }

        _elevatorCabin.Position = new Vector3(ElevatorCabinCenterX, (float)_elevatorModel.CarY, ElevatorCabinCenterZ);

        float open = (float)_elevatorModel.DoorOpenFraction;
        int currentDeck = _elevatorModel.CurrentDeckIndex;
        for (int i = 0; i < _elevatorDoorLeft.Count; i++)
        {
            bool here = i == currentDeck && _elevatorModel.State != ElevatorMotionState.Moving;
            float fraction = here ? open : 0.0f;
            Vector3 leftBase = _elevatorDoorLeftBase[i];
            Vector3 rightBase = _elevatorDoorRightBase[i];
            _elevatorDoorLeft[i].Position = new Vector3(leftBase.X, leftBase.Y, leftBase.Z - (fraction * ElevatorDoorTravel));
            _elevatorDoorRight[i].Position = new Vector3(rightBase.X, rightBase.Y, rightBase.Z + (fraction * ElevatorDoorTravel));
        }

        for (int i = 0; i < _elevatorDeckLights.Count; i++)
        {
            _elevatorDeckLights[i].Visible = Math.Abs(i - currentDeck) <= 0;
        }
    }

    private void BeginElevatorRide(int targetDeck)
    {
        if (_player is null || _elevatorModel is null)
        {
            return;
        }

        _elevatorRiding = true;
        _elevatorRideDeck = targetDeck;
        _elevatorRideOffset = new Vector3(
            Mathf.Clamp(_player.Position.X - ElevatorCabinCenterX, -ElevatorCabinHalfWidth + 0.25f, ElevatorCabinHalfWidth - 0.25f),
            0.0f,
            Mathf.Clamp(_player.Position.Z - ElevatorCabinCenterZ, -ElevatorCabinHalfDepth + 0.25f, ElevatorCabinHalfDepth - 0.25f));
        _player.Velocity = Vector3.Zero;
        _currentInteractable = null;
        _currentPrompt = string.Empty;
        _promptBlend = 0.0f;
        _currentRoomId = "elevator:car";
        _currentRoomTitle = $"ЛИФТ · {_elevatorModel.CurrentStop.Code} → {(_elevatorModel.TargetStop?.Code ?? "?")}";
        Log.Info("StationHub", $"Лифт: поездка на палубу {targetDeck} ({_elevatorPlan?.FindDeck(targetDeck)?.Code}).");
    }

    private void FollowElevatorCar()
    {
        if (_player is null || _elevatorModel is null)
        {
            return;
        }

        _player.Position = new Vector3(
            ElevatorCabinCenterX + _elevatorRideOffset.X,
            (float)_elevatorModel.CarY + 0.03f,
            ElevatorCabinCenterZ + _elevatorRideOffset.Z);
        _player.Velocity = Vector3.Zero;
        // Компаньоны не проваливаются в шахту: держим их на полу кабины.
        for (int k = 1; k < MaxCrewCount; k++)
        {
            if (_companions[k] is null)
            {
                continue;
            }

            _companionPositions[k] = new Vector3(
                ElevatorCabinCenterX + _elevatorRideOffset.X + ((k - 2) * 0.35f),
                (float)_elevatorModel.CarY,
                ElevatorCabinCenterZ + _elevatorRideOffset.Z + 0.45f);
        }
    }

    private void CompleteElevatorRide()
    {
        _elevatorRiding = false;
        ElevatorDeckStop? stop = _elevatorPlan?.FindDeck(_elevatorModel?.CurrentDeckIndex ?? -1);
        _elevatorRideDeck = -1;
        PlaceCompanionsAtStart(_player?.Position ?? Vector3.Zero, _playerFacingYaw);
        _currentRoomId = string.Empty;
        _currentRoomTitle = stop is null ? string.Empty : $"ЛИФТ · ПАЛУБА {stop.Code} · {stop.ThemeLabel}";
        ShowBanner(stop is null ? "ЛИФТ: ОСТАНОВКА" : $"ПАЛУБА {stop.Code} · {stop.ThemeLabel} · ДВЕРИ ОТКРЫТЫ");
        Log.Info("StationHub", $"Лифт: прибытие на палубу {stop?.Code ?? "?"}, двери открыты.");
    }

    /// <summary>Русская подсказка HUD для лифта (панель/вызов/поездка) или пустая строка.</summary>
    public string ElevatorHudLine
    {
        get
        {
            if (_elevatorModel is null)
            {
                return string.Empty;
            }

            if (_elevatorRiding)
            {
                return _elevatorModel.StatusLine;
            }

            if (_player is not null && IsInsideElevatorCabin(_player.Position))
            {
                return _elevatorModel.StatusLine;
            }

            return string.Empty;
        }
    }

    private bool TryGetElevatorPanelFocus(out HubInteractable? item, out float distance)
    {
        item = _elevatorPanelInteractable;
        distance = float.MaxValue;
        if (item is null || _elevatorModel is null || _player is null || _elevatorRiding || _elevatorPanelOpen)
        {
            return false;
        }

        if (!IsInsideElevatorCabin(_player.Position))
        {
            return false;
        }

        distance = 0.5f;
        return true;
    }

    private void OpenElevatorPanel()
    {
        if (_elevatorPlan is null || _elevatorModel is null || _phase != HubPhase.Roam)
        {
            return;
        }

        if (_player is null || !IsInsideElevatorCabin(_player.Position))
        {
            ShowBanner("ПАНЕЛЬ ЛИФТА — ВНУТРИ КАБИНЫ");
            return;
        }

        EnsureElevatorPanel();
        if (_elevatorPanel is null || _elevatorPanelOpen)
        {
            return;
        }

        _elevatorPanelOpen = true;
        _elevatorPanel.Open(_elevatorPlan, _elevatorModel);
        SetInputBlocked(true);
        if (!Controls.In(InputContext.StationModal))
        {
            Controls.Push(InputContext.StationModal);
        }
    }

    private void EnsureElevatorPanel()
    {
        if (_elevatorPanel is not null || _hudLayer is null)
        {
            return;
        }

        _elevatorPanel = new StationElevatorPanel { Name = "HubElevatorPanel" };
        _hudLayer.AddChild(_elevatorPanel);
        _elevatorPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _elevatorPanel.Closed += OnElevatorPanelClosed;
        _elevatorPanel.DeckChosen += OnElevatorDeckChosen;
    }

    private void OnElevatorPanelClosed()
    {
        if (!_elevatorPanelOpen)
        {
            return;
        }

        _elevatorPanelOpen = false;
        SetInputBlocked(false);
        if (Controls.In(InputContext.StationModal))
        {
            Controls.Pop(InputContext.StationModal);
        }
    }

    private void OnElevatorDeckChosen(int deckIndex)
    {
        if (_elevatorModel is null || _elevatorPlan is null)
        {
            return;
        }

        bool inside = _player is not null && IsInsideElevatorCabin(_player.Position);
        if (!_elevatorModel.SelectDeck(deckIndex))
        {
            return;
        }

        ElevatorDeckStop? stop = _elevatorPlan.FindDeck(deckIndex);
        if (inside && _elevatorModel.TargetDeckIndex >= 0)
        {
            BeginElevatorRide(deckIndex);
        }

        ShowBanner(stop is null
            ? "ЛИФТ: ПАЛУБА ВЫБРАНА"
            : $"ЛИФТ · ПАЛУБА {stop.Code} · {stop.ThemeLabel}");
        if (_elevatorPanelOpen)
        {
            _elevatorPanel?.Close();
        }
    }

    private void HandleElevatorCall(string interactableId)
    {
        if (_elevatorModel is null || _elevatorPlan is null)
        {
            return;
        }

        string code = interactableId.Substring(ElevatorCallInteractablePrefix.Length);
        ElevatorDeckStop? stop = _elevatorPlan.FindDeckByCode(code);
        if (stop is null)
        {
            return;
        }

        bool here = _elevatorModel.CurrentDeckIndex == stop.DeckIndex
            && _elevatorModel.State is ElevatorMotionState.Idle or ElevatorMotionState.Closing;
        if (!_elevatorModel.Call(stop.DeckIndex))
        {
            return;
        }

        ShowBanner(here
            ? $"ЛИФТ · ПАЛУБА {stop.Code} · ДВЕРИ ОТКРЫВАЮТСЯ"
            : $"ЛИФТ ВЫЗВАН · ЕДЕТ НА ПАЛУБУ {stop.Code}");
    }

    private void ResetElevatorSession()
    {
        _elevatorRiding = false;
        _elevatorRideDeck = -1;
        _elevatorLastState = ElevatorMotionState.Idle;
        if (_elevatorPanelOpen)
        {
            _elevatorPanelOpen = false;
            _elevatorPanel?.Close();
        }
    }
}