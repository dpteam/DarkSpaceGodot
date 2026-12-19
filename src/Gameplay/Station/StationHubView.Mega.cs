using System;
using System.Collections.Generic;
using DarkSpace.Core.Station.Mega;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils.Logging;
using Godot;

namespace DarkSpace.Gameplay.Station;

// Процедурные отсеки мега-палубы: детерминированные ниши вокруг коридоров хаба, открытые проёмы,
// вывески, низкополигональный декор, генеральный справочник отсеков и якоря бесшовного мира.
// Геометрия строится в той же сцене до старта прогулки — без отдельных сцен, загрузок и телепортов.
public partial class StationHubView
{
    /// <summary>Верх проёма отсека (ниже труб коридора; игрок проходит и прыгает без зацепа).</summary>
    private const float MegaHubDoorTop = MegaHubLayoutBuilder.DoorHeightMeters;

    /// <summary>Высота потолка процедурного отсека, метры.</summary>
    private const float MegaPocketHeight = 3.0f;

    /// <summary>Толщина legacy-стены коридора, к которой пристраивается отсек, метры.</summary>
    private const float MegaCorridorWallThickness = 0.30f;

    /// <summary>Отступ вывески и внутренней таблички от плоскости стены (стена 0.30 м делится пополам), метры.</summary>
    private const float MegaDoorSignInset = 0.22f;

    /// <summary>Кегль внутренней вывески отсека (как у остальных табличек мега-хаба).</summary>
    private const int MegaRoomSignFontSize = 30;

    /// <summary>Размер пикселя вывески отсека, метры (соответствует <c>PixelSize</c> у табличек хаба).</summary>
    private const float MegaRoomSignPixelSize = 0.0034f;

    /// <summary>Идентификатор терминала-справочника отсеков в зале.</summary>
    public const string MegaDirectoryInteractableId = "mega_directory";

    /// <summary>Префикс идентификаторов терминалов отсеков (<c>mega_room:&lt;code&gt;</c>).</summary>
    public const string MegaPocketInteractablePrefix = "mega_room:";

    /// <summary>Префикс идентификаторов справочников процедурного района.</summary>
    public const string MegaDistrictDirectoryPrefix = "mega_directory_route:";

    private MegaStationPlan? _megaAnnexPlan;
    private MegaStationHubPlan? _megaAnnexHubPlan;
    private MegaStationSeamlessBinding? _megaAnnexBinding;
    private MegaHubLayout? _megaAnnexLayout;
    private Node3D? _megaAnnexRoot;
    private HubAsBuiltScheme? _hubScheme;
    private readonly List<RoomZone> _megaAnnexZones = new();
    private readonly List<HubInteractable> _megaAnnexInteractables = new();

    /// <summary>План процедурных отсеков вокруг хаба (или <see langword="null"/> до первого запуска).</summary>
    public MegaHubLayout? HubAnnexLayout => _megaAnnexLayout;

    /// <summary>
    /// Схема хаба «как построено»: реальные зоны (зал, коридоры, комнаты, отсеки, район, галерея),
    /// их проёмы, маршрут и «вы здесь» по фактической геометрии сцены (или <see langword="null"/>).
    /// </summary>
    /// <remarks>
    /// Схема строится из тех же планов, по которым возводится геометрия, и живёт в той же сцене:
    /// карта станции показывает реальные проходы, а не абстрактную сетку палуб.
    /// </remarks>
    public HubAsBuiltScheme? HubScheme => _hubScheme;

    /// <summary>Бесшовная привязка якорей, на которой построены отсеки (или <see langword="null"/>).</summary>
    public MegaStationSeamlessBinding? HubAnnexBinding => _megaAnnexBinding;

    /// <summary>План привязки комнат мега-плана к зонам хаба (или <see langword="null"/>).</summary>
    public MegaStationHubPlan? HubAnnexHubPlan => _megaAnnexHubPlan;

    /// <summary>Исходный мега-план, по которому построены отсеки (или <see langword="null"/>).</summary>
    public MegaStationPlan? HubAnnexSourcePlan => _megaAnnexPlan;

    /// <summary>Число построенных процедурных отсеков (0, если мега-план не построен).</summary>
    public int HubAnnexPocketCount => _megaAnnexLayout?.PocketCount ?? 0;

    /// <summary>Терминал мега-палубы активирован (id терминала отсека или <see cref="MegaDirectoryInteractableId"/>).</summary>
    public event Action<string>? MegaTerminalActivated;

