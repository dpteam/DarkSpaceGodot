using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DarkSpace.Core.Station.Mega;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Схема хаба «как построено»: связность плана, реальные проёмы, отсутствие двойных стен и
/// тупиков, детерминизм и пеший проход капсулой по ключевым маршрутам (headless-регрессия).
/// </summary>
public class HubAsBuiltSchemeTests
{
    private const ulong BaseWorld = 0x51A7UL;

    private static MegaStationPlan Generate(int i, MegaStationTier tier = MegaStationTier.Grand)
    {
        ulong world = BaseWorld + ((ulong)i * 7919UL);
        return MegaStationGenerator.Generate(new MegaStationRequest
        {
            WorldSeed = world,
            GalaxyIndex = i % 4,
            SystemIndex = (i * 13) % 4096,
            StationIndex = i % 7,
            Tier = tier,
        });
    }

    private static HubAsBuiltScheme Scheme(int seed)
    {
        MegaStationPlan plan = Generate(seed);
        MegaHubLayout pockets = MegaHubLayoutBuilder.Build(plan);
        MegaHubDistrictPlan district = MegaHubDistrictBuilder.Build(plan);
        return HubAsBuiltSchemeBuilder.Build(plan, pockets, district);
    }

    private static string Fingerprint(HubAsBuiltScheme scheme)
    {
        var sb = new StringBuilder(16384);
        sb.Append(scheme.EntryAreaId).Append('|').Append(scheme.LevelCount).Append('|')
            .Append(scheme.Bounds.MinX).Append(',').Append(scheme.Bounds.MaxX).Append(',')
            .Append(scheme.Bounds.MinZ).Append(',').Append(scheme.Bounds.MaxZ).Append('\n');
        foreach (HubAreaSpec area in scheme.Areas)
        {
            sb.Append(area.Index).Append('|').Append(area.AreaId).Append('|').Append(area.ZoneId).Append('|')
                .Append(area.Code).Append('|').Append(area.Title).Append('|').Append(area.Kind).Append('|')
                .Append(area.Rect.MinX).Append(',').Append(area.Rect.MaxX).Append(',')
                .Append(area.Rect.MinZ).Append(',').Append(area.Rect.MaxZ).Append('|')
                .Append(area.Level).Append('|').Append(area.FloorY).Append('|').Append(area.HeightMeters)
                .Append('|').Append(area.IsSecret).Append('|').Append(area.MegaRoomId).Append('|')
                .Append(area.AnchorValue).Append('|').Append(area.AnchorStableKey).Append('|')
                .Append(area.DeckCode).Append('|').Append(area.ServiceLabel).Append('|').Append(area.MeshUnits)
                .Append('\n');
        }

        foreach (HubPassageSpec passage in scheme.Passages)
        {
            sb.Append(passage.Index).Append('|').Append(passage.PassageId).Append('|')
                .Append(passage.FromAreaId).Append('|').Append(passage.ToAreaId).Append('|')
                .Append(passage.FromSide).Append('|').Append(passage.ToSide).Append('|')
                .Append(passage.CenterX).Append(',').Append(passage.CenterZ).Append('|')
                .Append(passage.Width).Append('|').Append(passage.Height).Append('|')
                .Append(passage.FloorY).Append('|').Append(passage.Kind).Append('\n');
        }

        return sb.ToString();
    }

    [Fact]
    public void Scheme_IsDeterministicAndCoversHallCorridorsPocketsAndDistrict()
    {
        MegaStationPlan plan = Generate(201);
        MegaHubLayout pockets = MegaHubLayoutBuilder.Build(plan);
        MegaHubDistrictPlan district = MegaHubDistrictBuilder.Build(plan);
        HubAsBuiltScheme first = HubAsBuiltSchemeBuilder.Build(plan, pockets, district);
        HubAsBuiltScheme second = HubAsBuiltSchemeBuilder.Build(plan, pockets, district);

        Assert.Equal(Fingerprint(first), Fingerprint(second));
        Assert.Equal(11, first.LegacyAreaCount);
        Assert.Equal(11, HubLegacyLayout.Areas.Count);
        Assert.Equal(10, HubLegacyLayout.Doors.Count);

        // Зоны: legacy-хаб + отсеки у коридоров + секции района + комнаты района.
        Assert.Equal(
            11 + pockets.PocketCount + district.Sections.Count + district.Rooms.Count,
            first.Areas.Count);

        // Проёмы: двери legacy + двери отсеков + связи района (проходы, ворота, пандус, двери комнат).
        Assert.Equal(
            10 + pockets.PocketCount + district.Links.Count,
            first.Passages.Count);

        Assert.All(first.Areas, area => Assert.False(string.IsNullOrWhiteSpace(area.AreaId)));
        Assert.Equal(first.Areas.Count, first.Areas.Select(area => area.AreaId).Distinct().Count());
        Assert.Equal(first.Areas.Count, first.Areas.Select(area => area.ZoneId).Distinct().Count());
        Assert.True(first.RoomCount >= district.RoomCount);
        Assert.Equal(2, first.LevelCount);
    }

