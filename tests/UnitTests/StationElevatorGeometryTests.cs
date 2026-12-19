using System;
using System.Collections.Generic;
using DarkSpace.Core.Station.Elevator;
using DarkSpace.Core.Station.Mega;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Геометрия лифта станции: оболочка шахты без щелей между палубами, замкнутая оболочка кабины,
/// створки, перекрывающие проём, и ход кабины без задевания стен (issue «пробелы в обшивке»).
/// </summary>
public class StationElevatorGeometryTests
{
    private const ulong BaseWorld = 0xE1E7UL;

    private static StationElevatorPlan Elevator(int i, MegaStationTier tier = MegaStationTier.Grand)
    {
        ulong world = BaseWorld + ((ulong)i * 4159UL);
        MegaStationPlan plan = MegaStationGenerator.Generate(new MegaStationRequest
        {
            WorldSeed = world,
            GalaxyIndex = i % 4,
            SystemIndex = (i * 17) % 4096,
            StationIndex = i % 7,
            Tier = tier,
        });
        return StationElevatorPlanner.Build(plan, MegaStationSeamlessBinding.Create(plan));
    }

    [Fact]
    public void Geometry_ShaftEastPlaneHasNoGapsOutsideDoorOpenings()
    {
        for (int i = 0; i < 4; i++)
        {
            StationElevatorGeometry geometry = StationElevatorGeometry.Build(Elevator(700 + i));
            const float step = 0.02f;
            for (float y = geometry.BottomY + (step * 0.5f); y < geometry.TopY; y += step)
            {
                for (float z = StationElevatorGeometry.ShaftMinZ + (step * 0.5f); z < StationElevatorGeometry.ShaftMaxZ; z += step)
                {
                    bool covered = geometry.IsEastPlaneCovered(y, z);
                    bool opening = geometry.IsInDoorOpening(y, z);
                    Assert.True(covered || opening, $"щель в обшивке шахты: y={y:0.000} z={z:0.000} (палубы {geometry.DeckCount})");
                }
            }
        }
    }

    [Fact]
    public void Geometry_SealSpansAndLandingSpansTileTheWholeShaft()
    {
        StationElevatorGeometry geometry = StationElevatorGeometry.Build(Elevator(11, MegaStationTier.Megastructure));
        var spans = new List<ElevatorSealSpan>(geometry.SealSpans);
        spans.AddRange(geometry.LandingSpans);
        spans.Sort((a, b) => a.MinY.CompareTo(b.MinY));

        float cursor = geometry.BottomY;
        foreach (ElevatorSealSpan span in spans)
        {
            Assert.True(span.Height > 0.0f, "пустая полоса обшивки");
            Assert.True(span.MinY <= cursor + StationElevatorGeometry.SealEpsilon, $"разрыв обшивки на {span.MinY:0.000} м");
            cursor = Math.Max(cursor, span.MaxY);
        }

        Assert.True(Math.Abs(cursor - geometry.TopY) <= StationElevatorGeometry.SealEpsilon);
        Assert.Equal(geometry.DeckCount + 1, geometry.SealSpans.Count);
        Assert.Equal(geometry.DeckCount, geometry.LandingSpans.Count);
    }

    [Fact]
    public void Geometry_CabinShellIsWatertightAroundInterior()
    {
        StationElevatorGeometry geometry = StationElevatorGeometry.Build(Elevator(21));
        const float step = 0.05f;
        float innerX = StationElevatorGeometry.InteriorHalfWidth;
        float innerZ = StationElevatorGeometry.InteriorHalfDepth;
        float height = StationElevatorGeometry.CabinHeight;

        // Пол и потолок: оболочка есть на всей площади кабины.
        for (float x = -innerX; x <= innerX; x += step)
        {
            for (float z = -innerZ; z <= innerZ; z += step)
            {
                Assert.True(geometry.IsCabinShellAt(x, -0.02f, z), $"щель в полу кабины x={x:0.00} z={z:0.00}");
                Assert.True(geometry.IsCabinShellAt(x, height + 0.02f, z), $"щель в потолке кабины x={x:0.00} z={z:0.00}");
            }
        }

        // Боковые стены: кроме проёма дверей на востоке — там створки.
        for (float y = 0.05f; y <= height; y += step)
        {
            for (float z = -innerZ; z <= innerZ; z += step)
            {
                Assert.True(geometry.IsCabinShellAt(-innerX - 0.02f, y, z), $"щель в западной стене y={y:0.00} z={z:0.00}");
                Assert.True(geometry.IsCabinShellAt(innerX + 0.02f, y, z) || StationElevatorGeometry.IsDoorwayHole(y, z), $"щель в восточной стене y={y:0.00} z={z:0.00}");
            }

            for (float x = -innerX; x <= innerX; x += step)
            {
                Assert.True(geometry.IsCabinShellAt(x, y, -innerZ - 0.02f), $"щель в северной стене y={y:0.00} x={x:0.00}");
                Assert.True(geometry.IsCabinShellAt(x, y, innerZ + 0.02f), $"щель в южной стене y={y:0.00} x={x:0.00}");
            }
        }
    }

