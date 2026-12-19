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

    // Габариты шахты и кабины (метры) — единый источник истины в чистой геометрии ядра
    // (StationElevatorGeometry): тесты проверяют те же числа, что строит сцена.
    private const float ElevatorShaftMinX = StationElevatorGeometry.ShaftMinX;
    private const float ElevatorShaftMaxX = StationElevatorGeometry.ShaftMaxX;
    private const float ElevatorShaftMinZ = StationElevatorGeometry.ShaftMinZ;
    private const float ElevatorShaftMaxZ = StationElevatorGeometry.ShaftMaxZ;
    private const float ElevatorDoorCenterZ = StationElevatorGeometry.DoorCenterZ;
    private const float ElevatorShaftWallThickness = StationElevatorGeometry.WallThickness;
    private const float ElevatorLandingHeight = StationElevatorGeometry.LandingHeight;
    private const float ElevatorFloorThickness = StationElevatorGeometry.LandingFloorThickness;
    private const float ElevatorDoorTravel = StationElevatorGeometry.DoorPanelTravel;
    private const float ElevatorDoorWidth = StationElevatorGeometry.DoorWidth;
    private const float ElevatorDoorHeight = StationElevatorGeometry.DoorHeight;
    private const float ElevatorDoorPanelThickness = StationElevatorGeometry.DoorPanelThickness;

    // Кабина: габариты внутреннего объёма заданы геометрией ядра (пол/потолок/стены/проём).
    private const float ElevatorCabinCenterX = StationElevatorGeometry.CarCenterX;
    private const float ElevatorCabinCenterZ = StationElevatorGeometry.CarCenterZ;
    private const float ElevatorCabinHalfWidth = StationElevatorGeometry.CabinHalfWidth;
    private const float ElevatorCabinHalfDepth = StationElevatorGeometry.CabinHalfDepth;
    private const float ElevatorCabinHeight = StationElevatorGeometry.CabinHeight;
    private const float ElevatorCabinShell = StationElevatorGeometry.CabinShell;

    private StationElevatorPlan? _elevatorPlan;
    private StationElevatorGeometry? _elevatorGeometry;
    private StationElevatorModel? _elevatorModel;
    private Node3D? _elevatorRoot;
    private AnimatableBody3D? _elevatorCar;
    private HubInteractable? _elevatorPanelInteractable;
    private StationElevatorPanel? _elevatorPanel;
    private bool _elevatorPanelOpen;

    // Двери площадок: две створки на каждую палубу (двигаются только у текущей остановки)
    // и коллайдер-заглушка, который держит проём закрытым, пока кабина не на палубе.
    private readonly List<Node3D> _elevatorDoorLeft = new();
    private readonly List<Node3D> _elevatorDoorRight = new();
    private readonly List<Vector3> _elevatorDoorLeftBase = new();
    private readonly List<Vector3> _elevatorDoorRightBase = new();
    private readonly List<StaticBody3D> _elevatorDoorGates = new();
    private readonly List<OmniLight3D> _elevatorDeckLights = new();

    // Створки самой кабины и коллайдер проёма: пока кабина едет, проём перекрыт.
    private Node3D? _elevatorCabinDoorLeft;
    private Node3D? _elevatorCabinDoorRight;
    private Vector3 _elevatorCabinDoorLeftBase;
    private Vector3 _elevatorCabinDoorRightBase;
    private CollisionShape3D? _elevatorCabinDoorSeal;
    private bool _elevatorCabinDoorSealDisabled;
    private string _elevatorShaftZoneId = string.Empty;

    // Аудио/баннер: последнее состояние модели и высота кабины на прошлом шаге.
    private ElevatorMotionState _elevatorLastState = ElevatorMotionState.Idle;
    private float _elevatorLastCarY;

    /// <summary>План лифта текущей станции (или <see langword="null"/> до постройки).</summary>
    public StationElevatorPlan? ElevatorPlan => _elevatorPlan;

    /// <summary>Чистая геометрия лифта текущей станции (или <see langword="null"/>).</summary>
    public StationElevatorGeometry? ElevatorGeometry => _elevatorGeometry;

    /// <summary>Детерминированная модель лифта текущей станции (или <see langword="null"/>).</summary>
    public StationElevatorModel? ElevatorModel => _elevatorModel;

    /// <summary>
    /// Игрок находится в кабине лифта. Управление движением не блокируется: кабина —
    /// <see cref="AnimatableBody3D"/>, и ходить внутри можно на ходу.
    /// </summary>
    public bool IsElevatorRiding => _elevatorModel is not null && IsInsideElevatorCabin(PlayerPosition);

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
        StationElevatorGeometry geometry = StationElevatorGeometry.Build(elevator);

        _elevatorPlan = elevator;
        _elevatorGeometry = geometry;
        _elevatorModel = model;
        _elevatorRoot = new Node3D { Name = "StationElevator" };
        _world.AddChild(_elevatorRoot);

        BuildElevatorShaft();
        BuildElevatorCabin();
        for (int i = 0; i < elevator.Decks.Count; i++)
        {
            BuildElevatorLanding(elevator.Decks[i], isGroundLobby: i == 0);
        }

        // Зона HUD шахты: пока кабина едет между палубами, заголовок комнаты не пустой.
        _elevatorShaftZoneId = "elevator:shaft";
        _megaAnnexZones.Insert(0, new RoomZone(
            _elevatorShaftZoneId,
            "ЛИФТ · КАБИНА",
            ElevatorShaftMinX,
            ElevatorShaftMaxX,
            ElevatorShaftMinZ,
            ElevatorShaftMaxZ,
            geometry.BottomY,
            geometry.TopY));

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
        _elevatorDoorGates.Clear();
        _elevatorDeckLights.Clear();
        _elevatorRoot = null;
        _elevatorCar = null;
        _elevatorPlan = null;
        _elevatorGeometry = null;
        _elevatorModel = null;
        _elevatorPanelInteractable = null;
        _elevatorCabinDoorLeft = null;
        _elevatorCabinDoorRight = null;
        _elevatorCabinDoorSeal = null;
        _elevatorCabinDoorSealDisabled = false;
        _elevatorLastCarY = 0.0f;
        _elevatorLastState = ElevatorMotionState.Idle;
        _elevatorPanelOpen = false;
        _elevatorPanel?.Close();

        if (_elevatorShaftZoneId.Length > 0)
        {
            _megaAnnexZones.RemoveAll(zone => string.Equals(zone.Id, _elevatorShaftZoneId, StringComparison.Ordinal));
            _elevatorShaftZoneId = string.Empty;
        }
    }

    private readonly List<HubInteractable> _elevatorInteractables = new();

    private void BuildElevatorShaft()
    {
        if (_elevatorRoot is null || _elevatorPlan is null || _elevatorGeometry is null)
        {
            return;
        }

        StationElevatorGeometry geometry = _elevatorGeometry;
        float top = geometry.TopY;
        float bottom = geometry.BottomY;
        float height = top - bottom;
        float midY = (top + bottom) * 0.5f;
        float width = ElevatorShaftMaxX - ElevatorShaftMinX;
        float depth = ElevatorShaftMaxZ - ElevatorShaftMinZ;
        Color wall = new(0.055f, 0.08f, 0.15f);
        Color trim = ColSteel;

        // Северная/южная/западная стенки и дно: шахта — глухой ствол без просветов в космос.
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
            "ShaftBottom",
            new Vector3((ElevatorShaftMinX + ElevatorShaftMaxX) * 0.5f, bottom + 0.20f, ElevatorCabinCenterZ),
            new Vector3(width, 0.40f, depth),
            Lit(new Color(0.03f, 0.045f, 0.10f)));
        AddSolidBox(
            _elevatorRoot,
            "ShaftCap",
            new Vector3((ElevatorShaftMinX + ElevatorShaftMaxX) * 0.5f, top + 0.12f, ElevatorCabinCenterZ),
            new Vector3(width + 0.3f, 0.25f, depth + 0.3f),
            Lit(wall.Lerp(ColSteelDark, 0.4f)));

        // Восточная плоскость шахты: площадки палуб строят свои стены с проёмом дверей,
        // а пояса между палубами (и над верхней) закрывают то, что раньше зияло просветом.
        for (int i = 0; i < geometry.SealSpans.Count; i++)
        {
            ElevatorSealSpan span = geometry.SealSpans[i];
            if (span.Height <= StationElevatorGeometry.SealEpsilon)
            {
                continue;
            }

            AddSolidBox(
                _elevatorRoot,
                $"ShaftSealBand{i}",
                new Vector3(ElevatorShaftMaxX, (span.MinY + span.MaxY) * 0.5f, ElevatorCabinCenterZ),
                new Vector3(ElevatorShaftWallThickness, span.Height, depth),
                Lit(wall));
        }

        // Направляющие внутри шахты вдоль северной/южной стенок: читается вертикаль без лишнего света.
        for (int side = -1; side <= 1; side += 2)
        {
            AddBox(
                _elevatorRoot,
                "ShaftRail",
                new Vector3(ElevatorCabinCenterX, midY, ElevatorCabinCenterZ + (side * (ElevatorCabinHalfDepth + 0.18f))),
                new Vector3(0.07f, height - 0.6f, 0.07f),
                Lit(trim));
        }

        AddBox(
            _elevatorRoot,
            "ShaftBottomGlow",
            new Vector3((ElevatorShaftMinX + ElevatorShaftMaxX) * 0.5f, bottom + 0.42f, ElevatorCabinCenterZ),
            new Vector3(width - 0.4f, 0.02f, 0.10f),
            Unshaded(ColAmber));
    }

    private void BuildElevatorCabin()
    {
        if (_elevatorRoot is null)
        {
            return;
        }

        float startY = (float)(_elevatorModel?.CarY ?? 0.0);

        // Кабина — AnimatableBody3D (SyncToPhysics): платформа везёт CharacterBody3D игрока
        // физикой, поэтому внутри кабины можно ходить и во время движения.
        var car = new AnimatableBody3D
        {
            Name = "ElevatorCar",
            Position = new Vector3(ElevatorCabinCenterX, startY, ElevatorCabinCenterZ),
            SyncToPhysics = true,
            CollisionLayer = 1u,
            CollisionMask = 0u,
        };
        _elevatorRoot.AddChild(car);
        _elevatorCar = car;

        Color shell = new(0.10f, 0.16f, 0.28f);
        Color floor = new(0.09f, 0.13f, 0.22f);
        float halfW = ElevatorCabinHalfWidth;
        float halfD = ElevatorCabinHalfDepth;
        float outerX = StationElevatorGeometry.CabinOuterHalfWidth;
        float outerZ = StationElevatorGeometry.CabinOuterHalfDepth;
        float floorHalf = StationElevatorGeometry.CabinFloorHalfWidth;
        float doorHalf = ElevatorDoorWidth * 0.5f;
        float postLength = (outerZ * 2.0f) - ElevatorDoorWidth;
        float postCenterZ = (doorHalf + outerZ) * 0.5f;
        float lintelHeight = ElevatorCabinHeight - ElevatorDoorHeight;

        // Пол и потолок: видимая плита + коллайдер той же платформы (игрок стоит на полу кабины).
        AddBox(car, "CabinFloor", new Vector3(0.0f, -StationElevatorGeometry.CabinFloorThickness * 0.5f, 0.0f), new Vector3(floorHalf * 2.0f, StationElevatorGeometry.CabinFloorThickness, outerZ * 2.0f), Lit(floor));
        AddCarCollider(car, "CabinFloorCollider", new Vector3(0.0f, -StationElevatorGeometry.CabinFloorThickness * 0.5f, 0.0f), new Vector3(floorHalf * 2.0f, StationElevatorGeometry.CabinFloorThickness, outerZ * 2.0f));
        AddBox(car, "CabinCeiling", new Vector3(0.0f, ElevatorCabinHeight + (StationElevatorGeometry.CabinCeilingThickness * 0.5f), 0.0f), new Vector3(floorHalf * 2.0f, StationElevatorGeometry.CabinCeilingThickness, outerZ * 2.0f), Lit(shell));
        AddCarCollider(car, "CabinCeilingCollider", new Vector3(0.0f, ElevatorCabinHeight + (StationElevatorGeometry.CabinCeilingThickness * 0.5f), 0.0f), new Vector3(floorHalf * 2.0f, StationElevatorGeometry.CabinCeilingThickness, outerZ * 2.0f));

        // Стены: север/юг/запад — глухие; восток — проём дверей (стойки + перемычка).
        AddBox(car, "CabinWallNorth", new Vector3(0.0f, ElevatorCabinHeight * 0.5f, -halfD), new Vector3(outerX * 2.0f, ElevatorCabinHeight, ElevatorCabinShell), Lit(shell));
        AddCarCollider(car, "CabinWallNorthCollider", new Vector3(0.0f, ElevatorCabinHeight * 0.5f, -halfD), new Vector3(outerX * 2.0f, ElevatorCabinHeight, ElevatorCabinShell));
        AddBox(car, "CabinWallSouth", new Vector3(0.0f, ElevatorCabinHeight * 0.5f, halfD), new Vector3(outerX * 2.0f, ElevatorCabinHeight, ElevatorCabinShell), Lit(shell));
        AddCarCollider(car, "CabinWallSouthCollider", new Vector3(0.0f, ElevatorCabinHeight * 0.5f, halfD), new Vector3(outerX * 2.0f, ElevatorCabinHeight, ElevatorCabinShell));
        AddBox(car, "CabinWallWest", new Vector3(-halfW, ElevatorCabinHeight * 0.5f, 0.0f), new Vector3(ElevatorCabinShell, ElevatorCabinHeight, outerZ * 2.0f), Lit(shell));
        AddCarCollider(car, "CabinWallWestCollider", new Vector3(-halfW, ElevatorCabinHeight * 0.5f, 0.0f), new Vector3(ElevatorCabinShell, ElevatorCabinHeight, outerZ * 2.0f));
        for (int side = -1; side <= 1; side += 2)
        {
            AddBox(car, side < 0 ? "CabinDoorPostNorth" : "CabinDoorPostSouth", new Vector3(halfW, ElevatorCabinHeight * 0.5f, side * postCenterZ), new Vector3(ElevatorCabinShell, ElevatorCabinHeight, postLength), Lit(shell));
            AddCarCollider(car, side < 0 ? "CabinDoorPostNorthCollider" : "CabinDoorPostSouthCollider", new Vector3(halfW, ElevatorCabinHeight * 0.5f, side * postCenterZ), new Vector3(ElevatorCabinShell, ElevatorCabinHeight, postLength));
        }

        AddBox(car, "CabinDoorLintel", new Vector3(halfW, ElevatorDoorHeight + (lintelHeight * 0.5f), 0.0f), new Vector3(ElevatorCabinShell, lintelHeight, ElevatorDoorWidth), Lit(shell));
        AddCarCollider(car, "CabinDoorLintelCollider", new Vector3(halfW, ElevatorDoorHeight + (lintelHeight * 0.5f), 0.0f), new Vector3(ElevatorCabinShell, lintelHeight, ElevatorDoorWidth));

        // Коллайдер проёма кабины: пока двери закрыты/кабина едет, выйти в шахту нельзя.
        _elevatorCabinDoorSeal = new CollisionShape3D
        {
            Name = "CabinDoorwaySeal",
            Position = new Vector3(halfW, ElevatorDoorHeight * 0.5f, 0.0f),
            Shape = new BoxShape3D { Size = new Vector3(ElevatorCabinShell, ElevatorDoorHeight, ElevatorDoorWidth) },
        };
        car.AddChild(_elevatorCabinDoorSeal);

        // Створки кабины: две панели уходят в карманы за стойками (створки площадок — отдельно).
        _elevatorCabinDoorLeft = new Node3D { Name = "CabinDoorLeft", Position = new Vector3(halfW, 0.0f, -doorHalf * 0.5f) };
        _elevatorCabinDoorRight = new Node3D { Name = "CabinDoorRight", Position = new Vector3(halfW, 0.0f, doorHalf * 0.5f) };
        car.AddChild(_elevatorCabinDoorLeft);
        car.AddChild(_elevatorCabinDoorRight);
        AddBox(_elevatorCabinDoorLeft, "Panel", new Vector3(-0.02f, ElevatorDoorHeight * 0.5f, 0.0f), new Vector3(ElevatorDoorPanelThickness, ElevatorDoorHeight, doorHalf), Lit(new Color(0.10f, 0.15f, 0.26f)));
        AddBox(_elevatorCabinDoorRight, "Panel", new Vector3(-0.02f, ElevatorDoorHeight * 0.5f, 0.0f), new Vector3(ElevatorDoorPanelThickness, ElevatorDoorHeight, doorHalf), Lit(new Color(0.10f, 0.15f, 0.26f)));
        AddBox(_elevatorCabinDoorLeft, "Seam", new Vector3(0.01f, ElevatorDoorHeight * 0.5f, doorHalf * 0.5f - 0.01f), new Vector3(0.02f, ElevatorDoorHeight - 0.12f, 0.02f), Unshaded(ColCyanBright));
        AddBox(_elevatorCabinDoorRight, "Seam", new Vector3(0.01f, ElevatorDoorHeight * 0.5f, -doorHalf * 0.5f + 0.01f), new Vector3(0.02f, ElevatorDoorHeight - 0.12f, 0.02f), Unshaded(ColCyanBright));
        _elevatorCabinDoorLeftBase = _elevatorCabinDoorLeft.Position;
        _elevatorCabinDoorRightBase = _elevatorCabinDoorRight.Position;

        AddBox(car, "CabinTrimBase", new Vector3(0.0f, 0.08f, 0.0f), new Vector3((halfW * 2.0f) - 0.08f, 0.05f, (halfD * 2.0f) - 0.08f), Unshaded(ColCyanBright));
        AddBox(car, "CabinCeilingGlow", new Vector3(0.0f, ElevatorCabinHeight - 0.02f, 0.0f), new Vector3(halfW * 1.2f, 0.03f, halfD * 1.0f), Unshaded(ColWhite));
        AddOmni(car, "CabinLight", new Vector3(0.0f, ElevatorCabinHeight - 0.35f, 0.0f), ColCyanBright.Lerp(ColWhite, 0.6f), 0.95f, 4.6f);

        // Панель выбора палубы на северной стене: корпус, экран, кнопки-индикаторы.
        var console = new Node3D { Name = "CabinPanel", Position = new Vector3(0.0f, 0.0f, -halfD + 0.02f) };
        car.AddChild(console);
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
        AddCarCollider(car, "CabinPanelCollider", new Vector3(0.0f, 1.3f, -halfD + 0.02f), new Vector3(0.76f, 1.0f, 0.12f));

        // Внутренняя вывеска шахты на западной стене.
        AddDoorwaySign(car, "CabinShaftSign", new Vector3(-halfW + 0.10f, 2.30f, 0.0f), 90.0f, "ЛИФТ", ColCyanBright, 1.7f);

        _elevatorLastCarY = startY;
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

        // Порог проёма: закрывает зазор между полом кабины и полом площадки, чтобы
        // из кабины не просматривалась шахта и игрок не «проваливался» на стыке.
        float thresholdMinX = ElevatorCabinCenterX + StationElevatorGeometry.CabinFloorHalfWidth;
        float thresholdWidth = ElevatorShaftMaxX - thresholdMinX;
        if (thresholdWidth > 0.01f)
        {
            var threshold = new Vector3((thresholdMinX + ElevatorShaftMaxX) * 0.5f, -0.03f, ElevatorDoorCenterZ);
            var thresholdSize = new Vector3(thresholdWidth, 0.06f, ElevatorDoorWidth + 0.10f);
            AddBox(root, "DoorThreshold", threshold, thresholdSize, Lit(new Color(0.07f, 0.10f, 0.19f)));
            AddColliderBox(root, "DoorThresholdCollider", threshold, thresholdSize);
        }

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
        float half = ElevatorDoorWidth * 0.5f;
        float doorTop = ElevatorDoorHeight;
        float x = ElevatorShaftMaxX - 0.02f;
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

        // Створки — визуал; проём держит коллайдер-заглушка ниже (не «плывущий» StaticBody).
        AddBox(left, "Panel", new Vector3(0.0f, doorTop * 0.5f, 0.0f), new Vector3(0.09f, doorTop, half), Lit(panel));
        AddBox(right, "Panel", new Vector3(0.0f, doorTop * 0.5f, 0.0f), new Vector3(0.09f, doorTop, half), Lit(panel));
        AddBox(left, "Seam", new Vector3(0.06f, doorTop * 0.5f, half * 0.5f - 0.01f), new Vector3(0.02f, doorTop - 0.12f, 0.02f), Unshaded(seam));
        AddBox(right, "Seam", new Vector3(0.06f, doorTop * 0.5f, -half * 0.5f + 0.01f), new Vector3(0.02f, doorTop - 0.12f, 0.02f), Unshaded(seam));

        var gate = new StaticBody3D
        {
            Name = "DoorGate",
            Position = new Vector3(ElevatorShaftMaxX, floorY + (doorTop * 0.5f), ElevatorDoorCenterZ),
            CollisionLayer = 1u,
            CollisionMask = 0u,
        };
        gate.AddChild(new CollisionShape3D
        {
            Name = "Shape",
            Shape = new BoxShape3D { Size = new Vector3(ElevatorShaftWallThickness, doorTop, ElevatorDoorWidth) },
        });
        root.AddChild(gate);

        _elevatorDoorLeft.Add(left);
        _elevatorDoorRight.Add(right);
        _elevatorDoorLeftBase.Add(left.Position);
        _elevatorDoorRightBase.Add(right.Position);
        _elevatorDoorGates.Add(gate);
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
    /// Покадровое обновление лифта: тик модели, створки, кабина на <see cref="AnimatableBody3D"/>
    /// и аудио/баннер прибытия. Игрок не замораживается: платформа везёт его физикой,
    /// поэтому внутри кабины можно ходить во время движения.
    /// </summary>
    /// <param name="dt">Шаг физики, секунды.</param>
    private void TickElevator(float dt)
    {
        if (_elevatorModel is null)
        {
            return;
        }

        float previousY = (float)_elevatorModel.CarY;
        _elevatorModel.Tick(dt);

        // Створки не должны зажимать игрока: пока он в проёме, они снова открываются,
        // а выбранная палуба сохраняется — поездка продолжится, как только проём освободится.
        if (_elevatorModel.State == ElevatorMotionState.Closing && IsPlayerBlockingElevatorDoor())
        {
            _elevatorModel.ReopenDoors();
        }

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
            else if (state == ElevatorMotionState.Open && _elevatorLastState == ElevatorMotionState.Opening)
            {
                OnElevatorArrived();
            }

            _elevatorLastState = state;
        }

        ApplyElevatorVisuals();

        float deltaY = (float)(_elevatorModel.CarY - previousY);
        if (Mathf.Abs(deltaY) > 0.0001f)
        {
            CarryCompanionsWithCar(deltaY);
        }
    }

    /// <summary>Баннер и заголовок комнаты при остановке кабины на палубе.</summary>
    private void OnElevatorArrived()
    {
        ElevatorDeckStop? stop = _elevatorPlan?.FindDeck(_elevatorModel?.CurrentDeckIndex ?? -1);
        if (stop is null)
        {
            return;
        }

        ShowBanner($"ПАЛУБА {stop.Code} · {stop.ThemeLabel} · ДВЕРИ ОТКРЫТЫ");
        _currentRoomTitle = $"ЛИФТ · ПАЛУБА {stop.Code} · {stop.ThemeLabel}";
    }

    private void ApplyElevatorVisuals()
    {
        if (_elevatorModel is null || _elevatorCar is null)
        {
            return;
        }

        float carY = (float)_elevatorModel.CarY;
        _elevatorCar.Position = new Vector3(ElevatorCabinCenterX, carY, ElevatorCabinCenterZ);
        _elevatorLastCarY = carY;

        float open = (float)_elevatorModel.DoorOpenFraction;
        int currentDeck = _elevatorModel.CurrentDeckIndex;
        bool moving = _elevatorModel.State == ElevatorMotionState.Moving;
        bool blocked = IsPlayerBlockingElevatorDoor();

        // Створки кабины закрыты на ходу: видно не шахту, а дверь.
        float cabinSlide = open * ElevatorDoorTravel;
        if (_elevatorCabinDoorLeft is not null)
        {
            _elevatorCabinDoorLeft.Position = new Vector3(
                _elevatorCabinDoorLeftBase.X,
                _elevatorCabinDoorLeftBase.Y,
                _elevatorCabinDoorLeftBase.Z - cabinSlide);
        }

        if (_elevatorCabinDoorRight is not null)
        {
            _elevatorCabinDoorRight.Position = new Vector3(
                _elevatorCabinDoorRightBase.X,
                _elevatorCabinDoorRightBase.Y,
                _elevatorCabinDoorRightBase.Z + cabinSlide);
        }

        if (_elevatorCabinDoorSeal is not null)
        {
            // Проём перекрыт, пока кабина не стоит на палубе с открытыми дверями; если игрок
            // стоит в проёме, коллайдер не включаем — иначе его вытолкнет из кабины.
            bool sealDisabled = blocked || open >= StationElevatorGeometry.DoorwaySealOpenFraction;
            if (sealDisabled != _elevatorCabinDoorSealDisabled)
            {
                _elevatorCabinDoorSealDisabled = sealDisabled;
                _elevatorCabinDoorSeal.Disabled = sealDisabled;
            }
        }

        for (int i = 0; i < _elevatorDoorLeft.Count; i++)
        {
            bool here = i == currentDeck && !moving;
            float fraction = here ? open : 0.0f;
            Vector3 leftBase = _elevatorDoorLeftBase[i];
            Vector3 rightBase = _elevatorDoorRightBase[i];
            _elevatorDoorLeft[i].Position = new Vector3(leftBase.X, leftBase.Y, leftBase.Z - (fraction * ElevatorDoorTravel));
            _elevatorDoorRight[i].Position = new Vector3(rightBase.X, rightBase.Y, rightBase.Z + (fraction * ElevatorDoorTravel));

            // Проём площадки открыт только когда кабина стоит здесь и створки реально разъехались.
            if (i < _elevatorDoorGates.Count)
            {
                bool passable = here && (fraction > 0.45f || blocked);
                _elevatorDoorGates[i].CollisionLayer = passable ? 0u : 1u;
            }
        }

        for (int i = 0; i < _elevatorDeckLights.Count; i++)
        {
            _elevatorDeckLights[i].Visible = i == currentDeck;
        }
    }

    /// <summary>
    /// Игрок стоит в проёме дверей кабины (между кабиной и площадкой) — створки не закрываем.
    /// </summary>
    private bool IsPlayerBlockingElevatorDoor()
    {
        if (_player is null || _elevatorModel is null)
        {
            return false;
        }

        Vector3 position = _player.Position;
        float doorPlaneX = ElevatorShaftMaxX;
        float halfDoor = (ElevatorDoorWidth * 0.5f) + PlayerRadius;
        float carY = (float)_elevatorModel.CarY;
        return Mathf.Abs(position.Y - carY) <= ElevatorCabinHeight
            && Mathf.Abs(position.Z - ElevatorDoorCenterZ) <= halfDoor
            && position.X >= doorPlaneX - (ElevatorShaftWallThickness + PlayerRadius)
            && position.X <= doorPlaneX + PlayerRadius;
    }

    /// <summary>Спутники, стоящие в кабине, едут вместе с ней (не проваливаются в шахту).</summary>
    /// <param name="deltaY">Смещение пола кабины за шаг, метры.</param>
    private void CarryCompanionsWithCar(float deltaY)
    {
        for (int k = 1; k < MaxCrewCount; k++)
        {
            if (_companions[k] is null)
            {
                continue;
            }

            Vector3 position = _companionPositions[k];
            bool inCabin = Mathf.Abs(position.X - ElevatorCabinCenterX) <= ElevatorCabinHalfWidth
                && Mathf.Abs(position.Z - ElevatorCabinCenterZ) <= ElevatorCabinHalfDepth
                && Mathf.Abs(position.Y - _elevatorLastCarY) <= ElevatorCabinHeight;
            if (inCabin)
            {
                position.Y += deltaY;
                _companionPositions[k] = position;
            }
        }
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
        if (item is null || _elevatorModel is null || _player is null || _elevatorPanelOpen)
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

        if (inside)
        {
            // Панель работает и на ходу: кабина — платформа, игрок остаётся в ней.
            Log.Info("StationHub", $"Лифт: выбран маршрут на палубу {deckIndex} ({_elevatorPlan.FindDeck(deckIndex)?.Code}).");
        }

        ElevatorDeckStop? stop = _elevatorPlan.FindDeck(deckIndex);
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
        _elevatorLastState = ElevatorMotionState.Idle;
        if (_elevatorPanelOpen)
        {
            _elevatorPanelOpen = false;
            _elevatorPanel?.Close();
        }
    }
}