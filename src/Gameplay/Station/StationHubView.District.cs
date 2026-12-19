using System;
using System.Collections.Generic;
using DarkSpace.Core.Station.Mega;
using DarkSpace.Core.Utils.Logging;
using Godot;

namespace DarkSpace.Gameplay.Station;

// Процедурный район мега-хаба вокруг legacy-комнат: кольцевые коридоры, комнаты второго десятка
// из мега-плана, пандус на верхнюю галерею, вывески-указатели и справочники у входов.
// Всё строится в той же сцене до старта прогулки: один непрерывный мир, без смены сцен,
// загрузок, телепортов и шторок. Legacy-комнаты остаются на месте и сосуществуют с районом:
// кольцо обходит их снаружи и соединяется с залом через канцелярию и кубрик.
public partial class StationHubView
{
    /// <summary>Шаг светильников вдоль коридоров района, метры.</summary>
    private const float DistrictLightSpacing = 10.0f;

    /// <summary>Толщина наклонной плиты пандуса, метры.</summary>
    private const float DistrictRampThickness = 0.50f;

    /// <summary>Высота вывесок-указателей над полом яруса, метры.</summary>
    private const float DistrictSignHeight = 2.62f;

    private MegaHubDistrictPlan? _megaDistrictPlan;
    private Node3D? _megaDistrictRoot;

    /// <summary>План процедурного района вокруг хаба (или <see langword="null"/> до первого запуска).</summary>
    public MegaHubDistrictPlan? HubDistrictPlan => _megaDistrictPlan;

    /// <summary>Число процедурных комнат района (0, если район не построен).</summary>
    public int HubDistrictRoomCount => _megaDistrictPlan?.RoomCount ?? 0;

    /// <summary>Число дверей района (двери комнат и ворота из legacy-комнат).</summary>
    public int HubDistrictDoorCount => _megaDistrictPlan?.DoorCount ?? 0;

    /// <summary>Число ярусов района (0 — не построен, 1 или 2).</summary>
    public int HubDistrictLevelCount => _megaDistrictPlan?.LevelCount ?? 0;

    /// <summary>Число секций района (коридоры кольца, галерея, пандус).</summary>
    public int HubDistrictSectionCount => _megaDistrictPlan?.Sections.Count ?? 0;

    /// <summary>
    /// Строит процедурный район вокруг legacy-хаба в той же сцене: коридоры кольца, комнаты из
    /// мега-плана, пандус на верхний ярус, вывески, справочники, зоны HUD и терминалы комнат.
    /// Вызывается из <see cref="BuildMegaHubAnnexes"/> после отсеков у коридоров.
    /// </summary>
    /// <param name="plan">Мега-план станции.</param>
    /// <param name="hubPlan">План привязки комнат к зонам хаба.</param>
    /// <param name="binding">Бесшовная привязка якорей того же плана.</param>
    /// <param name="pockets">Уже построенные курируемые отсеки (их комнаты район не занимает).</param>
    private void BuildMegaHubDistrict(
        MegaStationPlan plan,
        MegaStationHubPlan hubPlan,
        MegaStationSeamlessBinding binding,
        MegaHubLayout pockets)
    {
        ClearMegaHubDistrict();
        if (_world == null)
        {
            return;
        }

        var options = new MegaHubDistrictOptions
        {
            LowSpec = PlatformProfile.LowSpec,
            EnableUpperDeck = true,
// Лифтовой холл: площадка у восточного кольца, к ней пристраивается шахта лифта.
            EnableElevator = true,
            // Три реальные палубы в одной сцене: лифт 0↔1, лестница 1→2, комнаты третьего яруса.
            EnableThirdDeck = true,
        };
        MegaHubDistrictPlan district = MegaHubDistrictBuilder.Build(plan, hubPlan, binding, pockets, options);
        if (district.Sections.Count == 0)
        {
            return;
        }

        _megaDistrictPlan = district;
        _megaDistrictRoot = new Node3D { Name = "MegaDistrict" };
        _world.AddChild(_megaDistrictRoot);

        for (int i = 0; i < district.Sections.Count; i++)
        {
            MegaHubSectionSpec section = district.Sections[i];
            BuildDistrictSection(section, district);
            _megaAnnexZones.Add(new RoomZone(
                section.ZoneId,
                section.Title,
                section.Rect.MinX,
                section.Rect.MaxX,
                section.Rect.MinZ,
                section.Rect.MaxZ,
                section.Level > 0 ? section.FloorY - 0.4f : -50.0f,
                section.Level > 0 ? Mathf.Max(section.FloorY, section.EndFloorY) + section.Height : 50.0f));
        }

        for (int i = 0; i < district.Rooms.Count; i++)
        {
            BuildDistrictRoom(district.Rooms[i]);
        }

        BuildDistrictRouteSigns(district);
        BuildDistrictDirectoryBoards(district);

        // Вертикальная связь: шахта лифта с кабиной, створки и кнопки вызова, LOD декора.
        try
        {
            BuildMegaHubTransit(district);
        }
        catch (Exception transitEx)
        {
            ClearMegaHubTransit();
            Log.Warning("StationHub", $"Не удалось построить лифт хаба: {transitEx.Message}");
        }

        Log.Info(
            "StationHub",
            $"Район мега-хаба: секций {district.Sections.Count} (пандусов {district.RampCount}, "
            + $"лестниц {district.StairCount}, лифтов {district.LiftCount}), комнат {district.RoomCount}, "
            + $"дверей {district.DoorCount}, ярусов {district.LevelCount}.");
    }