    /// <summary>
    /// Строит процедурные отсеки вокруг коридоров хаба по готовому мега-плану и продолжает их
    /// процедурным районом (кольцо коридоров, комнаты второго десятка, верхняя галерея).
    /// Вызывается из <c>Begin</c> до первого кадра прогулки; повторный вызов пересобирает отсеки.
    /// </summary>
    /// <param name="plan">Мега-план текущей станции.</param>
    private void BuildMegaHubAnnexes(MegaStationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ClearMegaHubAnnexes();

        MegaStationHubPlan hubPlan = MegaStationHubAdapter.Build(plan);
        MegaStationSeamlessBinding binding = MegaStationSeamlessBinding.Create(plan);
        var options = new MegaHubLayoutOptions(MegaHubLayoutBuilder.MaxPocketCount)
        {
            LowSpec = PlatformProfile.LowSpec,
        };
        MegaHubLayout layout = MegaHubLayoutBuilder.Build(plan, hubPlan, binding, options);
        if (_world == null)
        {
            return;
        }

        _megaAnnexPlan = plan;
        _megaAnnexHubPlan = hubPlan;
        _megaAnnexBinding = binding;
        _megaAnnexLayout = layout;
        _megaAnnexRoot = new Node3D { Name = "MegaAnnexes" };
        _world.AddChild(_megaAnnexRoot);
        BuildMegaDirectoryTerminal(layout);
        for (int i = 0; i < layout.Pockets.Count; i++)
        {
            BuildMegaPocket(layout.Pockets[i]);
        }

        Log.Info("StationHub", $"Мега-палуба: построено отсеков {layout.PocketCount} (дверей {layout.DoorCount}).");

        // Район вокруг хаба строится в той же сцене: кольцевые коридоры, комнаты и пандус на второй ярус.
        // Сбой района не должен уносить уже построенные отсеки у коридоров, поэтому у него свой перехват.
        try
        {
            BuildMegaHubDistrict(plan, hubPlan, binding, layout);
        }
        catch (Exception districtEx)
        {
            ClearMegaHubDistrict();
            Log.Warning("StationHub", $"Не удалось построить район мега-хаба: {districtEx.Message}");
        }

        // Лифт: шахта с кабиной и площадками на всех палубах мега-плана. Пристраивается к
        // лифтовому холлу района в той же сцене — без сцен, загрузок и телепортов.
        try
        {
            if (_megaDistrictPlan?.FindSection(MegaHubDistrictBuilder.ElevatorLobbySectionId) != null)
            {
                BuildElevator(plan, binding);
            }
        }
        catch (Exception elevatorEx)
        {
            ClearElevator();
            Log.Warning("StationHub", $"Не удалось построить лифт станции: {elevatorEx.Message}");
        }

        // Схема «как построено»: зоны и проёмы фактической геометрии этой же сцены. По ней карта
        // станции рисует реальные коридоры/двери и строит маршрут, а тесты проверяют связность.
        _hubScheme = HubAsBuiltSchemeBuilder.Build(plan, layout, _megaDistrictPlan);

        // Маяк ведения строится заранее в той же сцене (скрыт до выбора цели): без подгрузок
        // в момент нажатия «вести» и без отдельной сцены/оверлея.
        EnsureNavigationBeacon();
        Log.Info(
            "StationHub",
            $"Схема хаба: зон {_hubScheme.Areas.Count}, проёмов {_hubScheme.Passages.Count}, "
            + $"комнат {_hubScheme.RoomCount}, связана из зала: {_hubScheme.IsConnectedFrom(_hubScheme.EntryAreaId)}.");
    }

    /// <summary>Удаляет отсеки прошлого запуска, их зоны, терминалы и интерактивные точки.</summary>
    private void ClearMegaHubAnnexes()
    {
        // Станция пересобирается: ведение к зоне прошлой геометрии больше не имеет смысла.
        ClearNavigationTarget();
        for (int i = 0; i < _megaAnnexInteractables.Count; i++)
        {
            _interactables.Remove(_megaAnnexInteractables[i]);
        }

        _megaAnnexInteractables.Clear();
        _megaAnnexZones.Clear();
        ClearElevator();
        ClearMegaHubDistrict();
        if (_megaAnnexRoot != null && _world != null)
        {
            _world.RemoveChild(_megaAnnexRoot);
            _megaAnnexRoot.QueueFree();
        }

        _megaAnnexRoot = null;
        _megaAnnexLayout = null;
        _megaAnnexHubPlan = null;
        _megaAnnexBinding = null;
        _megaAnnexPlan = null;
        _hubScheme = null;
    }

    private void BuildMegaPocket(MegaHubPocketSpec pocket)
    {
        if (_megaAnnexRoot == null)
        {
            return;
        }

        var room = new MegaAnnexRoom(
            $"mega:{pocket.Code}",
            $"ОТСЕК {pocket.Code} · {Shorten(pocket.SignText, 30)}",
            $"MegaPocket_{pocket.Code}",
            pocket.Rect,
            pocket.SharedSide,
            MegaCorridorWallThickness * 0.5f,
            pocket.DoorCenter,
            pocket.DoorWidth,
            pocket.DoorHeight,
            0.0f,
            MegaPocketHeight,
            pocket.Code,
            pocket.SignText,
            MegaPocketLabelLine(pocket),
            pocket.LightColor,
            pocket.LightLevelPercent,
            pocket.IsSecret,
            pocket.SeedSalt);
        BuildMegaAnnexRoom(_megaAnnexRoot, room);
        _megaAnnexZones.Add(new RoomZone(
            room.ZoneId,
            room.ZoneTitle,
            room.Rect.MinX,
            room.Rect.MaxX,
            room.Rect.MinZ,
            room.Rect.MaxZ));

        RegisterMegaInteractable(new HubInteractable
        {
            Id = MegaPocketInteractablePrefix + pocket.Code,
            Kind = HubInteractableKind.MegaTerminal,
            Label = $"Терминал отсека {pocket.Code} · {Shorten(pocket.SignText, 22)}",
            Position = MegaConsoleInteractPoint(room),
            Radius = 1.9f,
        });
    }

