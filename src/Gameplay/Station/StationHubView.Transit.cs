using System;
using System.Collections.Generic;
using DarkSpace.Core.Station.Mega;
using Godot;

namespace DarkSpace.Gameplay.Station;

// Вертикальная связь многоярусного хаба: шахта лифта между палубами, кабина на AnimatableBody3D,
// створки, кнопки вызова и лестница на третью палубу. Всё строится в той же сцене до старта
// прогулки: игрок едет в кабине физикой (платформа везёт CharacterBody3D), поднимается по лестнице
// пешком — без загрузок, шторок и телепортов. LOD/стриминг декора считается по чистым правилам
// MegaHubDeckLod: геометрия и коллизии остаются всегда, прячутся только подписи/лампы/реквизит.
public partial class StationHubView
{
    /// <summary>Внутренний радиус шахты по X, метры (габарит шахты задан планом района).</summary>
    private const float LiftShaftWallThickness = 0.24f;

    /// <summary>Высота створок и проёма кабины, метры.</summary>
    private const float LiftDoorHeight = 2.2f;

    /// <summary>Ширина проёма кабины (вдоль Z), метры.</summary>
    private const float LiftDoorWidth = 1.6f;

    /// <summary>Пауза на площадке перед автоматическим ходом кабины, секунды.</summary>
    private const float LiftBoardingDwellSeconds = 0.55f;

    /// <summary>Период пересчёта LOD декора, секунды.</summary>
    private const float DeckLodIntervalSeconds = 0.25f;

    /// <summary>Префикс идентификаторов кнопок вызова лифта (<c>mega_lift:call:&lt;ярус&gt;</c>).</summary>
    public const string MegaLiftInteractablePrefix = "mega_lift:call:";

    private MegaHubLiftMotion? _megaLift;
    private Node3D? _megaLiftRoot;
    private AnimatableBody3D? _megaLiftCar;
    private readonly List<MegaLiftDoor> _megaLiftDoors = new(2);
    private readonly List<MegaDeckLodItem> _megaLod = new(96);
    private float _megaLiftDwell;
    private float _megaLodTimer;
    private bool _megaLiftRideArmed = true;

    /// <summary>
    /// Кнопка вызова лифта нажата: аргумент — индекс остановки (ярус), к которой едет кабина.
    /// </summary>
    public event Action<int>? MegaLiftActivated;

    /// <summary>Число остановок лифта в хабе (0, если шахта не построена).</summary>
    public int HubLiftStopCount => _megaLift?.Stops.Count ?? 0;

    /// <summary>Текущая высота пола кабины лифта, метры.</summary>
    public float HubLiftPositionY => _megaLift?.PositionY ?? 0.0f;

    /// <summary>Индекс остановки, к которой едет или на которой стоит кабина.</summary>
    public int HubLiftTargetStop => _megaLift?.TargetStop ?? 0;

    /// <summary>Истина, если кабина лифта едет.</summary>
    public bool HubLiftMoving => _megaLift?.IsMoving ?? false;

    /// <summary>Истина, если в сцене построена третья палуба (шахта, лестница, галерея).</summary>
    public bool HasUpperDeck => _megaDistrictPlan is { LevelCount: >= 3 };

    /// <summary>Число декоративных узлов под LOD-стримингом (0, если район не построен).</summary>
    public int HubLodNodeCount => _megaLod.Count;