    /// <summary>Удаляет узлы района прошлого запуска (терминалы и зоны чистит <see cref="ClearMegaHubAnnexes"/>).</summary>
    private void ClearMegaHubDistrict()
    {
        ClearMegaHubTransit();
        if (_megaDistrictRoot != null && _world != null)
        {
            _world.RemoveChild(_megaDistrictRoot);
            _megaDistrictRoot.QueueFree();
        }

        _megaDistrictRoot = null;
        _megaDistrictPlan = null;
    }

    private void BuildDistrictSection(MegaHubSectionSpec section, MegaHubDistrictPlan plan)
    {
        if (_megaDistrictRoot == null)
        {
            return;
        }

        var root = new Node3D
        {
            Name = $"MegaRoute_{section.SectionId}",
            Position = new Vector3(0.0f, section.FloorY, 0.0f),
        };
        _megaDistrictRoot.AddChild(root);
        if (section.IsRamp)
        {
            BuildDistrictRamp(root, section);
            return;
        }

        if (section.IsStairs)
        {
            BuildDistrictStairs(root, section);
            return;
        }

        MegaHubPocketRect rect = section.Rect;
        Color accent = section.Level > 0 ? ColCyanBright : ColAmber;
        Color wall = new(0.06f, 0.095f, 0.17f);
        Color trim = ColSteel;
        Color tileA = new(0.065f, 0.10f, 0.18f);
        Color tileB = new(0.085f, 0.125f, 0.22f);
        Color ceiling = new(0.03f, 0.045f, 0.10f);
        Color beam = new(0.07f, 0.10f, 0.20f);
        bool alongZ = rect.Depth > rect.Width;

        BuildRoomFloorAndCeiling(
            root,
            rect.MinX,
            rect.MaxX,
            rect.MinZ,
            rect.MaxZ,
            section.Height,
            tileA,
            tileB,
            accent,
            83 + section.Index,
            ceiling,
            beam,
            beamsAlongZ: alongZ);
        // Коллайдер пола ровно по габариту секции: соседние секции стыкуются кромками без ступенек
        // (важно на стыке пандуса с верхней галереей).
        AddColliderBox(
            root,
            "DistrictFloorCollider",
            new Vector3(rect.CenterX, -0.25f, rect.CenterZ),
            new Vector3(rect.Width, 0.5f, rect.Depth));

        // Стены секции с проёмами: полноразмерный проход даёт пустую стену, дверь — проём с перемычкой.
        // Стороны-в-стену legacy-комнаты (ворота в хаб) пропускаем: там уже стоит стена самой комнаты,
        // и вторая перемычка легла бы на неё вплотную (двойная дверь + z-fighting на наличнике).
        IReadOnlyList<MegaHubWallOpening> openings = plan.WallOpenings(section.SectionId);
        if (!plan.IsLegacyGateSide(section.SectionId, MegaHubPocketSide.North)
            && !section.SkipWalls.HasFlag(MegaHubSectionSides.North))
        {
            BuildWallX(root, "DistrictWallNorth", rect.MinZ, rect.MinX, rect.MaxX, section.Height, wall, trim, accent, DistrictWallOpenings(openings, MegaHubPocketSide.North));
        }

        if (!plan.IsLegacyGateSide(section.SectionId, MegaHubPocketSide.South)
            && !section.SkipWalls.HasFlag(MegaHubSectionSides.South))
        {
            BuildWallX(root, "DistrictWallSouth", rect.MaxZ, rect.MinX, rect.MaxX, section.Height, wall, trim, accent, DistrictWallOpenings(openings, MegaHubPocketSide.South));
        }

        if (!plan.IsLegacyGateSide(section.SectionId, MegaHubPocketSide.West)
            && !section.SkipWalls.HasFlag(MegaHubSectionSides.West))
        {
            BuildWallZ(root, "DistrictWallWest", rect.MinX, rect.MinZ, rect.MaxZ, section.Height, wall, trim, accent, DistrictWallOpenings(openings, MegaHubPocketSide.West));
        }

        if (!plan.IsLegacyGateSide(section.SectionId, MegaHubPocketSide.East)
            && !section.SkipWalls.HasFlag(MegaHubSectionSides.East))
        {
            BuildWallZ(root, "DistrictWallEast", rect.MaxX, rect.MinZ, rect.MaxZ, section.Height, wall, trim, accent, DistrictWallOpenings(openings, MegaHubPocketSide.East));
        }

        BuildDistrictCorridorLights(root, section, accent);

        if (alongZ)
        {
            AddFloorGuide(root, new Vector3(rect.CenterX, 0.0f, rect.MinZ + 0.6f), new Vector3(rect.CenterX, 0.0f, rect.MaxZ - 0.6f), accent, 0.9f, 0.08f, 0.36f, 0.2f, 0.2f);
        }
        else
        {
            AddFloorGuide(root, new Vector3(rect.MinX + 0.6f, 0.0f, rect.CenterZ), new Vector3(rect.MaxX - 0.6f, 0.0f, rect.CenterZ), accent, 0.9f, 0.08f, 0.36f, 0.2f, 0.2f);
        }
    }