    /// <summary>
    /// Строит оболочку комнаты мега-хаба: пол, потолок, стены, раму проёма с вывеской, свет, декор,
    /// консоль и внутреннюю табличку. Одна и та же оболочка используется отсеками у коридоров и
    /// комнатами процедурного района (в том числе на верхнем ярусе).
    /// </summary>
    /// <param name="parent">Родительский узел мега-палубы или района.</param>
    /// <param name="room">Параметры комнаты.</param>
    private void BuildMegaAnnexRoom(Node3D parent, MegaAnnexRoom room)
    {
        var root = new Node3D { Name = room.NodeName, Position = new Vector3(0.0f, room.FloorY, 0.0f) };
        parent.AddChild(root);

        MegaHubPocketRect rect = room.Rect;
        Color light = ToHubColor(room.LightColor);
        Color wall = light.Lerp(new Color(0.045f, 0.065f, 0.13f), 0.82f);
        Color trim = light.Lerp(ColSteelLight, 0.55f);
        Color accent = room.IsSecret ? ColRed : light;
        Color tileA = light.Lerp(new Color(0.06f, 0.09f, 0.17f), 0.78f);
        Color tileB = light.Lerp(new Color(0.075f, 0.11f, 0.20f), 0.72f);
        Color ceiling = light.Lerp(new Color(0.02f, 0.03f, 0.07f), 0.88f);
        bool beamsAlongZ = rect.Width > rect.Depth;

        BuildRoomFloorAndCeiling(
            root,
            rect.MinX,
            rect.MaxX,
            rect.MinZ,
            rect.MaxZ,
            room.Height,
            tileA,
            tileB,
            accent,
            room.SeedSalt,
            ceiling,
            wall.Lerp(ColSteelDark, 0.4f),
            beamsAlongZ);
        AddColliderBox(
            root,
            "MegaPocketFloorCollider",
            new Vector3(rect.CenterX, -0.25f, rect.CenterZ),
            new Vector3(rect.Width + 0.6f, 0.5f, rect.Depth + 0.6f));

        BuildMegaPocketWalls(root, room, wall, trim, accent);
        BuildMegaDoorFrame(root, room, light, wall);
        AddMegaDoorThreshold(root, room, light);
        BuildMegaPocketLighting(root, room, light);
        BuildMegaPocketProps(root, room, light);
        BuildMegaPocketConsole(root, room, light);

        float titleWidth = Mathf.Max(1.4f, (room.SharedSide is MegaHubPocketSide.North or MegaHubPocketSide.South
            ? rect.Width
            : rect.Depth) - 0.45f);
        AddMegaRoomLabel(root, room, light, titleWidth);
    }

    private void BuildMegaPocketWalls(Node3D root, MegaAnnexRoom room, Color wall, Color trim, Color accent)
    {
        MegaHubPocketRect rect = room.Rect;
        if (room.SharedSide != MegaHubPocketSide.North)
        {
            BuildWallX(root, "MegaWallNorth", rect.MinZ, rect.MinX, rect.MaxX, room.Height, wall, trim, accent);
        }

        if (room.SharedSide != MegaHubPocketSide.South)
        {
            BuildWallX(root, "MegaWallSouth", rect.MaxZ, rect.MinX, rect.MaxX, room.Height, wall, trim, accent);
        }

        if (room.SharedSide != MegaHubPocketSide.West)
        {
            BuildWallZ(root, "MegaWallWest", rect.MinX, rect.MinZ, rect.MaxZ, room.Height, wall, trim, accent);
        }

        if (room.SharedSide != MegaHubPocketSide.East)
        {
            BuildWallZ(root, "MegaWallEast", rect.MaxX, rect.MinZ, rect.MaxZ, room.Height, wall, trim, accent);
        }
    }