    /// <summary>
    /// Строит вертикальную связь по плану района: шахту лифта, кабину, створки и кнопки вызова.
    /// Вызывается из <see cref="BuildMegaHubDistrict"/> после секций и комнат (та же сцена).
    /// </summary>
    /// <param name="district">План района с третьей палубой.</param>
    private void BuildMegaHubTransit(MegaHubDistrictPlan district)
    {
        ClearMegaHubTransit();
        if (_megaDistrictRoot == null || district.LevelCount < 3)
        {
            return;
        }

        MegaHubSectionSpec? groundLobby = district.FindSection(MegaHubDistrictBuilder.LiftLobbyGroundSectionId);
        MegaHubSectionSpec? upperLobby = district.FindSection(MegaHubDistrictBuilder.LiftLobbyUpperSectionId);
        if (groundLobby == null || upperLobby == null)
        {
            return;
        }

        _megaLiftRoot = new Node3D { Name = "MegaLiftShaft" };
        _megaDistrictRoot.AddChild(_megaLiftRoot);

        float groundY = groundLobby.FloorY;
        float upperY = upperLobby.FloorY;
        _megaLift = new MegaHubLiftMotion(new[] { groundY, upperY });
        _megaLiftRideArmed = true;

        MegaHubPocketRect shaft = MegaHubDistrictBuilder.LiftShaftRect;
        MegaHubPocketRect lobby = MegaHubDistrictBuilder.LiftLobbyRect;
        BuildLiftShaft(_megaLiftRoot, shaft, upperY + MegaHubDistrictBuilder.CorridorHeightMeters);
        BuildLiftCar(_megaLiftRoot, shaft, groundY);

        // Шахта — зона HUD: пока игрок едет, заголовок не пустой (карта показывает площадки).
        _megaAnnexZones.Add(new RoomZone(
            "mega:route:lift_shaft",
            "ЛИФТ · ШАХТА",
            shaft.MinX,
            shaft.MaxX,
            shaft.MinZ,
            shaft.MaxZ,
            groundY - 0.5f,
            upperY + MegaHubDistrictBuilder.CorridorHeightMeters));

        for (int i = 0; i < 2; i++)
        {
            float floorY = i == 0 ? groundY : upperY;
            MegaHubSectionSpec section = i == 0 ? groundLobby : upperLobby;
            BuildLiftLanding(_megaLiftRoot, shaft, lobby, floorY, section, i);
            RegisterMegaInteractable(new HubInteractable
            {
                Id = MegaLiftInteractablePrefix + i,
                Kind = HubInteractableKind.LiftCall,
                Label = $"Лифт · вызвать кабину на палубу {section.DeckCode}",
                // Кнопка на южной стене площадки: из кабины её уже не достать, чтобы вызов не
                // перебивал поездку (иначе E в кабине увозил бы игрока обратно).
                Position = new Vector3(lobby.CenterX, floorY, lobby.MaxZ - 0.42f),
                Radius = 1.9f,
            });
        }

        BuildDeckLodIndex(district);
    }