    private void BuildDistrictCorridorLights(Node3D root, MegaHubSectionSpec section, Color accent)
    {
        MegaHubPocketRect rect = section.Rect;
        bool alongZ = rect.Depth > rect.Width;
        float length = alongZ ? rect.Depth : rect.Width;
        int count = Mathf.Max(1, Mathf.CeilToInt(length / DistrictLightSpacing));
        for (int i = 0; i < count; i++)
        {
            float t = (i + 0.5f) / count;
            float x = alongZ ? rect.CenterX : Mathf.Lerp(rect.MinX, rect.MaxX, t);
            float z = alongZ ? Mathf.Lerp(rect.MinZ, rect.MaxZ, t) : rect.CenterZ;
            AddOmni(root, "DistrictLight", new Vector3(x, section.Height - 0.45f, z), accent.Lerp(ColWhite, 0.45f), 1.25f, 7.5f);
            AddBox(root, "DistrictLamp", new Vector3(x, section.Height - 0.10f, z), new Vector3(0.46f, 0.05f, 0.46f), Lit(new Color(0.08f, 0.12f, 0.22f)));
            AddBox(root, "DistrictLampGlow", new Vector3(x, section.Height - 0.13f, z), new Vector3(0.30f, 0.025f, 0.30f), Unshaded(accent));
            if (!PlatformProfile.LowSpec)
            {
                AddCeilingTubeLamp(root, new Vector3(x, section.Height - 0.16f, z), alongZ ? 0.0f : 90.0f, accent, 1.1f);
            }
        }
    }