    [Fact]
    public void Geometry_CabinDoorPanelsSealAndOpenTheDoorway()
    {
        const float halfWidth = StationElevatorGeometry.DoorWidth * 0.5f;
        Assert.True(StationElevatorGeometry.IsDoorwaySealed(0.0));

        for (float y = 0.05f; y <= StationElevatorGeometry.DoorHeight; y += 0.1f)
        {
            for (float z = -halfWidth; z <= halfWidth; z += 0.05f)
            {
                Assert.True(
                    StationElevatorGeometry.DoorPanelsCoverOpening(0.0, y, z),
                    $"закрытые створки не перекрывают проём y={y:0.00} z={z:0.00}");
            }
        }

        // Полное открытие: створки уходят за стойки, проём свободен по всей ширине.
        Assert.Equal(StationElevatorGeometry.DoorWidth, StationElevatorGeometry.DoorApertureWidth(1.0), 4);
        Assert.False(StationElevatorGeometry.DoorPanelsCoverOpening(1.0, 1.0f, 0.0f));
        Assert.False(StationElevatorGeometry.DoorPanelsCoverOpening(1.0, 1.0f, halfWidth - 0.05f));

        // Створки в открытом положении не выходят за стенки шахты.
        Assert.True(StationElevatorGeometry.DoorPanelWidth + StationElevatorGeometry.DoorPanelTravel
            <= (StationElevatorGeometry.ShaftMaxZ - StationElevatorGeometry.ShaftMinZ) * 0.5f + StationElevatorGeometry.SealEpsilon);
    }

    [Fact]
    public void Geometry_CarStaysInsideShaftForWholeTravel()
    {
        StationElevatorPlan plan = Elevator(31, MegaStationTier.Megastructure);
        StationElevatorGeometry geometry = StationElevatorGeometry.Build(plan);
        float firstFloor = (float)plan.Decks[0].FloorY;
        float topFloor = (float)plan.TopFloorY;
        for (float carY = firstFloor; carY <= topFloor; carY += 0.05f)
        {
            Assert.True(geometry.IsCarInsideShaft(carY), $"кабина задевает шахту на {carY:0.00} м (зазор {geometry.CarClearance(carY):0.000})");
            Assert.True(geometry.CarClearance(carY) > 0.0f);
        }

        Assert.True(geometry.CarClearance(topFloor) > 0.0f);

        // Пол кабины доходит до внутренней плоскости восточной стены — стык с порогом площадки.
        float floorEdgeX = StationElevatorGeometry.CarCenterX + StationElevatorGeometry.CabinFloorHalfWidth;
        float wallInnerX = StationElevatorGeometry.ShaftMaxX - (StationElevatorGeometry.WallThickness * 0.5f);
        Assert.True(Math.Abs(floorEdgeX - wallInnerX) <= StationElevatorGeometry.SealEpsilon);
        Assert.True(floorEdgeX < StationElevatorGeometry.ShaftMaxX);
    }

    [Fact]
    public void Geometry_EveryDeckHasAlignedLandingAndDoorOpening()
    {
        StationElevatorPlan plan = Elevator(41);
        StationElevatorGeometry geometry = StationElevatorGeometry.Build(plan);
        Assert.Equal(plan.DeckCount, geometry.DoorOpenings.Count);

        for (int i = 0; i < plan.Decks.Count; i++)
        {
            ElevatorDeckStop stop = plan.Decks[i];
            ElevatorDoorOpening opening = geometry.DoorOpenings[i];
            Assert.Equal(stop.DeckIndex, opening.DeckIndex);
            Assert.Equal((float)stop.FloorY, opening.FloorY, 4);
            Assert.True(geometry.IsCabinAlignedWithDeck(stop.FloorY, stop.DeckIndex));
            Assert.Equal(StationElevatorGeometry.DoorCenterZ - (StationElevatorGeometry.DoorWidth * 0.5f), opening.MinZ, 4);
            Assert.Equal(StationElevatorGeometry.DoorCenterZ + (StationElevatorGeometry.DoorWidth * 0.5f), opening.MaxZ, 4);
            Assert.Equal((float)stop.FloorY + StationElevatorGeometry.DoorHeight, opening.MaxY, 4);

            // Проём дверей шире игрока (капсула 0.6 м) и выше его роста (1.05 м) с запасом.
            Assert.True(opening.Width >= 1.2f);
            Assert.True(opening.Height >= 2.0f);
        }
    }