    /// <summary>Строит шахту лифта: глухой ствол с двумя проёмами на западной стене и потолком.</summary>
    private void BuildLiftShaft(Node3D root, MegaHubPocketRect shaft, float topY)
    {
        Color wall = new(0.07f, 0.10f, 0.18f);
        Color trim = ColSteel;
        Color accent = ColCyanBright;

        // Ствол: север/юг/восток — глухие стены на всю высоту, запад — с проёмами двух площадок.
        AddSolidBox(root, "LiftShaftNorth", new Vector3(shaft.CenterX, topY * 0.5f, shaft.MinZ), new Vector3(shaft.Width + LiftShaftWallThickness, topY, LiftShaftWallThickness), Lit(wall));
        AddSolidBox(root, "LiftShaftSouth", new Vector3(shaft.CenterX, topY * 0.5f, shaft.MaxZ), new Vector3(shaft.Width + LiftShaftWallThickness, topY, LiftShaftWallThickness), Lit(wall));
        AddSolidBox(root, "LiftShaftEast", new Vector3(shaft.MaxX, topY * 0.5f, shaft.CenterZ), new Vector3(LiftShaftWallThickness, topY, shaft.Depth), Lit(wall));
        AddSolidBox(root, "LiftShaftFloor", new Vector3(shaft.CenterX, -0.2f, shaft.CenterZ), new Vector3(shaft.Width, 0.4f, shaft.Depth), Lit(new Color(0.03f, 0.04f, 0.09f)));
        AddBox(root, "LiftShaftCeiling", new Vector3(shaft.CenterX, topY + 0.12f, shaft.CenterZ), new Vector3(shaft.Width + 0.4f, 0.24f, shaft.Depth + 0.4f), Lit(new Color(0.02f, 0.03f, 0.07f)));
        AddColliderBox(root, "LiftShaftCeilingCollider", new Vector3(shaft.CenterX, topY + 0.12f, shaft.CenterZ), new Vector3(shaft.Width + 0.4f, 0.24f, shaft.Depth + 0.4f));

        // Западная стена x = shaft.MinX: пилоны по краям проёма, перемычки между ярусами и над верхом.
        float doorHalf = LiftDoorWidth * 0.5f;
        float doorMinZ = shaft.CenterZ - doorHalf;
        float doorMaxZ = shaft.CenterZ + doorHalf;
        AddSolidBox(root, "LiftShaftPillarNorth", new Vector3(shaft.MinX, topY * 0.5f, (shaft.MinZ + doorMinZ) * 0.5f), new Vector3(LiftShaftWallThickness, topY, doorMinZ - shaft.MinZ), Lit(wall));
        AddSolidBox(root, "LiftShaftPillarSouth", new Vector3(shaft.MinX, topY * 0.5f, (doorMaxZ + shaft.MaxZ) * 0.5f), new Vector3(LiftShaftWallThickness, topY, shaft.MaxZ - doorMaxZ), Lit(wall));
        float bandBottom = LiftDoorHeight;
        float bandTop = MegaHubDistrictBuilder.LevelHeightMeters;
        AddSolidBox(root, "LiftShaftBandMid", new Vector3(shaft.MinX, (bandBottom + bandTop) * 0.5f, shaft.CenterZ), new Vector3(LiftShaftWallThickness, bandTop - bandBottom, LiftDoorWidth), Lit(wall));
        float topBand = topY - (bandTop + LiftDoorHeight);
        if (topBand > 0.05f)
        {
            AddSolidBox(root, "LiftShaftBandTop", new Vector3(shaft.MinX, bandTop + LiftDoorHeight + (topBand * 0.5f), shaft.CenterZ), new Vector3(LiftShaftWallThickness, topBand, LiftDoorWidth), Lit(wall));
        }

        AddBox(root, "LiftShaftTrim", new Vector3(shaft.MinX, topY - 0.05f, shaft.CenterZ), new Vector3(LiftShaftWallThickness + 0.08f, 0.10f, LiftDoorWidth + 0.30f), Unshaded(accent));
        AddOmni(root, "LiftShaftLight", new Vector3(shaft.CenterX, topY - 0.5f, shaft.CenterZ), accent.Lerp(ColWhite, 0.5f), 0.9f, 5.0f);
        AddBox(root, "LiftShaftLamp", new Vector3(shaft.CenterX, topY - 0.16f, shaft.CenterZ), new Vector3(0.44f, 0.05f, 0.44f), Unshaded(accent));

        // Направляющие кабины — визуальная опора ствола.
        AddBox(root, "LiftRailA", new Vector3(shaft.MinX - 0.14f, topY * 0.5f, doorMinZ - 0.12f), new Vector3(0.06f, topY, 0.06f), Lit(trim));
        AddBox(root, "LiftRailB", new Vector3(shaft.MinX - 0.14f, topY * 0.5f, doorMaxZ + 0.12f), new Vector3(0.06f, topY, 0.06f), Lit(trim));
    }