    private void BuildDistrictRamp(Node3D root, MegaHubSectionSpec ramp)
    {
        MegaHubPocketRect rect = ramp.Rect;
        float rise = ramp.EndFloorY - ramp.FloorY;
        float run = rect.Width;
        float length = Mathf.Sqrt((run * run) + (rise * rise));
        float angle = Mathf.Atan2(rise, run);
        float angleDegrees = Mathf.RadToDeg(angle);
        Color accent = ColAmber;
        Color deck = new(0.10f, 0.14f, 0.23f);
        Color wall = new(0.06f, 0.095f, 0.17f);
        Color ceiling = new(0.03f, 0.045f, 0.10f);
        float topHeight = ramp.EndFloorY + ramp.Height;
        float midY = (ramp.FloorY + ramp.EndFloorY) * 0.5f;

        // Наклонная плита: верхняя грань проходит через линию «подошва → верх», поэтому коллайдер
        // и меш совпадают и игрок поднимается по пандусу без ступенек и телепортов.
        Vector3 deckCenter = new(
            rect.CenterX + (Mathf.Sin(angle) * DistrictRampThickness * 0.5f),
            midY - (Mathf.Cos(angle) * DistrictRampThickness * 0.5f),
            rect.CenterZ);
        AddSolidBox(root, "RampDeck", deckCenter, new Vector3(length, DistrictRampThickness, rect.Depth), Lit(deck, 0.03f), new Vector3(0.0f, 0.0f, angleDegrees));

        // Светящиеся кромки и шевроны вдоль подъёма: читается направление на верхний ярус.
        foreach (float edgeZ in new[] { rect.MinZ + 0.22f, rect.MaxZ - 0.22f })
        {
            AddBox(root, "RampEdgeGlow", new Vector3(rect.CenterX, midY + 0.03f, edgeZ), new Vector3(length - 0.6f, 0.02f, 0.07f), Unshaded(accent), new Vector3(0.0f, 0.0f, angleDegrees));
        }

        for (int i = 0; i < 4; i++)
        {
            float t = (i + 0.5f) / 4.0f;
            float px = rect.MinX + (run * t);
            float py = ramp.FloorY + (rise * t) + 0.035f;
            AddBox(root, "RampChevronA", new Vector3(px, py, rect.CenterZ - 0.34f), new Vector3(0.16f, 0.02f, 0.62f), Unshaded(accent), new Vector3(0.0f, 32.0f, angleDegrees));
            AddBox(root, "RampChevronB", new Vector3(px, py, rect.CenterZ + 0.34f), new Vector3(0.16f, 0.02f, 0.62f), Unshaded(accent), new Vector3(0.0f, -32.0f, angleDegrees));
        }

        // Шахта пандуса: южная стена на всю высоту, северная — только выше потолка нижнего кольца
        // (ниже стену уже построил коридор кольца, поэтому грани не накладываются).
        AddSolidBox(root, "RampWallSouth", new Vector3(rect.CenterX, topHeight * 0.5f, rect.MaxZ), new Vector3(rect.Width, topHeight, MegaCorridorWallThickness), Lit(wall));
        float lowerWallTop = MegaHubDistrictBuilder.CorridorHeightMeters;
        float upperWallHeight = topHeight - lowerWallTop;
        AddSolidBox(root, "RampWallNorth", new Vector3(rect.CenterX, lowerWallTop + (upperWallHeight * 0.5f), rect.MinZ), new Vector3(rect.Width, upperWallHeight, MegaCorridorWallThickness), Lit(wall));
        AddBox(root, "RampCeiling", new Vector3(rect.CenterX, topHeight + 0.12f, rect.CenterZ), new Vector3(rect.Width + 0.5f, 0.24f, rect.Depth + 0.5f), Lit(ceiling));
        AddColliderBox(root, "RampCeilingCollider", new Vector3(rect.CenterX, topHeight + 0.12f, rect.CenterZ), new Vector3(rect.Width + 0.5f, 0.24f, rect.Depth + 0.5f));
        AddBox(root, "RampNorthTrim", new Vector3(rect.CenterX, lowerWallTop + 0.06f, rect.MinZ - 0.17f), new Vector3(rect.Width, 0.10f, 0.06f), Unshaded(accent));
        AddBox(root, "RampSouthRail", new Vector3(rect.CenterX, 1.05f, rect.MaxZ - 0.18f), new Vector3(rect.Width, 0.06f, 0.05f), Unshaded(accent));

        for (int i = 0; i < 3; i++)
        {
            float t = (i + 0.5f) / 3.0f;
            float px = rect.MinX + (run * t);
            float py = ramp.FloorY + (rise * t) + 2.35f;
            AddOmni(root, "RampLight", new Vector3(px, py, rect.CenterZ), accent.Lerp(ColWhite, 0.4f), 1.2f, 7.0f);
            AddBox(root, "RampLamp", new Vector3(px, py + 0.14f, rect.CenterZ), new Vector3(0.34f, 0.05f, 0.34f), Unshaded(accent), new Vector3(0.0f, 0.0f, angleDegrees));
        }

        AddDoorwaySign(root, "RampFootSign", new Vector3(rect.MinX + MegaDoorSignInset, ramp.FloorY + DistrictSignHeight, rect.CenterZ), 90.0f, $"ПАЛУБА {ramp.DeckCode} ↑", accent, 2.2f);
        AddDoorwaySign(root, "RampTopSign", new Vector3(rect.MaxX - MegaDoorSignInset, ramp.EndFloorY + DistrictSignHeight, rect.CenterZ), -90.0f, $"↑ ПАЛУБА {ramp.DeckCode}", accent, 2.2f);
    }