    [Fact]
    public void Geometry_ModelKeepsDoorwaySealedWhileMoving()
    {
        StationElevatorPlan plan = Elevator(51);
        StationElevatorGeometry geometry = StationElevatorGeometry.Build(plan);
        var model = new StationElevatorModel(plan);
        const double dt = 1.0 / 60.0;
        int seenMoving = 0;
        int seenOpen = 0;

        for (int deck = plan.Decks.Count - 1; deck >= 0; deck--)
        {
            Assert.True(model.SelectDeck(deck));
            for (int step = 0; step < 60 * 400; step++)
            {
                model.Tick(dt);
                if (model.State == ElevatorMotionState.Moving)
                {
                    seenMoving++;
                    Assert.True(StationElevatorGeometry.IsDoorwaySealed(model.DoorOpenFraction), "двери открыты на ходу");
                    Assert.True(geometry.IsInShellRange((float)model.CarY));
                }

                if (model.State == ElevatorMotionState.Open && model.IsDoorOpen)
                {
                    seenOpen++;
                    Assert.True(StationElevatorGeometry.DoorApertureWidth(model.DoorOpenFraction) >= StationElevatorGeometry.DoorWidth - 0.01f);
                    break;
                }
            }

            Assert.True(model.Settle());
        }

        Assert.True(seenMoving > 0);
        Assert.True(seenOpen > 0);
    }

    [Fact]
    public void Geometry_IsDeterministicForSamePlan()
    {
        StationElevatorPlan plan = Elevator(61);
        StationElevatorGeometry first = StationElevatorGeometry.Build(plan);
        StationElevatorGeometry second = StationElevatorGeometry.Build(plan);

        Assert.Equal(first.BottomY, second.BottomY, 6);
        Assert.Equal(first.TopY, second.TopY, 6);
        Assert.Equal(first.SealSpans.Count, second.SealSpans.Count);
        for (int i = 0; i < first.SealSpans.Count; i++)
        {
            Assert.Equal(first.SealSpans[i].MinY, second.SealSpans[i].MinY, 6);
            Assert.Equal(first.SealSpans[i].MaxY, second.SealSpans[i].MaxY, 6);
        }

        for (int i = 0; i < first.DoorOpenings.Count; i++)
        {
            Assert.Equal(first.DoorOpenings[i].MinZ, second.DoorOpenings[i].MinZ, 6);
            Assert.Equal(first.DoorOpenings[i].MaxY, second.DoorOpenings[i].MaxY, 6);
        }

        for (int i = 0; i < first.ShellFaces.Count; i++)
        {
            Assert.Equal(first.ShellFaces[i].Name, second.ShellFaces[i].Name);
            Assert.Equal(first.ShellFaces[i].MinZ, second.ShellFaces[i].MinZ, 6);
            Assert.Equal(first.ShellFaces[i].MaxZ, second.ShellFaces[i].MaxZ, 6);
        }
    }

    [Fact]
    public void Geometry_ReopenDoorsKeepsTargetDeck()
    {
        StationElevatorPlan plan = Elevator(71);
        Assert.True(plan.Decks.Count > 1);
        var model = new StationElevatorModel(plan);
        int target = plan.Decks.Count - 1;

        // Открываем двери на текущей палубе, затем выбираем другую: створки пошли закрываться.
        Assert.True(model.OpenDoors());
        for (int i = 0; i < 600 && !(model.State == ElevatorMotionState.Open && model.IsDoorOpen); i++)
        {
            model.Tick(1.0 / 60.0);
        }

        Assert.True(model.SelectDeck(target));
        Assert.Equal(ElevatorMotionState.Closing, model.State);
        Assert.Equal(target, model.TargetDeckIndex);

        // «Игрок в проёме»: створки снова открываются, выбранная палуба не теряется.
        Assert.True(model.ReopenDoors());
        Assert.Equal(ElevatorMotionState.Opening, model.State);
        Assert.Equal(target, model.TargetDeckIndex);

        // После освобождения проёма поездка завершается на выбранной палубе.
        Assert.True(model.Settle());
        Assert.Equal(target, model.CurrentDeckIndex);
    }
}