    /// <summary>Строит кабину лифта на <see cref="AnimatableBody3D"/>: она везёт игрока физикой.</summary>
    private void BuildLiftCar(Node3D root, MegaHubPocketRect shaft, float startY)
    {
        var car = new AnimatableBody3D
        {
            Name = "MegaLiftCar",
            Position = new Vector3(shaft.CenterX - 0.05f, startY, shaft.CenterZ),
            SyncToPhysics = true,
            CollisionLayer = 1u,
            CollisionMask = 0u,
        };
        root.AddChild(car);
        _megaLiftCar = car;

        Color deck = new(0.11f, 0.15f, 0.25f);
        Color frame = ColSteel;
        Color accent = ColCyanBright;

        // Пол кабины: верхняя грань ровно на высоте площадки (Position.Y кабины).
        AddBox(car, "LiftCarFloor", new Vector3(0.0f, -0.1f, 0.0f), new Vector3(2.3f, 0.2f, 2.4f), Lit(deck, 0.05f));
        AddCarCollider(car, "LiftCarFloorShape", new Vector3(0.0f, -0.1f, 0.0f), new Vector3(2.3f, 0.2f, 2.4f));

        // Поручни по трём сторонам: вход остаётся открытым с запада.
        const float railHeight = 1.05f;
        AddBox(car, "LiftCarRailEast", new Vector3(1.1f, railHeight * 0.5f, 0.0f), new Vector3(0.08f, railHeight, 2.4f), Lit(frame));
        AddCarCollider(car, "LiftCarRailEastShape", new Vector3(1.1f, railHeight * 0.5f, 0.0f), new Vector3(0.12f, railHeight, 2.4f));
        AddBox(car, "LiftCarRailNorth", new Vector3(0.0f, railHeight * 0.5f, -1.16f), new Vector3(2.3f, railHeight, 0.08f), Lit(frame));
        AddCarCollider(car, "LiftCarRailNorthShape", new Vector3(0.0f, railHeight * 0.5f, -1.16f), new Vector3(2.3f, railHeight, 0.12f));
        AddBox(car, "LiftCarRailSouth", new Vector3(0.0f, railHeight * 0.5f, 1.16f), new Vector3(2.3f, railHeight, 0.08f), Lit(frame));
        AddCarCollider(car, "LiftCarRailSouthShape", new Vector3(0.0f, railHeight * 0.5f, 1.16f), new Vector3(2.3f, railHeight, 0.12f));

        AddBox(car, "LiftCarHandRail", new Vector3(1.02f, 0.98f, 0.0f), new Vector3(0.05f, 0.05f, 2.2f), Unshaded(accent));
        AddBox(car, "LiftCarCeiling", new Vector3(0.0f, 2.5f, 0.0f), new Vector3(2.3f, 0.12f, 2.4f), Lit(new Color(0.03f, 0.05f, 0.10f)));
        AddCarCollider(car, "LiftCarCeilingShape", new Vector3(0.0f, 2.5f, 0.0f), new Vector3(2.3f, 0.12f, 2.4f));
        AddBox(car, "LiftCarCeilingLamp", new Vector3(0.0f, 2.42f, 0.0f), new Vector3(1.1f, 0.04f, 0.24f), Unshaded(accent));
        AddOmni(car, "LiftCarLight", new Vector3(0.0f, 2.2f, 0.0f), accent.Lerp(ColWhite, 0.55f), 1.1f, 4.6f);
        AddBox(car, "LiftCarPanel", new Vector3(1.02f, 1.32f, -0.72f), new Vector3(0.06f, 0.42f, 0.30f), Lit(ColSteelDark));
        AddBox(car, "LiftCarPanelGlow", new Vector3(0.98f, 1.40f, -0.72f), new Vector3(0.02f, 0.10f, 0.18f), Unshaded(accent));
        AddLabel(car, "LiftCarLabel", new Vector3(0.94f, 1.12f, -0.72f), "ЛИФТ", 22, 0.0030f, accent, HorizontalAlignment.Center, 0.0f, new Vector3(0.0f, -90.0f, 0.0f));
    }