    /// <summary>
    /// Строит лестницу между ярусами: видимые ступени и гладкий наклонный коллайдер, чтобы игрок
    /// поднимался пешком одним непрерывным движением (ступеньки не ловят капсулу).
    /// </summary>
    private void BuildDistrictStairs(Node3D root, MegaHubSectionSpec stairs)
    {
        MegaHubPocketRect rect = stairs.Rect;
        float rise = stairs.EndFloorY - stairs.FloorY;
        float run = rect.Depth;
        float length = Mathf.Sqrt((run * run) + (rise * rise));
        float angle = Mathf.Atan2(rise, run);
        float angleDegrees = -Mathf.RadToDeg(angle);
        float topHeight = rise + stairs.Height;
        Color accent = ColCyanBright;
        Color deck = new(0.10f, 0.14f, 0.23f);
        Color wall = new(0.06f, 0.095f, 0.17f);
        Color ceiling = new(0.03f, 0.045f, 0.10f);
        const float slabThickness = 0.24f;

        // Гладкий коллайдер по линии «низ → верх»: верхняя грань проходит через средину подъёма,
        // поэтому капсула игрока идёт по наклону без ступенек и не застревает на кромках.
        float centerY = (rise * 0.5f) - (Mathf.Cos(angle) * slabThickness * 0.5f);
        AddInclinedCollider(
            root,
            "StairsSlopeCollider",
            new Vector3(rect.CenterX, centerY, rect.CenterZ),
            new Vector3(rect.Width, slabThickness, length),
            new Vector3(angleDegrees, 0.0f, 0.0f));
        AddBox(
            root,
            "StairsSlopeDeck",
            new Vector3(rect.CenterX, centerY - 0.14f, rect.CenterZ),
            new Vector3(rect.Width, 0.04f, length - 0.30f),
            Lit(deck, 0.03f),
            new Vector3(angleDegrees, 0.0f, 0.0f));

        // Видимые ступени: 18 подъёмов по 0.2 м, кромки подсвечены — читается направление наверх.
        const int stepCount = 18;
        float stepDepth = run / stepCount;
        float stepRise = rise / stepCount;
        for (int i = 0; i < stepCount; i++)
        {
            float z = rect.MinZ + (stepDepth * (i + 0.5f));
            float y = stepRise * (i + 1) - 0.04f;
            AddBox(root, "StairStep", new Vector3(rect.CenterX, y, z), new Vector3(rect.Width - 0.12f, 0.05f, stepDepth + 0.02f), Lit(deck.Lerp(ColSteelDark, 0.35f)));
            AddBox(root, "StairStepGlow", new Vector3(rect.CenterX, y + 0.03f, z - (stepDepth * 0.5f) + 0.02f), new Vector3(rect.Width - 0.5f, 0.012f, 0.04f), Unshaded(accent));
        }

        // Стропила и поручни вдоль пролёта.
        foreach (float sideX in new[] { rect.MinX + 0.12f, rect.MaxX - 0.12f })
        {
            AddBox(root, "StairStringer", new Vector3(sideX, rise * 0.5f, rect.CenterZ), new Vector3(0.10f, 0.28f, length), Lit(ColSteelDark), new Vector3(angleDegrees, 0.0f, 0.0f));
            AddBox(root, "StairRail", new Vector3(sideX, rise * 0.5f + 1.02f, rect.CenterZ), new Vector3(0.06f, 0.06f, length), Unshaded(accent), new Vector3(angleDegrees, 0.0f, 0.0f));
        }

        // Стены шахты: бока — на всю высоту; север — только выше потолка площадки лифта (ниже стену
        // уже построила сама площадка), юг — только выше потолка площадки третьего яруса.
        AddSolidBox(root, "StairsWallWest", new Vector3(rect.MinX, topHeight * 0.5f, rect.CenterZ), new Vector3(MegaCorridorWallThickness, topHeight, rect.Depth), Lit(wall));
        AddSolidBox(root, "StairsWallEast", new Vector3(rect.MaxX, topHeight * 0.5f, rect.CenterZ), new Vector3(MegaCorridorWallThickness, topHeight, rect.Depth), Lit(wall));
        float lowerWallTop = MegaHubDistrictBuilder.CorridorHeightMeters;
        AddSolidBox(root, "StairsWallNorth", new Vector3(rect.CenterX, lowerWallTop + ((topHeight - lowerWallTop) * 0.5f), rect.MinZ), new Vector3(rect.Width, topHeight - lowerWallTop, MegaCorridorWallThickness), Lit(wall));
        float upperOpeningTop = rise + stairs.Height;
        if (topHeight > upperOpeningTop + 0.05f)
        {
            AddSolidBox(root, "StairsWallSouth", new Vector3(rect.CenterX, upperOpeningTop + ((topHeight - upperOpeningTop) * 0.5f), rect.MaxZ), new Vector3(rect.Width, topHeight - upperOpeningTop, MegaCorridorWallThickness), Lit(wall));
        }

        AddBox(root, "StairsCeiling", new Vector3(rect.CenterX, topHeight + 0.12f, rect.CenterZ), new Vector3(rect.Width + 0.5f, 0.24f, rect.Depth + 0.5f), Lit(ceiling));
        AddColliderBox(root, "StairsCeilingCollider", new Vector3(rect.CenterX, topHeight + 0.12f, rect.CenterZ), new Vector3(rect.Width + 0.5f, 0.24f, rect.Depth + 0.5f));

        for (int i = 0; i < 3; i++)
        {
            float t = (i + 0.5f) / 3.0f;
            float z = rect.MinZ + (run * t);
            float y = (rise * t) + 2.45f;
            AddOmni(root, "StairsLight", new Vector3(rect.CenterX, y, z), accent.Lerp(ColWhite, 0.45f), 1.15f, 6.5f);
            AddBox(root, "StairsLamp", new Vector3(rect.CenterX, y + 0.16f, z), new Vector3(0.34f, 0.05f, 0.34f), Unshaded(accent), new Vector3(angleDegrees, 0.0f, 0.0f));
        }

        AddDoorwaySign(root, "StairsFootSign", new Vector3(rect.CenterX, DistrictSignHeight, rect.MinZ + MegaDoorSignInset), 180.0f, $"ПАЛУБА {stairs.DeckCode} ↑", accent, 2.4f);
        AddDoorwaySign(root, "StairsTopSign", new Vector3(rect.CenterX, rise + DistrictSignHeight, rect.MaxZ - MegaDoorSignInset), 0.0f, $"↑ ПАЛУБА {stairs.DeckCode}", accent, 2.4f);
    }