    private void BuildMegaDoorFrame(Node3D root, MegaAnnexRoom room, Color light, Color wall)
    {
        MegaHubPocketRect rect = room.Rect;
        float halfWidth = room.DoorWidth * 0.5f;
        float doorMin = room.DoorCenter - halfWidth;
        float doorMax = room.DoorCenter + halfWidth;
        float frameHeight = room.DoorHeight;
        bool horizontal = room.SharedSide is MegaHubPocketSide.North or MegaHubPocketSide.South;

        if (horizontal)
        {
            // У отсека у legacy-коридора общая стена сдвинута на пол-толщины наружу от отсека;
            // у комнаты района общая стена — это сама граница коридора (сдвиг 0).
            float wallZ = room.SharedSide == MegaHubPocketSide.North
                ? rect.MinZ - room.SharedWallOffset
                : rect.MaxZ + room.SharedWallOffset;
            AddBox(root, "MegaDoorPostA", new Vector3(doorMin, frameHeight * 0.5f, wallZ), new Vector3(0.10f, frameHeight, 0.42f), Lit(ColSteel));
            AddBox(root, "MegaDoorPostB", new Vector3(doorMax, frameHeight * 0.5f, wallZ), new Vector3(0.10f, frameHeight, 0.42f), Lit(ColSteel));
            AddBox(root, "MegaDoorHeader", new Vector3(room.DoorCenter, frameHeight + 0.07f, wallZ), new Vector3(room.DoorWidth + 0.20f, 0.14f, 0.42f), Lit(ColSteelDark));
            AddBox(root, "MegaDoorGlow", new Vector3(room.DoorCenter, frameHeight - 0.02f, wallZ), new Vector3(room.DoorWidth, 0.035f, 0.44f), Unshaded(light));
            AddBox(root, "MegaDoorLintelFill", new Vector3(rect.CenterX, (frameHeight + room.Height) * 0.5f, wallZ), new Vector3(rect.Width, room.Height - frameHeight, 0.34f), Lit(wall));
        }
        else
        {
            float wallX = room.SharedSide == MegaHubPocketSide.West
                ? rect.MinX - room.SharedWallOffset
                : rect.MaxX + room.SharedWallOffset;
            AddBox(root, "MegaDoorPostA", new Vector3(wallX, frameHeight * 0.5f, doorMin), new Vector3(0.42f, frameHeight, 0.10f), Lit(ColSteel));
            AddBox(root, "MegaDoorPostB", new Vector3(wallX, frameHeight * 0.5f, doorMax), new Vector3(0.42f, frameHeight, 0.10f), Lit(ColSteel));
            AddBox(root, "MegaDoorHeader", new Vector3(wallX, frameHeight + 0.07f, room.DoorCenter), new Vector3(0.42f, 0.14f, room.DoorWidth + 0.20f), Lit(ColSteelDark));
            AddBox(root, "MegaDoorGlow", new Vector3(wallX, frameHeight - 0.02f, room.DoorCenter), new Vector3(0.44f, 0.035f, room.DoorWidth), Unshaded(light));
            AddBox(root, "MegaDoorLintelFill", new Vector3(wallX, (frameHeight + room.Height) * 0.5f, rect.CenterZ), new Vector3(0.34f, room.Height - frameHeight, rect.Depth), Lit(wall));
        }

        // Вывеска над проёмом внутри комнаты; видна из коридора через открытую дверь.
        Vector3 signPosition;
        float signYaw;
        if (room.SharedSide == MegaHubPocketSide.North)
        {
            signPosition = new Vector3(room.DoorCenter, 2.62f, rect.MinZ + MegaDoorSignInset);
            signYaw = 0.0f;
        }
        else if (room.SharedSide == MegaHubPocketSide.South)
        {
            signPosition = new Vector3(room.DoorCenter, 2.62f, rect.MaxZ - MegaDoorSignInset);
            signYaw = 180.0f;
        }
        else if (room.SharedSide == MegaHubPocketSide.West)
        {
            signPosition = new Vector3(rect.MinX + MegaDoorSignInset, 2.62f, room.DoorCenter);
            signYaw = 90.0f;
        }
        else
        {
            signPosition = new Vector3(rect.MaxX - MegaDoorSignInset, 2.62f, room.DoorCenter);
            signYaw = -90.0f;
        }

        float signWidth = Mathf.Min(2.4f, (horizontal ? rect.Width : rect.Depth) - 0.35f);
        AddDoorwaySign(root, "MegaPocketSign", signPosition, signYaw, room.Code, room.IsSecret ? ColRed : light, signWidth);
    }

    private void AddMegaDoorThreshold(Node3D root, MegaAnnexRoom room, Color light)
    {
        MegaHubPocketRect rect = room.Rect;
        float doorMin = room.DoorCenter - (room.DoorWidth * 0.5f);
        float doorMax = room.DoorCenter + (room.DoorWidth * 0.5f);
        switch (room.SharedSide)
        {
            case MegaHubPocketSide.North:
                AddFloorStrip(root, doorMin, doorMax, rect.MinZ + 0.12f, rect.MinZ + 0.38f, light, 0.014f);
                AddFloorStrip(root, doorMin, doorMax, rect.MinZ - 0.58f, rect.MinZ - 0.38f, light.Darkened(0.3f), 0.014f);
                break;
            case MegaHubPocketSide.South:
                AddFloorStrip(root, doorMin, doorMax, rect.MaxZ - 0.38f, rect.MaxZ - 0.12f, light, 0.014f);
                AddFloorStrip(root, doorMin, doorMax, rect.MaxZ + 0.38f, rect.MaxZ + 0.58f, light.Darkened(0.3f), 0.014f);
                break;
            case MegaHubPocketSide.West:
                AddFloorStrip(root, rect.MinX + 0.12f, rect.MinX + 0.38f, doorMin, doorMax, light, 0.014f);
                AddFloorStrip(root, rect.MinX - 0.58f, rect.MinX - 0.38f, doorMin, doorMax, light.Darkened(0.3f), 0.014f);
                break;
            case MegaHubPocketSide.East:
                AddFloorStrip(root, rect.MaxX - 0.38f, rect.MaxX - 0.12f, doorMin, doorMax, light, 0.014f);
                AddFloorStrip(root, rect.MaxX + 0.38f, rect.MaxX + 0.58f, doorMin, doorMax, light.Darkened(0.3f), 0.014f);
                break;
        }
    }