    /// <summary>Строит площадку лифта: раму проёма, створки, вывеску и коллайдер закрытых створок.</summary>
    private void BuildLiftLanding(
        Node3D root,
        MegaHubPocketRect shaft,
        MegaHubPocketRect lobby,
        float floorY,
        MegaHubSectionSpec section,
        int stopIndex)
    {
        Color accent = stopIndex > 0 ? ColCyanBright : ColAmber;
        var landing = new Node3D
        {
            Name = $"MegaLiftLanding{stopIndex}",
            Position = new Vector3(0.0f, floorY, 0.0f),
        };
        root.AddChild(landing);

        float doorHalf = LiftDoorWidth * 0.5f;
        float doorMinZ = shaft.CenterZ - doorHalf;
        float doorMaxZ = shaft.CenterZ + doorHalf;
        float frameX = shaft.MinX;
        AddBox(landing, "LiftFramePostA", new Vector3(frameX, LiftDoorHeight * 0.5f, doorMinZ - 0.06f), new Vector3(0.42f, LiftDoorHeight, 0.12f), Lit(ColSteel));
        AddBox(landing, "LiftFramePostB", new Vector3(frameX, LiftDoorHeight * 0.5f, doorMaxZ + 0.06f), new Vector3(0.42f, LiftDoorHeight, 0.12f), Lit(ColSteel));
        AddBox(landing, "LiftFrameHeader", new Vector3(frameX, LiftDoorHeight + 0.07f, shaft.CenterZ), new Vector3(0.42f, 0.14f, LiftDoorWidth + 0.24f), Lit(ColSteelDark));
        AddBox(landing, "LiftFrameGlow", new Vector3(frameX, LiftDoorHeight - 0.03f, shaft.CenterZ), new Vector3(0.44f, 0.035f, LiftDoorWidth), Unshaded(accent));
        AddFloorStrip(landing, lobby.MaxX - 0.5f, frameX, doorMinZ, doorMaxZ, accent, 0.014f);
        AddDoorwaySign(landing, "LiftSign", new Vector3(frameX - 0.22f, 2.62f, shaft.CenterZ), 90.0f, $"ЛИФТ · {section.DeckCode}", accent, 1.9f);

        // Створки: две панели, которые разъезжаются, когда кабина стоит на этой площадке.
        var leftPanel = new Node3D { Name = "LiftDoorLeft", Position = new Vector3(frameX + 0.02f, 0.0f, doorMinZ + 0.0f) };
        var rightPanel = new Node3D { Name = "LiftDoorRight", Position = new Vector3(frameX + 0.02f, 0.0f, doorMaxZ - (doorHalf * 0.5f) * 2.0f) };
        landing.AddChild(leftPanel);
        landing.AddChild(rightPanel);
        float panelWidth = doorHalf - 0.02f;
        AddBox(leftPanel, "Panel", new Vector3(0.0f, LiftDoorHeight * 0.5f, panelWidth * 0.5f), new Vector3(0.12f, LiftDoorHeight, panelWidth), Lit(new Color(0.10f, 0.14f, 0.24f)));
        AddBox(leftPanel, "PanelGlow", new Vector3(-0.07f, 1.05f, panelWidth * 0.5f), new Vector3(0.02f, 0.05f, panelWidth * 0.6f), Unshaded(accent));
        AddBox(rightPanel, "Panel", new Vector3(0.0f, LiftDoorHeight * 0.5f, panelWidth * 0.5f), new Vector3(0.12f, LiftDoorHeight, panelWidth), Lit(new Color(0.10f, 0.14f, 0.24f)));
        AddBox(rightPanel, "PanelGlow", new Vector3(-0.07f, 1.05f, panelWidth * 0.5f), new Vector3(0.02f, 0.05f, panelWidth * 0.6f), Unshaded(accent));

        // Коллайдер закрытых створок: пока кабины нет на площадке, в шахту не войти.
        var gate = new StaticBody3D
        {
            Name = "LiftGate",
            Position = new Vector3(frameX, LiftDoorHeight * 0.5f, shaft.CenterZ),
            CollisionLayer = 1u,
            CollisionMask = 0u,
        };
        landing.AddChild(gate);
        gate.AddChild(new CollisionShape3D
        {
            Name = "Shape",
            Shape = new BoxShape3D { Size = new Vector3(0.18f, LiftDoorHeight, LiftDoorWidth) },
        });

        AddBox(landing, "LiftCallButton", new Vector3(lobby.CenterX, 1.24f, lobby.MaxZ - 0.30f), new Vector3(0.22f, 0.22f, 0.10f), Lit(ColSteelDark));
        AddBox(landing, "LiftCallGlow", new Vector3(lobby.CenterX, 1.28f, lobby.MaxZ - 0.24f), new Vector3(0.10f, 0.10f, 0.02f), Unshaded(accent));
        AddOmni(landing, "LiftLandingGlow", new Vector3(lobby.CenterX, 2.4f, lobby.CenterZ), accent.Lerp(ColWhite, 0.4f), 0.8f, 4.4f);

        _megaLiftDoors.Add(new MegaLiftDoor(leftPanel, rightPanel, gate, stopIndex, doorHalf - 0.02f));
    }