    /// <summary>Наклонный коллайдер без меша: гладкая поверхность под визуальными ступенями.</summary>
    private static void AddInclinedCollider(Node3D parent, string name, Vector3 position, Vector3 size, Vector3 rotationDegrees)
    {
        var body = new StaticBody3D
        {
            Name = name,
            Position = position,
            RotationDegrees = rotationDegrees,
            CollisionLayer = 1u,
            CollisionMask = 0u,
        };
        parent.AddChild(body);
        body.AddChild(new CollisionShape3D { Name = "Shape", Shape = new BoxShape3D { Size = size } });
    }

    private void BuildDistrictRoom(MegaHubDistrictRoom room)
    {
        if (_megaDistrictRoot == null)
        {
            return;
        }

        string zoneTitle = $"ОТСЕК {room.Code} · {Shorten(room.SignText, 30)}";
        var shell = new MegaAnnexRoom(
            room.ZoneId,
            zoneTitle,
            $"MegaDistrictRoom_{room.SiteId}",
            room.Rect,
            room.DoorSide,
            0.0f,
            room.DoorCenter,
            room.DoorWidth,
            room.DoorHeight,
            room.FloorY,
            room.Height,
            room.Code,
            room.SignText,
            DistrictRoomLabelLine(room),
            room.LightColor,
            room.LightLevelPercent,
            room.IsSecret,
            room.SeedSalt);
        BuildMegaAnnexRoom(_megaDistrictRoot, shell);
        _megaAnnexZones.Add(new RoomZone(
            room.ZoneId,
            zoneTitle,
            room.Rect.MinX,
            room.Rect.MaxX,
            room.Rect.MinZ,
            room.Rect.MaxZ,
            room.Level > 0 ? room.FloorY - 0.4f : -50.0f,
            room.Level > 0 ? room.FloorY + room.Height : 50.0f));

        RegisterMegaInteractable(new HubInteractable
        {
            Id = MegaPocketInteractablePrefix + room.Code,
            Kind = HubInteractableKind.MegaTerminal,
            Label = $"Терминал отсека {room.Code} · {Shorten(room.SignText, 22)}",
            Position = MegaConsoleInteractPoint(shell),
            Radius = 1.9f,
        });
    }

    private static string DistrictRoomLabelLine(MegaHubDistrictRoom room)
    {
        string line = $"ПАЛУБА {room.DeckCode} · ЯРУС {room.Level + 1}";
        if (!string.IsNullOrEmpty(room.ServiceLabel))
        {
            line += $" · {room.ServiceLabel.ToUpperInvariant()}";
        }

        if (room.IsSecret)
        {
            line += " · ТАЙНО";
        }

        return line;
    }