    [Fact]
    public void Scheme_EveryAreaIsReachableFromTheHallByRealPassages()
    {
        HubAsBuiltScheme scheme = Scheme(202);

        Assert.True(scheme.IsConnectedFrom(scheme.EntryAreaId));
        Assert.True(scheme.IsConnectedFrom("mission_office"));
        Assert.True(scheme.IsConnectedFrom("crew_quarters"));
        Assert.False(scheme.IsConnectedFrom("nowhere_at_all"));

        Assert.Empty(scheme.FindIsolatedAreas());
        Assert.Empty(scheme.FindCorridorDeadEnds());
        Assert.Empty(scheme.FindDuplicatePassages());
        Assert.Empty(scheme.FindInvalidPassages());
        Assert.Empty(scheme.FindOverlappingAreas());

        // Из зала пешком достижимы канцелярия, буфет, храм, шлюз, кубрик и все комнаты района.
        foreach (HubAreaSpec area in scheme.Areas)
        {
            List<string> route = scheme.Route(scheme.EntryAreaId, area.AreaId);
            Assert.NotEmpty(route);
            Assert.Equal(scheme.EntryAreaId, route[0]);
            Assert.Equal(area.AreaId, route[^1]);
            Assert.Equal(route.Count - 1, route.Distinct().Count() - 1);
        }
    }

    [Fact]
    public void Scheme_KeyServiceRoomsAreWiredIntoTheHallThroughCorridors()
    {
        HubAsBuiltScheme scheme = Scheme(203);

        Assert.Equal(new[] { "concourse", "corridor_west", "mission_office" },
            scheme.Route("concourse", "mission_office"));
        Assert.Equal(new[] { "concourse", "corridor_bar", "bar" },
            scheme.Route("concourse", "bar"));
        Assert.Equal(new[] { "concourse", "corridor_chapel", "chapel" },
            scheme.Route("concourse", "chapel"));
        Assert.Equal(new[] { "concourse", "corridor_east", "gate_hall" },
            scheme.Route("concourse", "gate_hall"));
        Assert.Equal(
            new[] { "concourse", "corridor_east", "gate_hall", "corridor_crew", "crew_quarters" },
            scheme.Route("concourse", "crew_quarters"));

        // У зала пять проёмов (четыре коридора и окно-стена не считаются) — все реальные проходы.
        Assert.Equal(4, scheme.NeighbourAreas("concourse").Count);

        // Каждая legacy-комната входит в схему со своими якорями/палубой.
        Assert.All(scheme.Areas.Where(area => area.IsLegacy), area =>
        {
            Assert.Equal(-1, area.MegaRoomId);
            Assert.Equal(0, area.MeshUnits);
            Assert.True(area.HeightMeters >= 2.6f);
            Assert.False(area.IsSecret);
        });
    }

    [Fact]
    public void Scheme_LegacyDoorsMatchTheWallOpeningsOfTheScene()
    {
        // Схема обязана повторять геометрию сцены: каждая дверь — это тот же WallOpening, который
        // строит StationHubView. Иначе карта и маршрут разойдутся с тем, что видит игрок.
        string worldSource = ReadSource("src/Gameplay/Station/StationHubView.World.cs")
            + ReadSource("src/Gameplay/Station/StationHubView.Rooms.cs");

        foreach (HubLegacyDoorSpec door in HubLegacyLayout.Doors)
        {
            float min;
            float max;
            if (door.SideA is MegaHubPocketSide.East or MegaHubPocketSide.West)
            {
                min = door.CenterZ - (door.Width * 0.5f);
                max = door.CenterZ + (door.Width * 0.5f);
            }
            else
            {
                min = door.CenterX - (door.Width * 0.5f);
                max = door.CenterX + (door.Width * 0.5f);
            }

            string expected = "new WallOpening(" + Format(min) + "f, " + Format(max) + "f";
            Assert.True(
                worldSource.Contains(expected, StringComparison.Ordinal),
                $"{door.PassageId}: в геометрии нет проёма {expected}");
        }

        // Координаты зон совпадают с таблицей, по которой район проверяет отсутствие наложений.
        Assert.Equal(MegaHubDistrictBuilder.LegacyZoneRects.Count, HubLegacyLayout.Areas.Count);
        for (int i = 0; i < HubLegacyLayout.Areas.Count; i++)
        {
            Assert.Equal(MegaHubDistrictBuilder.LegacyZoneRects[i], HubLegacyLayout.Areas[i].Rect);
        }
    }