    private void BuildMegaPocketLighting(Node3D root, MegaAnnexRoom room, Color light)
    {
        MegaHubPocketRect rect = room.Rect;
        float energy = Mathf.Clamp(0.75f + (room.LightLevelPercent / 100.0f * 0.95f), 0.75f, 1.75f);
        if (room.IsSecret)
        {
            energy *= 0.65f;
        }

        string lightName = room.IsSecret ? "RedAlert" : "PocketLight";
        Color lightColor = room.IsSecret ? ColRed.Lerp(light, 0.35f) : light;
        AddOmni(root, lightName, new Vector3(rect.CenterX, room.Height - 0.42f, rect.CenterZ), lightColor, energy, 5.8f);
        AddBox(root, "MegaPocketLamp", new Vector3(rect.CenterX, room.Height - 0.10f, rect.CenterZ), new Vector3(0.5f, 0.05f, 0.5f), Lit(new Color(0.08f, 0.12f, 0.22f)));
        AddBox(root, "MegaPocketLampGlow", new Vector3(rect.CenterX, room.Height - 0.13f, rect.CenterZ), new Vector3(0.34f, 0.025f, 0.34f), Unshaded(light));
        if (!PlatformProfile.LowSpec)
        {
            AddCeilingTubeLamp(root, new Vector3(rect.CenterX, room.Height - 0.16f, rect.CenterZ), 0.0f, light, 1.1f);
        }
    }

    private void BuildMegaPocketProps(Node3D root, MegaAnnexRoom room, Color light)
    {
        MegaHubPocketRect rect = room.Rect;
        bool sharedHorizontal = room.SharedSide is MegaHubPocketSide.North or MegaHubPocketSide.South;
        Vector3 anchor = sharedHorizontal
            ? new Vector3(rect.MaxX - 0.52f, 0.0f, rect.CenterZ)
            : new Vector3(rect.CenterX, 0.0f, rect.MaxZ - 0.52f);
        float yaw = sharedHorizontal ? -90.0f : 180.0f;
        int variant = room.SeedSalt % 4;
        Color crate = light.Lerp(new Color(0.30f, 0.22f, 0.14f), 0.65f);
        switch (variant)
        {
            case 0:
                if (rect.Width >= 2.2f || rect.Depth >= 2.2f)
                {
                    AddBench(root, "MegaPocketBench", anchor, yaw, Mathf.Min(1.5f, Mathf.Max(1.0f, (sharedHorizontal ? rect.Depth : rect.Width) - 1.0f)));
                }
                else
                {
                    AddMegaCrateStack(root, anchor, crate, light);
                }

                break;
            case 1:
                AddMegaCrateStack(root, anchor, crate, light);
                break;
            case 2:
                AddPlant(root, "MegaPocketPlant", anchor + new Vector3(0.0f, 0.0f, sharedHorizontal ? 0.0f : -0.55f), 0.85f);
                AddMegaCrateStack(root, anchor + new Vector3(sharedHorizontal ? -0.45f : 0.0f, 0.0f, 0.0f), crate, light);
                break;
            default:
                AddRoundTable(root, "MegaPocketTable", anchor, 0.36f, light.Lerp(new Color(0.36f, 0.26f, 0.16f), 0.5f), ColSteelDark);
                AddStool(root, "MegaPocketStool", anchor + new Vector3(sharedHorizontal ? -0.62f : 0.0f, 0.0f, sharedHorizontal ? 0.0f : -0.62f), light.Lerp(ColSteel, 0.35f));
                break;
        }
    }

    private void AddMegaCrateStack(Node3D root, Vector3 position, Color crateColor, Color light)
    {
        AddBox(root, "MegaCrateA", position + new Vector3(0.0f, 0.24f, 0.0f), new Vector3(0.48f, 0.48f, 0.48f), Lit(crateColor));
        AddBox(root, "MegaCrateB", position + new Vector3(0.16f, 0.62f, -0.08f), new Vector3(0.36f, 0.30f, 0.36f), Lit(crateColor.Lerp(ColSteelDark, 0.3f)));
        AddBox(root, "MegaCrateGlow", position + new Vector3(-0.12f, 0.35f, 0.245f), new Vector3(0.20f, 0.03f, 0.01f), Unshaded(light));
        AddColliderBox(root, "MegaCrateCollider", position + new Vector3(0.06f, 0.36f, 0.0f), new Vector3(0.62f, 0.72f, 0.56f));
    }