    /// <summary>Строит навигационные вывески перекрёстков, пандуса и галереи из плана района.</summary>
    private void BuildDistrictRouteSigns(MegaHubDistrictPlan district)
    {
        if (_megaDistrictRoot == null)
        {
            return;
        }

        for (int i = 0; i < district.Signs.Count; i++)
        {
            MegaHubWayfindingSign sign = district.Signs[i];
            if (!sign.SignId.StartsWith("route_", StringComparison.Ordinal))
            {
                // Вывески у дверей комнат строит сама оболочка комнаты (та же позиция и текст кода).
                continue;
            }

            MegaHubSectionSpec? section = district.FindSection(sign.SectionId);
            float width = section != null
                ? Mathf.Clamp(Mathf.Min(section.Rect.Width, section.Rect.Depth) - 0.5f, 1.0f, 3.4f)
                : 2.4f;
            Color accent = sign.Level > 0 ? ColCyanBright : ColAmber;
            var root = new Node3D
            {
                Name = $"MegaWayfinding_{sign.SignId}",
                Position = new Vector3(sign.X, sign.Y, sign.Z),
                RotationDegrees = new Vector3(0.0f, sign.YawDegrees, 0.0f),
            };
            _megaDistrictRoot.AddChild(root);
            AddBox(root, "Plate", Vector3.Zero, new Vector3(width, 0.5f, 0.06f), Lit(new Color(0.025f, 0.045f, 0.10f)));
            AddBox(root, "PlateTop", new Vector3(0.0f, 0.265f, 0.005f), new Vector3(width, 0.035f, 0.05f), Unshaded(accent));
            AddBox(root, "PlateBottom", new Vector3(0.0f, -0.265f, 0.005f), new Vector3(width, 0.035f, 0.05f), Unshaded(accent));
            float pixel = Mathf.Clamp((width - 0.24f) / Mathf.Max(1, sign.Text.Length * 18.7f), 0.0013f, 0.0034f);
            AddLabel(root, "Label", new Vector3(0.0f, 0.0f, 0.045f), sign.Text, 34, pixel, accent.Lerp(ColWhite, 0.4f), HorizontalAlignment.Center, 0.0f);

            // Подвес к потолку секции, если вывеска ниже потолка (у пандуса потолок выше и знак висит в шахте).
            float ceilingY = section != null ? section.FloorY + section.Height : sign.Y + 0.3f;
            float hanger = ceilingY - (sign.Y + 0.25f);
            if (hanger > 0.05f)
            {
                AddBox(root, "Hanger", new Vector3(0.0f, 0.25f + (hanger * 0.5f), 0.0f), new Vector3(0.04f, hanger, 0.04f), Lit(ColSteelDark));
            }
        }

        // Указатели у ворот в legacy-комнаты: видно из кольца, куда ведёт проём.
        AddDoorwaySign(FindDistrictSectionRoot("gate_west") ?? _megaDistrictRoot, "GateWestSign", new Vector3(-16.0f - MegaDoorSignInset, DistrictSignHeight, -2.7f), -90.0f, "← КАНЦЕЛЯРИЯ", ColAmber, 2.0f);
        AddDoorwaySign(FindDistrictSectionRoot("gate_east") ?? _megaDistrictRoot, "GateEastSign", new Vector3(18.2f + MegaDoorSignInset, DistrictSignHeight, 8.9f), 90.0f, "КУБРИК →", ColAmber, 2.0f);
    }

    private Node3D? FindDistrictSectionRoot(string sectionId)
    {
        return _megaDistrictRoot?.GetNodeOrNull<Node3D>($"MegaRoute_{sectionId}");
    }

    /// <summary>
    /// Строит справочники района у трёх входов (западное кольцо, восточное кольцо, верхняя галерея):
    /// терминал-стойка со списком комнат своей ветки и интерактивная точка <c>mega_directory_route:&lt;route&gt;</c>.
    /// </summary>
    private void BuildDistrictDirectoryBoards(MegaHubDistrictPlan district)
    {
        if (_megaDistrictRoot == null)
        {
            return;
        }

        BuildDistrictDirectoryBoard(district, "ring_west", "СПРАВОЧНИК · ЗАПАД", new Vector3(-19.25f, 0.0f, 0.4f), -90.0f, new Vector3(-19.85f, 0.0f, 0.4f), ColAmber);
        BuildDistrictDirectoryBoard(district, "ring_east", "СПРАВОЧНИК · ВОСТОК", new Vector3(23.0f, 0.0f, 4.4f), -90.0f, new Vector3(22.4f, 0.0f, 4.4f), ColCyanBright);
        BuildDistrictDirectoryBoard(district, "gallery", "СПРАВОЧНИК · ГАЛЕРЕЯ", new Vector3(20.38f, MegaHubDistrictBuilder.LevelHeightMeters, 20.5f), -90.0f, new Vector3(19.78f, MegaHubDistrictBuilder.LevelHeightMeters, 20.5f), ColCyanBright);
    }