    [Fact]
    public void Capsule_WalksTheKeyRoutesHeadlessWithoutLeavingTheGeometry()
    {
        HubAsBuiltScheme scheme = Scheme(204);
        string[] targets =
        {
            "mission_office", "bar", "chapel", "gate_hall", "crew_quarters",
        };

        foreach (string target in targets)
        {
            HubCapsuleWalkResult result = HubCapsuleWalk.Simulate(scheme, "concourse", target);
            Assert.True(result.Success, target + ": " + result.FailureReason);
            List<string> route = scheme.Route("concourse", target);
            Assert.Equal(route.Count, result.Steps.Count);
            Assert.Equal(target, result.Steps[^1].AreaId);
            Assert.All(result.Steps, step => Assert.InRange(step.Level, 0, 1));
        }
    }

    [Fact]
    public void Capsule_WalksIntoEveryPocketAndDistrictRoomIncludingUpperGallery()
    {
        HubAsBuiltScheme scheme = Scheme(205);
        int visitedRooms = 0;
        foreach (HubAreaSpec area in scheme.Areas)
        {
            if (area.Kind != HubAreaKind.Room)
            {
                continue;
            }

            HubCapsuleWalkResult result = HubCapsuleWalk.Simulate(scheme, "concourse", area.AreaId);
            Assert.True(result.Success, area.AreaId + ": " + result.FailureReason);
            visitedRooms++;
        }

        Assert.True(visitedRooms >= 20, $"комнат района и отсеков слишком мало: {visitedRooms}");

        // Верхняя галерея достижима только по пандусу: маршрут обязан пройти через ramp_up.
        HubAreaSpec galleryRoom = scheme.Areas.First(area => area.Kind == HubAreaKind.Room && area.Level > 0);
        List<string> route = scheme.Route("concourse", galleryRoom.AreaId);
        Assert.Contains(route, id => id.Contains("ramp_up", StringComparison.Ordinal));
        Assert.Contains(HubPassageKind.Ramp, scheme.Passages.Select(passage => passage.Kind));
        Assert.True(HubCapsuleWalk.Simulate(scheme, "concourse", galleryRoom.AreaId).Success);
    }

    [Fact]
    public void Capsule_StopsWhenADoorwayIsTooNarrowForThePlayer()
    {
        // Проём уже капсулы — это реальный баг геометрии. Схема обязана такое ловить, а не молча
        // строить маршрут через «щель»: собираем схему с зауженной дверью вручную.
        HubAsBuiltScheme source = Scheme(206);
        var passages = new List<HubPassageSpec>();
        foreach (HubPassageSpec passage in source.Passages)
        {
            passages.Add(string.Equals(passage.PassageId, "door_bar", StringComparison.Ordinal)
                ? passage with { Width = 0.4f }
                : passage);
        }

        var narrowed = new HubAsBuiltScheme
        {
            EntryAreaId = source.EntryAreaId,
            Areas = source.Areas,
            Passages = passages,
            Bounds = source.Bounds,
            LevelCount = source.LevelCount,
        };

        HubCapsuleWalkResult result = HubCapsuleWalk.Simulate(narrowed, "concourse", "bar");
        Assert.False(result.Success);
        Assert.Contains("door_bar", result.FailureReason, StringComparison.Ordinal);

        // Капсула доходит до коридора и останавливается перед узкой дверью — не «просачивается».
        Assert.Equal("corridor_bar", result.Steps[^1].AreaId);
        Assert.Empty(HubCapsuleWalk.Simulate(narrowed, "concourse", "nowhere").Steps);
    }

    [Fact]
    public void Scheme_MapsHubZonesToAreasForThePlayerMarker()
    {
        HubAsBuiltScheme scheme = Scheme(207);

        foreach (HubLegacyAreaSpec legacy in HubLegacyLayout.Areas)
        {
            HubAreaSpec? area = scheme.FindAreaByZone(legacy.AreaId);
            Assert.NotNull(area);
            Assert.Equal(legacy.Rect, area!.Rect);
            Assert.True(area.IsLegacy);
        }

        HubAreaSpec? hall = scheme.FindAreaByZone("concourse");
        Assert.NotNull(hall);
        Assert.Equal(hall!.Index, scheme.AreaIndexAt(hall.CenterX, hall.CenterZ, 0));
        Assert.Equal(-1, scheme.AreaIndexAt(-40.0f, -40.0f, 0));

        var megaCodes = new HashSet<string>(StringComparer.Ordinal);
        foreach (HubAreaSpec area in scheme.Areas.Where(area => !area.IsLegacy && area.Kind == HubAreaKind.Room))
        {
            Assert.True(megaCodes.Add(area.Code), "код комнаты повторяется: " + area.Code);
            Assert.Equal(area.ZoneId, "mega:" + area.Code);
            Assert.NotNull(scheme.FindAreaByZone(area.ZoneId));
            if (area.AnchorStableKey.Length > 0)
            {
                Assert.NotEqual(0UL, area.AnchorValue);
            }
        }
    }