    private void BuildMegaPocketConsole(Node3D root, MegaAnnexRoom room, Color light)
    {
        MegaHubPocketRect rect = room.Rect;
        MegaHubPocketSide side = room.SharedSide;
        Vector3 position;
        float yaw;
        if (side == MegaHubPocketSide.North)
        {
            position = new Vector3(rect.CenterX, 0.0f, rect.MaxZ - 0.42f);
            yaw = 180.0f;
        }
        else if (side == MegaHubPocketSide.South)
        {
            position = new Vector3(rect.CenterX, 0.0f, rect.MinZ + 0.42f);
            yaw = 0.0f;
        }
        else if (side == MegaHubPocketSide.West)
        {
            position = new Vector3(rect.MaxX - 0.42f, 0.0f, rect.CenterZ);
            yaw = -90.0f;
        }
        else
        {
            position = new Vector3(rect.MinX + 0.42f, 0.0f, rect.CenterZ);
            yaw = 90.0f;
        }

        var console = new Node3D
        {
            Name = "MegaPocketConsole",
            Position = position,
            RotationDegrees = new Vector3(0.0f, yaw, 0.0f),
        };
        root.AddChild(console);
        AddBox(console, "Body", new Vector3(0.0f, 0.52f, 0.0f), new Vector3(0.66f, 1.04f, 0.30f), Lit(ColSteelDark));
        AddBox(console, "Top", new Vector3(0.0f, 1.06f, 0.0f), new Vector3(0.72f, 0.05f, 0.36f), Lit(ColSteel));
        AddBox(console, "Screen", new Vector3(0.0f, 1.28f, -0.02f), new Vector3(0.52f, 0.34f, 0.05f), Unshaded(room.IsSecret ? ColRed : light));
        AddBox(console, "ScreenFrame", new Vector3(0.0f, 1.28f, -0.05f), new Vector3(0.58f, 0.40f, 0.04f), Lit(ColSteelDark));
        AddLabel(console, "Code", new Vector3(0.0f, 0.93f, 0.16f), room.Code, 30, 0.0036f,
            room.IsSecret ? ColRed : light, HorizontalAlignment.Center, 0.0f);
        AddColliderBox(console, "Collider", new Vector3(0.0f, 0.55f, 0.0f), new Vector3(0.70f, 1.10f, 0.36f));
    }

    private void AddMegaRoomLabel(Node3D root, MegaAnnexRoom room, Color light, float width)
    {
        MegaHubPocketRect rect = room.Rect;
        Vector3 position;
        float yaw;
        switch (room.SharedSide)
        {
            case MegaHubPocketSide.North:
                position = new Vector3(rect.CenterX, 2.16f, rect.MaxZ - MegaDoorSignInset);
                yaw = 180.0f;
                break;
            case MegaHubPocketSide.South:
                position = new Vector3(rect.CenterX, 2.16f, rect.MinZ + MegaDoorSignInset);
                yaw = 0.0f;
                break;
            case MegaHubPocketSide.West:
                position = new Vector3(rect.MaxX - MegaDoorSignInset, 2.16f, rect.CenterZ);
                yaw = -90.0f;
                break;
            default:
                position = new Vector3(rect.MinX + MegaDoorSignInset, 2.16f, rect.CenterZ);
                yaw = 90.0f;
                break;
        }

        var label = new Label3D
        {
            Name = "MegaRoomLabel",
            Text = $"{room.Code}\n{room.SignText}\n{room.DeckLine}",
            FontSize = MegaRoomSignFontSize,
            PixelSize = MegaRoomSignPixelSize,
            Modulate = room.IsSecret ? ColRed : light.Lerp(ColWhite, 0.35f),
            OutlineSize = 0,
            Shaded = false,
            DoubleSided = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            // Label3D.Width задаётся в пикселях: метровую ширину таблички переводим через PixelSize,
            // иначе перенос идёт уже одного символа и вывеска рисуется вертикальным столбиком букв.
            Width = HubSignMetrics.WrapWidthPixels(
                width,
                MegaRoomSignPixelSize,
                MegaRoomSignFontSize),
            Position = position,
            RotationDegrees = new Vector3(0.0f, yaw, 0.0f),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
        };
        root.AddChild(label);
    }

    private static string MegaPocketLabelLine(MegaHubPocketSpec pocket)
    {
        string line = $"ПАЛУБА {pocket.DeckCode}";
        if (!string.IsNullOrEmpty(pocket.ServiceLabel))
        {
            line += $" · {pocket.ServiceLabel.ToUpperInvariant()}";
        }

        if (pocket.IsSecret)
        {
            line += " · ТАЙНО";
        }

        return line;
    }