    private void BuildDistrictDirectoryBoard(
        MegaHubDistrictPlan district,
        string route,
        string title,
        Vector3 position,
        float yawDegrees,
        Vector3 interactPoint,
        Color accent)
    {
        if (_megaDistrictRoot == null)
        {
            return;
        }

        var root = new Node3D
        {
            Name = $"MegaDirectory_{route}",
            Position = position,
            RotationDegrees = new Vector3(0.0f, yawDegrees, 0.0f),
        };
        _megaDistrictRoot.AddChild(root);
        AddBox(root, "Base", new Vector3(0.0f, 0.06f, 0.0f), new Vector3(0.72f, 0.12f, 0.52f), Lit(ColSteelDark));
        AddBox(root, "Body", new Vector3(0.0f, 0.62f, 0.0f), new Vector3(0.56f, 1.12f, 0.36f), Lit(new Color(0.08f, 0.12f, 0.21f)));
        AddBox(root, "Head", new Vector3(0.0f, 1.55f, 0.0f), new Vector3(1.02f, 0.74f, 0.30f), Lit(new Color(0.05f, 0.08f, 0.16f)));
        AddBox(root, "HeadTop", new Vector3(0.0f, 1.94f, 0.0f), new Vector3(1.08f, 0.05f, 0.34f), Lit(ColSteel));
        AddBox(root, "Screen", new Vector3(0.0f, 1.55f, 0.16f), new Vector3(0.90f, 0.58f, 0.03f), Unshaded(new Color(0.02f, 0.10f, 0.12f)));
        AddLabel(root, "Title", new Vector3(0.0f, 1.78f, 0.185f), title, 24, 0.0030f, accent, HorizontalAlignment.Center, 0.88f);
        AddLabel(root, "Lines", new Vector3(0.0f, 1.44f, 0.185f), DistrictDirectoryLines(district, route, 4), 24, 0.0027f, accent.Lerp(ColWhite, 0.35f), HorizontalAlignment.Center, 0.88f);
        AddBox(root, "LedA", new Vector3(-0.34f, 0.92f, 0.19f), new Vector3(0.06f, 0.03f, 0.02f), Unshaded(accent));
        AddBox(root, "LedB", new Vector3(-0.24f, 0.92f, 0.19f), new Vector3(0.06f, 0.03f, 0.02f), Unshaded(ColCyanBright));
        AddColliderBox(root, "Collider", new Vector3(0.0f, 0.9f, 0.0f), new Vector3(0.62f, 1.8f, 0.42f));
        AddOmni(root, "DirectoryGlow", new Vector3(0.0f, 1.55f, 0.55f), accent.Lerp(ColCyanBright, 0.5f), 0.45f, 2.8f);

        RegisterMegaInteractable(new HubInteractable
        {
            Id = MegaDistrictDirectoryPrefix + route,
            Kind = HubInteractableKind.MegaTerminal,
            Label = $"Справочник района · {title}",
            Position = interactPoint,
            Radius = 2.0f,
        });
    }

    private static string DistrictDirectoryLines(MegaHubDistrictPlan district, string route, int maxLines)
    {
        int total = 0;
        for (int i = 0; i < district.Rooms.Count; i++)
        {
            if (string.Equals(district.Rooms[i].CorridorId, route, StringComparison.Ordinal))
            {
                total++;
            }
        }

        if (total == 0)
        {
            return "НЕТ ОТСЕКОВ";
        }

        int shown = 0;
        string text = string.Empty;
        for (int i = 0; i < district.Rooms.Count && shown < maxLines; i++)
        {
            MegaHubDistrictRoom room = district.Rooms[i];
            if (!string.Equals(room.CorridorId, route, StringComparison.Ordinal))
            {
                continue;
            }

            if (shown == maxLines - 1 && total > maxLines)
            {
                text += $"+{total - shown} ЕЩЁ";
                break;
            }

            if (shown > 0)
            {
                text += "\n";
            }

            text += $"{room.Code} · {Shorten(room.Name, 14)}";
            shown++;
        }

        return text;
    }

    private static WallOpening[] DistrictWallOpenings(IReadOnlyList<MegaHubWallOpening> openings, MegaHubPocketSide side)
    {
        int count = 0;
        for (int i = 0; i < openings.Count; i++)
        {
            if (openings[i].Side == side)
            {
                count++;
            }
        }

        if (count == 0)
        {
            return Array.Empty<WallOpening>();
        }

        var result = new WallOpening[count];
        int index = 0;
        for (int i = 0; i < openings.Count; i++)
        {
            MegaHubWallOpening opening = openings[i];
            if (opening.Side == side)
            {
                result[index++] = new WallOpening(opening.Min, opening.Max, opening.Bottom, opening.Top);
            }
        }

        return result;
    }
}