    /// <summary>
    /// Продвигает лифт и LOD на кадре физики: кабина едет по модели <see cref="MegaHubLiftMotion"/>,
    /// створки открываются только на её остановке, игрок в кабине автоматически едет на другой ярус.
    /// </summary>
    /// <param name="delta">Шаг времени, секунды.</param>
    private void AdvanceHubTransit(float delta)
    {
        if (delta <= 0.0f)
        {
            return;
        }

        if (_megaLift != null && _megaLiftCar != null && IsPlaying)
        {
            _megaLift.Advance(delta);
            Vector3 carPosition = _megaLiftCar.Position;
            carPosition.Y = _megaLift.PositionY;
            _megaLiftCar.Position = carPosition;

            bool carMoving = _megaLift.IsMoving;
            for (int i = 0; i < _megaLiftDoors.Count; i++)
            {
                MegaLiftDoor door = _megaLiftDoors[i];
                bool docked = _megaLift.IsDockedAt(door.StopIndex);
                // Створки разъезжаются на 0.62 м: панели уходят в карманы пилонов, проём свободен.
                float openTarget = docked ? 1.0f : 0.0f;
                door.Open = Mathf.MoveToward(door.Open, openTarget, delta * 3.2f);
                float slide = door.Open * door.PanelWidth;
                door.LeftPanel.Position = new Vector3(door.LeftPanel.Position.X, 0.0f, door.LeftBaseZ - slide);
                door.RightPanel.Position = new Vector3(door.RightPanel.Position.X, 0.0f, door.RightBaseZ + slide);
                // Проход открыт только когда кабина стоит на месте и створки реально разъехались.
                door.Gate.CollisionLayer = !carMoving && door.Open > 0.45f ? 0u : 1u;
            }

            TryBoardLift(delta);
        }

        _megaLodTimer += delta;
        if (_megaLodTimer >= DeckLodIntervalSeconds)
        {
            _megaLodTimer = 0.0f;
            UpdateDeckLod();
        }
    }

    /// <summary>
    /// Автоматический ход кабины: постояв в кабине <see cref="LiftBoardingDwellSeconds"/>, игрок едет
    /// на другую палубу. Решение детерминировано высотой кабины, а не случайностью.
    /// </summary>
    private void TryBoardLift(float delta)
    {
        if (_megaLift == null || _player == null || _megaLift.IsMoving)
        {
            _megaLiftDwell = 0.0f;
            return;
        }

        MegaHubPocketRect shaft = MegaHubDistrictBuilder.LiftShaftRect;
        Vector3 position = _player.Position;
        bool inShaft = position.X > shaft.MinX && position.X < shaft.MaxX
            && position.Z > shaft.MinZ && position.Z < shaft.MaxZ;
        bool onFloor = Mathf.Abs(position.Y - _megaLift.PositionY) < 0.35f;
        if (!inShaft || !onFloor)
        {
            // Игрок вышел из кабины: следующий вход снова запускает ход на другой ярус.
            _megaLiftDwell = 0.0f;
            _megaLiftRideArmed = true;
            return;
        }

        if (!_megaLiftRideArmed)
        {
            // Уже приехали: кабина не гоняет игрока туда-обратно, пока он не выйдет и не войдёт снова.
            return;
        }

        _megaLiftDwell += delta;
        if (_megaLiftDwell < LiftBoardingDwellSeconds)
        {
            return;
        }

        _megaLiftDwell = 0.0f;
        _megaLiftRideArmed = false;
        int next = _megaLift.TargetStop == 0 ? 1 : 0;
        _megaLift.CallTo(next);
        ShowBanner($"ЛИФТ · ХОД НА ЯРУС {next + 1}");
    }