    private void BuildMegaDirectoryTerminal(MegaHubLayout layout)
    {
        if (_megaAnnexRoot == null)
        {
            return;
        }

        var root = new Node3D
        {
            Name = "MegaDirectory",
            Position = new Vector3(-5.52f, 0.0f, -2.40f),
            RotationDegrees = new Vector3(0.0f, 90.0f, 0.0f),
        };
        _megaAnnexRoot.AddChild(root);
        AddBox(root, "Base", new Vector3(0.0f, 0.06f, 0.0f), new Vector3(0.72f, 0.12f, 0.52f), Lit(ColSteelDark));
        AddBox(root, "Body", new Vector3(0.0f, 0.62f, 0.0f), new Vector3(0.56f, 1.12f, 0.36f), Lit(new Color(0.08f, 0.12f, 0.21f)));
        AddBox(root, "Head", new Vector3(0.0f, 1.55f, 0.0f), new Vector3(1.02f, 0.74f, 0.30f), Lit(new Color(0.05f, 0.08f, 0.16f)));
        AddBox(root, "HeadTop", new Vector3(0.0f, 1.94f, 0.0f), new Vector3(1.08f, 0.05f, 0.34f), Lit(ColSteel));
        AddBox(root, "Screen", new Vector3(0.0f, 1.55f, 0.16f), new Vector3(0.90f, 0.58f, 0.03f), Unshaded(new Color(0.02f, 0.10f, 0.12f)));
        AddLabel(root, "Title", new Vector3(0.0f, 1.78f, 0.185f), "СПРАВОЧНИК ОТСЕКОВ", 26, 0.0032f, ColCyanBright, HorizontalAlignment.Center, 0.88f);
        AddLabel(root, "Lines", new Vector3(0.0f, 1.44f, 0.185f), MegaDirectoryLines(layout, 4), 24, 0.0029f, ColAmber, HorizontalAlignment.Center, 0.88f);
        AddBox(root, "LedA", new Vector3(-0.34f, 0.92f, 0.19f), new Vector3(0.06f, 0.03f, 0.02f), Unshaded(ColAmber));
        AddBox(root, "LedB", new Vector3(-0.24f, 0.92f, 0.19f), new Vector3(0.06f, 0.03f, 0.02f), Unshaded(ColCyanBright));
        AddColliderBox(root, "Collider", new Vector3(0.0f, 0.9f, 0.0f), new Vector3(0.62f, 1.8f, 0.42f));
        AddOmni(root, "DirectoryGlow", new Vector3(0.0f, 1.55f, 0.55f), new Color(0.30f, 0.92f, 0.98f), 0.5f, 2.8f);

        RegisterMegaInteractable(new HubInteractable
        {
            Id = MegaDirectoryInteractableId,
            Kind = HubInteractableKind.MegaTerminal,
            Label = $"Терминал отсеков мега-палубы ({layout.PocketCount})",
            Position = new Vector3(-4.97f, 0.0f, -2.40f),
            Radius = 2.1f,
        });
    }

    private static string MegaDirectoryLines(MegaHubLayout layout, int maxLines)
    {
        int count = Mathf.Min(maxLines, layout.Directory.Count);
        string text = string.Empty;
        for (int i = 0; i < count; i++)
        {
            MegaHubDirectoryEntry entry = layout.Directory[i];
            if (i > 0)
            {
                text += "\n";
            }

            text += $"{entry.Code} · {Shorten(entry.Name, 16)}";
        }

        return text;
    }

    private void RegisterMegaInteractable(HubInteractable item)
    {
        RegisterInteractable(item);
        _megaAnnexInteractables.Add(item);
    }

    private Vector3 MegaConsoleInteractPoint(MegaAnnexRoom room)
    {
        MegaHubPocketRect rect = room.Rect;
        Vector3 point = room.SharedSide switch
        {
            MegaHubPocketSide.North => new Vector3(rect.CenterX, 0.0f, rect.MaxZ - 1.05f),
            MegaHubPocketSide.South => new Vector3(rect.CenterX, 0.0f, rect.MinZ + 1.05f),
            MegaHubPocketSide.West => new Vector3(rect.MaxX - 1.05f, 0.0f, rect.CenterZ),
            _ => new Vector3(rect.MinX + 1.05f, 0.0f, rect.CenterZ),
        };
        return new Vector3(point.X, room.FloorY, point.Z);
    }

    /// <summary>
    /// Возвращает идентификатор комнаты мега-плана для зоны процедурного отсека или района
    /// (<c>mega:&lt;code&gt;</c>) или -1, если зона не принадлежит мега-палубе.
    /// </summary>
    /// <param name="zoneId">Идентификатор зоны <see cref="CurrentRoomId"/>.</param>
    public int ResolveMegaRoomIdForZone(string? zoneId)
    {
        if (string.IsNullOrEmpty(zoneId) || !zoneId.StartsWith("mega:", StringComparison.Ordinal))
        {
            return -1;
        }

        string code = zoneId.Substring("mega:".Length);
        if (code.StartsWith("route:", StringComparison.Ordinal))
        {
            return -1;
        }

        if (_megaAnnexLayout != null)
        {
            for (int i = 0; i < _megaAnnexLayout.Pockets.Count; i++)
            {
                MegaHubPocketSpec pocket = _megaAnnexLayout.Pockets[i];
                if (string.Equals(pocket.Code, code, StringComparison.Ordinal))
                {
                    return pocket.MegaRoomId;
                }
            }
        }

        MegaHubDistrictRoom? districtRoom = _megaDistrictPlan?.FindRoomByCode(code);
        return districtRoom?.MegaRoomId ?? -1;
    }

    private bool TryResolveMegaHubZone(Vector3 position, out string zoneId, out string zoneTitle)
    {
        for (int i = 0; i < _megaAnnexZones.Count; i++)
        {
            RoomZone zone = _megaAnnexZones[i];
            if (position.X >= zone.X0 && position.X <= zone.X1
                && position.Z >= zone.Z0 && position.Z <= zone.Z1
                && position.Y + 1.0f >= zone.Y0 && position.Y <= zone.Y1)
            {
                zoneId = zone.Id;
                zoneTitle = zone.Title;
                return true;
            }
        }

        zoneId = string.Empty;
        zoneTitle = string.Empty;
        return false;
    }