    [Fact]
    public void Scheme_StaysWithinLowSpecBudgetAndReportsRealPassageSizes()
    {
        HubAsBuiltScheme scheme = Scheme(208);
        Assert.True(scheme.IsWithinLowSpecBudget);
        Assert.All(scheme.Areas, area =>
        {
            int limit = area.Kind == HubAreaKind.Room
                ? MegaHubDistrictBuilder.LowSpecMaxMeshUnitsPerRoom
                : HubAsBuiltScheme.MaxSectionMeshUnits;
            Assert.InRange(area.MeshUnits, 0, limit);
            Assert.True(area.HeightMeters >= 2.6f);
            Assert.True(area.Rect.IsValid());
        });

        // Каждый проём выше капсулы и не уже двух капсул с зазором: игрок проходит без прыжков.
        float needed = (HubCapsuleWalk.CapsuleRadiusMeters * 2.0f) + HubCapsuleWalk.ClearanceMeters;
        Assert.All(scheme.Passages, passage =>
        {
            Assert.True(passage.Width >= needed, passage.PassageId);
            Assert.True(passage.Height >= HubCapsuleWalk.CapsuleHeightMeters, passage.PassageId);
            Assert.InRange(passage.FloorY, 0.0f, MegaHubDistrictBuilder.LevelHeightMeters);
        });

        Assert.Equal(scheme.DoorCount, scheme.Passages.Count(passage =>
            passage.Kind is HubPassageKind.Door or HubPassageKind.Gate));
    }

    [Fact]
    public void Scheme_SeedsStayConnectedAcrossTiers()
    {
        foreach (MegaStationTier tier in new[]
                 {
                     MegaStationTier.Outpost, MegaStationTier.Standard, MegaStationTier.Grand,
                     MegaStationTier.Megastructure,
                 })
        {
            for (int seed = 0; seed < 4; seed++)
            {
                MegaStationPlan plan = Generate(210 + seed, tier);
                MegaHubLayout pockets = MegaHubLayoutBuilder.Build(plan);
                MegaHubDistrictPlan district = MegaHubDistrictBuilder.Build(plan);
                HubAsBuiltScheme scheme = HubAsBuiltSchemeBuilder.Build(plan, pockets, district);

                Assert.True(scheme.IsConnectedFrom("concourse"), $"{tier} seed {seed}: район не связан с залом");
                Assert.Empty(scheme.FindInvalidPassages());
                Assert.Empty(scheme.FindOverlappingAreas());
                Assert.Empty(scheme.FindIsolatedAreas());
                Assert.Empty(scheme.FindCorridorDeadEnds());

                foreach (HubAreaSpec area in scheme.Areas.Where(area => area.Kind == HubAreaKind.Room))
                {
                    Assert.True(
                        HubCapsuleWalk.Simulate(scheme, "concourse", area.AreaId).Success,
                        $"{tier} seed {seed}: {area.AreaId}");
                }
            }
        }
    }

    [Fact]
    public void Capsule_UsesTheSameSizeAsTheHubPlayerBody()
    {
        // Схема обязана мерить проёмы той же капсулой, что ходит по сцене, иначе проверка
        // «проходимо» разойдётся с игрой (радиус/высота задаются в StationHubView.Player.cs).
        string player = ReadSource("src/Gameplay/Station/StationHubView.Player.cs");
        Assert.Contains("private const float PlayerRadius = 0.30f;", player, StringComparison.Ordinal);
        Assert.Contains("private const float PlayerHeight = 1.05f;", player, StringComparison.Ordinal);
        Assert.Equal(0.30f, HubCapsuleWalk.CapsuleRadiusMeters, 3);
        Assert.Equal(1.05f, HubCapsuleWalk.CapsuleHeightMeters, 3);
        Assert.True(HubCapsuleWalk.ClearanceMeters > 0f);

        // Самый узкий реальный проём — дверь отсека/района 1.2 м: капсула проходит с двух сторон.
        HubAsBuiltScheme scheme = Scheme(209);
        float minWidth = scheme.Passages.Min(passage => passage.Width);
        Assert.True(minWidth >= (HubCapsuleWalk.CapsuleRadiusMeters * 2f) + HubCapsuleWalk.ClearanceMeters);
    }

    private static string Format(float value) => value.ToString("0.0#", CultureInfo.InvariantCulture);

    private static string ReadSource(string relativePath)
    {
        string repoRoot = FindRepoRoot();
        string path = Path.Combine(repoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), "Не найден файл: " + path);
        return File.ReadAllText(path);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "src", "Core", "Social", "DrawingBoard")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория от " + AppContext.BaseDirectory);
    }
}