    /// <summary>Кнопка вызова лифта: кабина едет к площадке игрока.</summary>
    /// <param name="item">Активированная точка.</param>
    private void OnLiftCallActivated(HubInteractable item)
    {
        if (_megaLift == null || !item.Id.StartsWith(MegaLiftInteractablePrefix, StringComparison.Ordinal))
        {
            return;
        }

        if (!int.TryParse(item.Id.AsSpan(MegaLiftInteractablePrefix.Length), out int stop))
        {
            return;
        }

        if (stop < 0 || stop >= _megaLift.Stops.Count)
        {
            return;
        }

        _megaLift.CallTo(stop);
        MegaLiftActivated?.Invoke(stop);
        ShowBanner($"ЛИФТ · ВЫЗОВ НА ЯРУС {stop + 1}");
    }

    /// <summary>Собирает индекс декора для LOD: подписи, лампы и мелкий реквизит по зонам района.</summary>
    private void BuildDeckLodIndex(MegaHubDistrictPlan district)
    {
        _megaLod.Clear();
        if (_megaDistrictRoot == null)
        {
            return;
        }

        foreach (Node child in _megaDistrictRoot.GetChildren())
        {
            string name = child.Name.ToString();
            if (name.StartsWith("MegaRoute_", StringComparison.Ordinal))
            {
                MegaHubSectionSpec? section = district.FindSection(name.Substring("MegaRoute_".Length));
                if (section != null)
                {
                    CollectLodNodes(child, section.Rect.CenterX, section.Rect.CenterZ, section.Level);
                }
            }
            else if (name.StartsWith("MegaDistrictRoom_", StringComparison.Ordinal))
            {
                string siteId = name.Substring("MegaDistrictRoom_".Length);
                MegaHubDistrictRoom? room = FindDistrictRoom(district, siteId);
                if (room != null)
                {
                    CollectLodNodes(child, room.Rect.CenterX, room.Rect.CenterZ, room.Level);
                }
            }
            else if (name.StartsWith("MegaWayfinding_", StringComparison.Ordinal))
            {
                MegaHubWayfindingSign? sign = FindWayfindingSign(district, name.Substring("MegaWayfinding_".Length));
                if (sign != null)
                {
                    CollectLodNodes(child, sign.X, sign.Z, sign.Level);
                }
            }
        }
    }

    private static MegaHubDistrictRoom? FindDistrictRoom(MegaHubDistrictPlan district, string siteId)
    {
        for (int i = 0; i < district.Rooms.Count; i++)
        {
            if (string.Equals(district.Rooms[i].SiteId, siteId, StringComparison.Ordinal))
            {
                return district.Rooms[i];
            }
        }

        return null;
    }

    private static MegaHubWayfindingSign? FindWayfindingSign(MegaHubDistrictPlan district, string signId)
    {
        for (int i = 0; i < district.Signs.Count; i++)
        {
            if (string.Equals(district.Signs[i].SignId, signId, StringComparison.Ordinal))
            {
                return district.Signs[i];
            }
        }

        return null;
    }

    private void CollectLodNodes(Node node, float x, float z, int level)
    {
        foreach (Node child in node.GetChildren())
        {
            bool isDecor = child is Label3D or OmniLight3D;
            if (!isDecor && child is MeshInstance3D mesh && mesh.Name.ToString().Contains("Lamp", StringComparison.Ordinal))
            {
                isDecor = true;
            }

            if (isDecor && child is Node3D decorNode)
            {
                _megaLod.Add(new MegaDeckLodItem(decorNode, x, z, level, child is Label3D ? MegaDeckLodKind.Label : MegaDeckLodKind.Lamp));
            }

            CollectLodNodes(child, x, z, level);
        }
    }