    private void OnMegaTerminalActivated(HubInteractable item)
    {
        MegaTerminalActivated?.Invoke(item.Id);
        if (_megaAnnexLayout == null)
        {
            return;
        }

        if (string.Equals(item.Id, MegaDirectoryInteractableId, StringComparison.Ordinal))
        {
            string codes = string.Empty;
            int shown = 0;
            for (int i = 0; i < _megaAnnexLayout.Pockets.Count && shown < 5; i++, shown++)
            {
                if (i > 0)
                {
                    codes += " · ";
                }

                codes += _megaAnnexLayout.Pockets[i].Code;
            }

            ShowBanner($"ОТСЕКИ МЕГА-ПАЛУБЫ: {codes}");
            return;
        }

        if (item.Id.StartsWith(MegaDistrictDirectoryPrefix, StringComparison.Ordinal))
        {
            MegaHubDistrictPlan? district = _megaDistrictPlan;
            if (district == null)
            {
                return;
            }

            string route = item.Id.Substring(MegaDistrictDirectoryPrefix.Length);
            string codes = string.Empty;
            int shown = 0;
            for (int i = 0; i < district.Rooms.Count && shown < 4; i++)
            {
                if (!string.Equals(district.Rooms[i].CorridorId, route, StringComparison.Ordinal))
                {
                    continue;
                }

                if (shown > 0)
                {
                    codes += " · ";
                }

                codes += district.Rooms[i].Code;
                shown++;
            }

            ShowBanner($"РАЙОН {route.ToUpperInvariant()}: {codes}");
            return;
        }

        if (!item.Id.StartsWith(MegaPocketInteractablePrefix, StringComparison.Ordinal))
        {
            return;
        }

        string code = item.Id.Substring(MegaPocketInteractablePrefix.Length);
        for (int i = 0; i < _megaAnnexLayout.Pockets.Count; i++)
        {
            MegaHubPocketSpec pocket = _megaAnnexLayout.Pockets[i];
            if (!string.Equals(pocket.Code, code, StringComparison.Ordinal))
            {
                continue;
            }

            ShowBanner(
                $"{pocket.Code} · {Shorten(pocket.SignText, 24)} · ПАЛУБА {pocket.DeckCode} · ЯКОРЬ {pocket.RoomAnchorValue & 0xFFFFFF:X6}");
            return;
        }

        MegaHubDistrictRoom? districtRoom = _megaDistrictPlan?.FindRoomByCode(code);
        if (districtRoom == null)
        {
            return;
        }

        ShowBanner(
            $"{districtRoom.Code} · {Shorten(districtRoom.SignText, 24)} · ПАЛУБА {districtRoom.DeckCode}"
            + $" · ЯРУС {districtRoom.Level + 1} · ЯКОРЬ {districtRoom.RoomAnchorValue & 0xFFFFFF:X6}");
    }

    private static Color ToHubColor(MegaHubRgb rgb) => new(rgb.R, rgb.G, rgb.B);

    private static string Shorten(string text, int maxLength)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
        {
            return text;
        }

        return text.Substring(0, maxLength - 1) + "…";
    }

    /// <summary>
    /// Общая оболочка комнаты мега-хаба: геометрия, дверь, свет и декор не зависят от того, пристроена
    /// комната к legacy-коридору (отсек) или к кольцевому коридору района (комната района).
    /// </summary>
    /// <param name="ZoneId">Идентификатор зоны для HUD и события смены комнаты.</param>
    /// <param name="ZoneTitle">Заголовок зоны для HUD.</param>
    /// <param name="NodeName">Имя корневого узла комнаты в сцене.</param>
    /// <param name="Rect">Габарит комнаты на полу.</param>
    /// <param name="SharedSide">Сторона комнаты, которой она примыкает к коридору (там же дверь).</param>
    /// <param name="SharedWallOffset">Смещение плоскости общей стены наружу от габарита комнаты, метры.</param>
    /// <param name="DoorCenter">Центр двери вдоль общей стены.</param>
    /// <param name="DoorWidth">Ширина двери, метры.</param>
    /// <param name="DoorHeight">Высота двери, метры.</param>
    /// <param name="FloorY">Мировая высота пола комнаты, метры.</param>
    /// <param name="Height">Высота комнаты, метры.</param>
    /// <param name="Code">Код комнаты.</param>
    /// <param name="SignText">Текст вывески.</param>
    /// <param name="DeckLine">Строка палубы/службы для внутренней таблички.</param>
    /// <param name="LightColor">Цвет освещения из мега-плана.</param>
    /// <param name="LightLevelPercent">Освещённость комнаты 0..100 из мега-плана.</param>
    /// <param name="IsSecret">Истина для тайной комнаты.</param>
    /// <param name="SeedSalt">Соль декора.</param>
    private readonly record struct MegaAnnexRoom(
        string ZoneId,
        string ZoneTitle,
        string NodeName,
        MegaHubPocketRect Rect,
        MegaHubPocketSide SharedSide,
        float SharedWallOffset,
        float DoorCenter,
        float DoorWidth,
        float DoorHeight,
        float FloorY,
        float Height,
        string Code,
        string SignText,
        string DeckLine,
        MegaHubRgb LightColor,
        int LightLevelPercent,
        bool IsSecret,
        int SeedSalt);
}
