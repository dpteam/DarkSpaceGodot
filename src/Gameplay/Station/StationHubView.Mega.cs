using System;
using System.Collections.Generic;
using DarkSpace.Core.Station.Mega;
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

    /// <summary>Идентификатор терминала-справочника отсеков в зале.</summary>
    public const string MegaDirectoryInteractableId = "mega_directory";

    /// <summary>Префикс идентификаторов терминалов отсеков (<c>mega_room:&lt;code&gt;</c>).</summary>
    public const string MegaPocketInteractablePrefix = "mega_room:";

    private MegaStationPlan? _megaAnnexPlan;
    private MegaStationHubPlan? _megaAnnexHubPlan;
    private MegaStationSeamlessBinding? _megaAnnexBinding;
    private MegaHubLayout? _megaAnnexLayout;
    private Node3D? _megaAnnexRoot;
    private readonly List<RoomZone> _megaAnnexZones = new();
    private readonly List<HubInteractable> _megaAnnexInteractables = new();

    /// <summary>План процедурных отсеков вокруг хаба (или <see langword="null"/> до первого запуска).</summary>
    public MegaHubLayout? HubAnnexLayout => _megaAnnexLayout;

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
    /// Строит процедурные отсеки вокруг коридоров хаба по готовому мега-плану. Вызывается из
    /// <c>Begin</c> до первого кадра прогулки; повторный вызов пересобирает отсеки.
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
        if (layout.PocketCount == 0 || _world == null)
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
    }

    /// <summary>Удаляет отсеки прошлого запуска, их зоны, терминалы и интерактивные точки.</summary>
    private void ClearMegaHubAnnexes()
    {
        for (int i = 0; i < _megaAnnexInteractables.Count; i++)
        {
            _interactables.Remove(_megaAnnexInteractables[i]);
        }

        _megaAnnexInteractables.Clear();
        _megaAnnexZones.Clear();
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
    }

    private void BuildMegaPocket(MegaHubPocketSpec pocket)
    {
        if (_megaAnnexRoot == null)
        {
            return;
        }

        var root = new Node3D { Name = $"MegaPocket_{pocket.Code}" };
        _megaAnnexRoot.AddChild(root);

        MegaHubPocketRect rect = pocket.Rect;
        Color light = ToHubColor(pocket.LightColor);
        Color wall = light.Lerp(new Color(0.045f, 0.065f, 0.13f), 0.82f);
        Color trim = light.Lerp(ColSteelLight, 0.55f);
        Color accent = pocket.IsSecret ? ColRed : light;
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
            MegaPocketHeight,
            tileA,
            tileB,
            accent,
            pocket.SeedSalt,
            ceiling,
            wall.Lerp(ColSteelDark, 0.4f),
            beamsAlongZ);
        AddColliderBox(
            root,
            "MegaPocketFloorCollider",
            new Vector3(rect.CenterX, -0.25f, rect.CenterZ),
            new Vector3(rect.Width + 0.6f, 0.5f, rect.Depth + 0.6f));

        BuildMegaPocketWalls(root, pocket, wall, trim, accent);
        BuildMegaDoorFrame(root, pocket, light, wall);
        AddMegaDoorThreshold(root, pocket, light);
        BuildMegaPocketLighting(root, pocket, light);
        BuildMegaPocketProps(root, pocket, light);
        BuildMegaPocketConsole(root, pocket, light);

        float titleWidth = Mathf.Max(1.4f, (pocket.SharedSide is MegaHubPocketSide.North or MegaHubPocketSide.South
            ? rect.Width
            : rect.Depth) - 0.45f);
        AddMegaRoomLabel(root, pocket, light, titleWidth);

        _megaAnnexZones.Add(new RoomZone(
            $"mega:{pocket.Code}",
            $"ОТСЕК {pocket.Code} · {Shorten(pocket.SignText, 30)}",
            rect.MinX,
            rect.MaxX,
            rect.MinZ,
            rect.MaxZ));

        Vector3 consoleFront = MegaConsoleInteractPoint(pocket);
        RegisterMegaInteractable(new HubInteractable
        {
            Id = MegaPocketInteractablePrefix + pocket.Code,
            Kind = HubInteractableKind.MegaTerminal,
            Label = $"Терминал отсека {pocket.Code} · {Shorten(pocket.SignText, 22)}",
            Position = consoleFront,
            Radius = 1.9f,
        });
    }

    private void BuildMegaPocketWalls(Node3D root, MegaHubPocketSpec pocket, Color wall, Color trim, Color accent)
    {
        MegaHubPocketRect rect = pocket.Rect;
        if (pocket.SharedSide != MegaHubPocketSide.North)
        {
            BuildWallX(root, "MegaWallNorth", rect.MinZ, rect.MinX, rect.MaxX, MegaPocketHeight, wall, trim, accent);
        }

        if (pocket.SharedSide != MegaHubPocketSide.South)
        {
            BuildWallX(root, "MegaWallSouth", rect.MaxZ, rect.MinX, rect.MaxX, MegaPocketHeight, wall, trim, accent);
        }

        if (pocket.SharedSide != MegaHubPocketSide.West)
        {
            BuildWallZ(root, "MegaWallWest", rect.MinX, rect.MinZ, rect.MaxZ, MegaPocketHeight, wall, trim, accent);
        }

        if (pocket.SharedSide != MegaHubPocketSide.East)
        {
            BuildWallZ(root, "MegaWallEast", rect.MaxX, rect.MinZ, rect.MaxZ, MegaPocketHeight, wall, trim, accent);
        }
    }

    private void BuildMegaDoorFrame(Node3D root, MegaHubPocketSpec pocket, Color light, Color wall)
    {
        MegaHubPocketRect rect = pocket.Rect;
        float halfWidth = pocket.DoorWidth * 0.5f;
        float doorMin = pocket.DoorCenter - halfWidth;
        float doorMax = pocket.DoorCenter + halfWidth;
        float frameHeight = MegaHubDoorTop;
        bool horizontal = pocket.SharedSide is MegaHubPocketSide.North or MegaHubPocketSide.South;

        if (horizontal)
        {
            float wallZ = pocket.SharedSide == MegaHubPocketSide.North
                ? rect.MinZ - (MegaCorridorWallThickness * 0.5f)
                : rect.MaxZ + (MegaCorridorWallThickness * 0.5f);
            AddBox(root, "MegaDoorPostA", new Vector3(doorMin, frameHeight * 0.5f, wallZ), new Vector3(0.10f, frameHeight, 0.42f), Lit(ColSteel));
            AddBox(root, "MegaDoorPostB", new Vector3(doorMax, frameHeight * 0.5f, wallZ), new Vector3(0.10f, frameHeight, 0.42f), Lit(ColSteel));
            AddBox(root, "MegaDoorHeader", new Vector3(pocket.DoorCenter, frameHeight + 0.07f, wallZ), new Vector3(pocket.DoorWidth + 0.20f, 0.14f, 0.42f), Lit(ColSteelDark));
            AddBox(root, "MegaDoorGlow", new Vector3(pocket.DoorCenter, frameHeight - 0.02f, wallZ), new Vector3(pocket.DoorWidth, 0.035f, 0.44f), Unshaded(light));
            AddBox(root, "MegaDoorLintelFill", new Vector3(rect.CenterX, (MegaHubDoorTop + MegaPocketHeight) * 0.5f, wallZ), new Vector3(rect.Width, MegaPocketHeight - MegaHubDoorTop, 0.34f), Lit(wall));
        }
        else
        {
            float wallX = pocket.SharedSide == MegaHubPocketSide.West
                ? rect.MinX - (MegaCorridorWallThickness * 0.5f)
                : rect.MaxX + (MegaCorridorWallThickness * 0.5f);
            AddBox(root, "MegaDoorPostA", new Vector3(wallX, frameHeight * 0.5f, doorMin), new Vector3(0.42f, frameHeight, 0.10f), Lit(ColSteel));
            AddBox(root, "MegaDoorPostB", new Vector3(wallX, frameHeight * 0.5f, doorMax), new Vector3(0.42f, frameHeight, 0.10f), Lit(ColSteel));
            AddBox(root, "MegaDoorHeader", new Vector3(wallX, frameHeight + 0.07f, pocket.DoorCenter), new Vector3(0.42f, 0.14f, pocket.DoorWidth + 0.20f), Lit(ColSteelDark));
            AddBox(root, "MegaDoorGlow", new Vector3(wallX, frameHeight - 0.02f, pocket.DoorCenter), new Vector3(0.44f, 0.035f, pocket.DoorWidth), Unshaded(light));
            AddBox(root, "MegaDoorLintelFill", new Vector3(wallX, (MegaHubDoorTop + MegaPocketHeight) * 0.5f, rect.CenterZ), new Vector3(0.34f, MegaPocketHeight - MegaHubDoorTop, rect.Depth), Lit(wall));
        }

        // Вывеска над проёмом внутри отсека; видна из коридора через открытую дверь.
        bool horizontalSign = horizontal;
        Vector3 signPosition;
        float signYaw;
        if (pocket.SharedSide == MegaHubPocketSide.North)
        {
            signPosition = new Vector3(pocket.DoorCenter, 2.62f, rect.MinZ + 0.06f);
            signYaw = 0.0f;
        }
        else if (pocket.SharedSide == MegaHubPocketSide.South)
        {
            signPosition = new Vector3(pocket.DoorCenter, 2.62f, rect.MaxZ - 0.06f);
            signYaw = 180.0f;
        }
        else if (pocket.SharedSide == MegaHubPocketSide.West)
        {
            signPosition = new Vector3(rect.MinX + 0.06f, 2.62f, pocket.DoorCenter);
            signYaw = 90.0f;
        }
        else
        {
            signPosition = new Vector3(rect.MaxX - 0.06f, 2.62f, pocket.DoorCenter);
            signYaw = -90.0f;
        }

        float signWidth = Mathf.Min(2.4f, (horizontalSign ? rect.Width : rect.Depth) - 0.35f);
        AddDoorwaySign(root, "MegaPocketSign", signPosition, signYaw, pocket.Code, pocket.IsSecret ? ColRed : light, signWidth);
    }

    private void AddMegaDoorThreshold(Node3D root, MegaHubPocketSpec pocket, Color light)
    {
        MegaHubPocketRect rect = pocket.Rect;
        switch (pocket.SharedSide)
        {
            case MegaHubPocketSide.North:
                AddFloorStrip(root, pocket.DoorCenter - (pocket.DoorWidth * 0.5f), pocket.DoorCenter + (pocket.DoorWidth * 0.5f),
                    rect.MinZ + 0.12f, rect.MinZ + 0.38f, light, 0.014f);
                AddFloorStrip(root, pocket.DoorCenter - (pocket.DoorWidth * 0.5f), pocket.DoorCenter + (pocket.DoorWidth * 0.5f),
                    rect.MinZ - 0.58f, rect.MinZ - 0.38f, light.Darkened(0.3f), 0.014f);
                break;
            case MegaHubPocketSide.South:
                AddFloorStrip(root, pocket.DoorCenter - (pocket.DoorWidth * 0.5f), pocket.DoorCenter + (pocket.DoorWidth * 0.5f),
                    rect.MaxZ - 0.38f, rect.MaxZ - 0.12f, light, 0.014f);
                AddFloorStrip(root, pocket.DoorCenter - (pocket.DoorWidth * 0.5f), pocket.DoorCenter + (pocket.DoorWidth * 0.5f),
                    rect.MaxZ + 0.38f, rect.MaxZ + 0.58f, light.Darkened(0.3f), 0.014f);
                break;
            case MegaHubPocketSide.West:
                AddFloorStrip(root, rect.MinX + 0.12f, rect.MinX + 0.38f,
                    pocket.DoorCenter - (pocket.DoorWidth * 0.5f), pocket.DoorCenter + (pocket.DoorWidth * 0.5f), light, 0.014f);
                AddFloorStrip(root, rect.MinX - 0.58f, rect.MinX - 0.38f,
                    pocket.DoorCenter - (pocket.DoorWidth * 0.5f), pocket.DoorCenter + (pocket.DoorWidth * 0.5f),
                    light.Darkened(0.3f), 0.014f);
                break;
            case MegaHubPocketSide.East:
                AddFloorStrip(root, rect.MaxX - 0.38f, rect.MaxX - 0.12f,
                    pocket.DoorCenter - (pocket.DoorWidth * 0.5f), pocket.DoorCenter + (pocket.DoorWidth * 0.5f), light, 0.014f);
                AddFloorStrip(root, rect.MaxX + 0.38f, rect.MaxX + 0.58f,
                    pocket.DoorCenter - (pocket.DoorWidth * 0.5f), pocket.DoorCenter + (pocket.DoorWidth * 0.5f),
                    light.Darkened(0.3f), 0.014f);
                break;
        }
    }

    private void BuildMegaPocketLighting(Node3D root, MegaHubPocketSpec pocket, Color light)
    {
        MegaHubPocketRect rect = pocket.Rect;
        float energy = Mathf.Clamp(0.75f + (pocket.LightLevelPercent / 100.0f * 0.95f), 0.75f, 1.75f);
        if (pocket.IsSecret)
        {
            energy *= 0.65f;
        }

        string range = pocket.IsSecret ? "RedAlert" : "PocketLight";
        Color lightColor = pocket.IsSecret ? ColRed.Lerp(light, 0.35f) : light;
        AddOmni(root, range, new Vector3(rect.CenterX, MegaPocketHeight - 0.42f, rect.CenterZ), lightColor, energy, 5.8f);
        AddBox(root, "MegaPocketLamp", new Vector3(rect.CenterX, MegaPocketHeight - 0.10f, rect.CenterZ), new Vector3(0.5f, 0.05f, 0.5f), Lit(new Color(0.08f, 0.12f, 0.22f)));
        AddBox(root, "MegaPocketLampGlow", new Vector3(rect.CenterX, MegaPocketHeight - 0.13f, rect.CenterZ), new Vector3(0.34f, 0.025f, 0.34f), Unshaded(light));
        if (!PlatformProfile.LowSpec)
        {
            AddCeilingTubeLamp(root, new Vector3(rect.CenterX, MegaPocketHeight - 0.16f, rect.CenterZ), 0.0f, light, 1.1f);
        }
    }

    private void BuildMegaPocketProps(Node3D root, MegaHubPocketSpec pocket, Color light)
    {
        MegaHubPocketRect rect = pocket.Rect;
        bool sharedHorizontal = pocket.SharedSide is MegaHubPocketSide.North or MegaHubPocketSide.South;
        Vector3 anchor = sharedHorizontal
            ? new Vector3(rect.MaxX - 0.52f, 0.0f, rect.CenterZ)
            : new Vector3(rect.CenterX, 0.0f, rect.MaxZ - 0.52f);
        float yaw = sharedHorizontal ? -90.0f : 180.0f;
        int variant = pocket.SeedSalt % 4;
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

    private void BuildMegaPocketConsole(Node3D root, MegaHubPocketSpec pocket, Color light)
    {
        MegaHubPocketRect rect = pocket.Rect;
        MegaHubPocketSide side = pocket.SharedSide;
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
        AddBox(console, "Screen", new Vector3(0.0f, 1.28f, -0.02f), new Vector3(0.52f, 0.34f, 0.05f), Unshaded(pocket.IsSecret ? ColRed : light));
        AddBox(console, "ScreenFrame", new Vector3(0.0f, 1.28f, -0.05f), new Vector3(0.58f, 0.40f, 0.04f), Lit(ColSteelDark));
        AddLabel(console, "Code", new Vector3(0.0f, 0.93f, 0.16f), pocket.Code, 30, 0.0036f,
            pocket.IsSecret ? ColRed : light, HorizontalAlignment.Center, 0.0f);
        AddColliderBox(console, "Collider", new Vector3(0.0f, 0.55f, 0.0f), new Vector3(0.70f, 1.10f, 0.36f));
    }

    private void AddMegaRoomLabel(Node3D root, MegaHubPocketSpec pocket, Color light, float width)
    {
        MegaHubPocketRect rect = pocket.Rect;
        Vector3 position;
        float yaw;
        switch (pocket.SharedSide)
        {
            case MegaHubPocketSide.North:
                position = new Vector3(rect.CenterX, 2.16f, rect.MaxZ - 0.10f);
                yaw = 180.0f;
                break;
            case MegaHubPocketSide.South:
                position = new Vector3(rect.CenterX, 2.16f, rect.MinZ + 0.10f);
                yaw = 0.0f;
                break;
            case MegaHubPocketSide.West:
                position = new Vector3(rect.MaxX - 0.10f, 2.16f, rect.CenterZ);
                yaw = -90.0f;
                break;
            default:
                position = new Vector3(rect.MinX + 0.10f, 2.16f, rect.CenterZ);
                yaw = 90.0f;
                break;
        }

        var label = new Label3D
        {
            Name = "MegaRoomLabel",
            Text = $"{pocket.Code}\n{pocket.SignText}\n{MegaPocketLabelLine(pocket)}",
            FontSize = 30,
            PixelSize = 0.0034f,
            Modulate = pocket.IsSecret ? ColRed : light.Lerp(ColWhite, 0.35f),
            OutlineSize = 0,
            Shaded = false,
            DoubleSided = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Width = width,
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

    private Vector3 MegaConsoleInteractPoint(MegaHubPocketSpec pocket)
    {
        MegaHubPocketRect rect = pocket.Rect;
        return pocket.SharedSide switch
        {
            MegaHubPocketSide.North => new Vector3(rect.CenterX, 0.0f, rect.MaxZ - 1.05f),
            MegaHubPocketSide.South => new Vector3(rect.CenterX, 0.0f, rect.MinZ + 1.05f),
            MegaHubPocketSide.West => new Vector3(rect.MaxX - 1.05f, 0.0f, rect.CenterZ),
            _ => new Vector3(rect.MinX + 1.05f, 0.0f, rect.CenterZ),
        };
    }

    /// <summary>
    /// Возвращает идентификатор комнаты мега-плана для зоны процедурного отсека
    /// (<c>mega:&lt;code&gt;</c>) или -1, если зона не принадлежит отсекам.
    /// </summary>
    /// <param name="zoneId">Идентификатор зоны <see cref="CurrentRoomId"/>.</param>
    public int ResolveMegaRoomIdForZone(string? zoneId)
    {
        if (_megaAnnexLayout == null || string.IsNullOrEmpty(zoneId)
            || !zoneId.StartsWith("mega:", StringComparison.Ordinal))
        {
            return -1;
        }

        string code = zoneId.Substring("mega:".Length);
        for (int i = 0; i < _megaAnnexLayout.Pockets.Count; i++)
        {
            MegaHubPocketSpec pocket = _megaAnnexLayout.Pockets[i];
            if (string.Equals(pocket.Code, code, StringComparison.Ordinal))
            {
                return pocket.MegaRoomId;
            }
        }

        return -1;
    }

    private bool TryResolveMegaHubZone(Vector3 position, out string zoneId, out string zoneTitle)
    {
        for (int i = 0; i < _megaAnnexZones.Count; i++)
        {
            RoomZone zone = _megaAnnexZones[i];
            if (position.X >= zone.X0 && position.X <= zone.X1 && position.Z >= zone.Z0 && position.Z <= zone.Z1)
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
}