    /// <summary>Переключает видимость декора по правилам <see cref="MegaHubDeckLod"/>.</summary>
    private void UpdateDeckLod()
    {
        if (_megaLod.Count == 0 || _player == null)
        {
            return;
        }

        Vector3 player = _player.Position;
        int playerLevel = Mathf.Clamp(Mathf.RoundToInt(player.Y / MegaHubDistrictBuilder.LevelHeightMeters), 0, 2);
        for (int i = 0; i < _megaLod.Count; i++)
        {
            MegaDeckLodItem item = _megaLod[i];
            MegaHubLodState state = MegaHubDeckLod.Evaluate(
                item.X,
                item.Z,
                item.Level,
                player.X,
                player.Z,
                playerLevel);
            item.Node.Visible = item.Kind == MegaDeckLodKind.Label ? state.ShowLabels : state.ShowLamps;
        }
    }

    /// <summary>Удаляет шахту, кабину и створки лифта вместе с индексом LOD.</summary>
    private void ClearMegaHubTransit()
    {
        _megaLod.Clear();
        _megaLiftDoors.Clear();
        _megaLift = null;
        _megaLiftCar = null;
        _megaLiftDwell = 0.0f;
        _megaLiftRideArmed = true;
        _megaLodTimer = 0.0f;
        if (_megaLiftRoot != null && _megaDistrictRoot != null)
        {
            _megaDistrictRoot.RemoveChild(_megaLiftRoot);
            _megaLiftRoot.QueueFree();
        }

        _megaLiftRoot = null;
    }

    private static void AddCarCollider(Node3D parent, string name, Vector3 position, Vector3 size)
    {
        // Кабина — AnimatableBody3D: коллайдеры добавляются как дочерние формы той же платформы,
        // поэтому игрок едет вместе с кабиной (SyncToPhysics), а не проваливается сквозь неё.
        parent.AddChild(new CollisionShape3D
        {
            Name = name,
            Position = position,
            Shape = new BoxShape3D { Size = size },
        });
    }

    /// <summary>Створки и коллайдер одной площадки лифта.</summary>
    private sealed class MegaLiftDoor
    {
        public MegaLiftDoor(Node3D leftPanel, Node3D rightPanel, StaticBody3D gate, int stopIndex, float panelWidth)
        {
            LeftPanel = leftPanel;
            RightPanel = rightPanel;
            Gate = gate;
            StopIndex = stopIndex;
            PanelWidth = panelWidth;
            LeftBaseZ = leftPanel.Position.Z;
            RightBaseZ = rightPanel.Position.Z;
        }

        /// <summary>Левая створка (сдвигается к северу).</summary>
        public Node3D LeftPanel { get; }

        /// <summary>Правая створка (сдвигается к югу).</summary>
        public Node3D RightPanel { get; }

        /// <summary>Коллайдер закрытых створок: пока кабины нет, проём перекрыт.</summary>
        public StaticBody3D Gate { get; }

        /// <summary>Индекс остановки, к которой относится площадка.</summary>
        public int StopIndex { get; }

        /// <summary>Ширина одной створки, метры.</summary>
        public float PanelWidth { get; }

        /// <summary>Базовое положение левой створки по Z.</summary>
        public float LeftBaseZ { get; }

        /// <summary>Базовое положение правой створки по Z.</summary>
        public float RightBaseZ { get; }

        /// <summary>Раскрытие створок 0..1.</summary>
        public float Open { get; set; }
    }

    private enum MegaDeckLodKind
    {
        Label = 0,
        Lamp = 1,
    }

    private readonly record struct MegaDeckLodItem(Node3D Node, float X, float Z, int Level, MegaDeckLodKind Kind);
}