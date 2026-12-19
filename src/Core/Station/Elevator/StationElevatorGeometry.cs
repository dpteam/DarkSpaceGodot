using System;
using System.Collections.Generic;
using DarkSpace.Core.Station.Mega;

namespace DarkSpace.Core.Station.Elevator;

/// <summary>
/// Сплошная полоса обшивки на восточной плоскости шахты (между площадками палуб или над ними).
/// </summary>
/// <param name="MinY">Нижняя граница полосы, метры.</param>
/// <param name="MaxY">Верхняя граница полосы, метры.</param>
public readonly record struct ElevatorSealSpan(float MinY, float MaxY)
{
    /// <summary>Высота полосы, метры.</summary>
    public float Height => MaxY - MinY;

    /// <summary>Попадает ли высота в полосу.</summary>
    /// <param name="y">Высота, метры.</param>
    public bool Contains(float y) => y >= MinY && y <= MaxY;
}

/// <summary>Проём дверей кабины на конкретной палубе: диапазон Z и высоты в мировых координатах.</summary>
/// <param name="DeckIndex">Индекс палубы мега-плана.</param>
/// <param name="FloorY">Высота пола палубы, метры.</param>
/// <param name="MinZ">Нижняя граница проёма по Z, метры.</param>
/// <param name="MaxZ">Верхняя граница проёма по Z, метры.</param>
/// <param name="MinY">Нижняя граница проёма, метры.</param>
/// <param name="MaxY">Верхняя граница проёма, метры.</param>
public readonly record struct ElevatorDoorOpening(int DeckIndex, float FloorY, float MinZ, float MaxZ, float MinY, float MaxY)
{
    /// <summary>Ширина проёма, метры.</summary>
    public float Width => MaxZ - MinZ;

    /// <summary>Высота проёма, метры.</summary>
    public float Height => MaxY - MinY;
}

/// <summary>
/// Грань оболочки кабины в её локальных координатах (начало — центр пола кабины).
/// </summary>
/// <param name="Name">Имя грани (<c>floor</c>, <c>ceiling</c>, <c>north</c>, <c>south</c>, <c>west</c>, <c>east</c>).</param>
/// <param name="MinX">Минимум по X, метры.</param>
/// <param name="MaxX">Максимум по X, метры.</param>
/// <param name="MinY">Минимум по Y, метры.</param>
/// <param name="MaxY">Максимум по Y, метры.</param>
/// <param name="MinZ">Минимум по Z, метры.</param>
/// <param name="MaxZ">Максимум по Z, метры.</param>
/// <param name="HasDoorway">Истина для восточной грани с проёмом дверей.</param>
public readonly record struct ElevatorShellFace(
    string Name,
    float MinX,
    float MaxX,
    float MinY,
    float MaxY,
    float MinZ,
    float MaxZ,
    bool HasDoorway)
{
    /// <summary>Внутренний объём грани.</summary>
    public float Volume => (MaxX - MinX) * (MaxY - MinY) * (MaxZ - MinZ);

    /// <summary>Попадает ли точка в объём грани.</summary>
    /// <param name="x">Локальный X, метры.</param>
    /// <param name="y">Локальный Y, метры.</param>
    /// <param name="z">Локальный Z, метры.</param>
    public bool Contains(float x, float y, float z)
        => x >= MinX && x <= MaxX && y >= MinY && y <= MaxY && z >= MinZ && z <= MaxZ;
}

/// <summary>
/// Чистая геометрия лифта станции: оболочка шахты, оболочка кабины, проёмы дверей и створки.
/// </summary>
/// <remarks>
/// <para>
/// Геометрия — производная <see cref="StationElevatorPlan"/>: ни сидов, ни времени, ни случайности.
/// 3D-адаптер хаба строит узлы ровно по этим числам, поэтому «нет щелей» проверяется
/// unit-тестами без запуска движка (границы, оболочка, перекрытие створок, ход кабины).
/// </para>
/// <para>
/// Оси: X — поперёк шахты (запад → восток), Z — вдоль проёма дверей, Y — вверх.
/// Площадки палуб примыкают к шахте с востока, проём дверей лежит на плоскости
/// <see cref="ShaftMaxX"/>; кабина едет внутри шахты и не должна задевать стены.
/// </para>
/// </remarks>
public sealed class StationElevatorGeometry
{
    /// <summary>Западная стенка шахты (внутренняя плоскость), метры.</summary>
    public const float ShaftMinX = 15.8f;

    /// <summary>Восточная плоскость шахты: там же проём дверей и площадки палуб, метры.</summary>
    public const float ShaftMaxX = MegaHubDistrictBuilder.ElevatorLobbyMinX;

    /// <summary>Северная стенка шахты (внутренняя плоскость), метры.</summary>
    public const float ShaftMinZ = MegaHubDistrictBuilder.ElevatorLobbyMinZ;

    /// <summary>Южная стенка шахты (внутренняя плоскость), метры.</summary>
    public const float ShaftMaxZ = MegaHubDistrictBuilder.ElevatorLobbyMaxZ;

    /// <summary>Центр проёма дверей по Z, метры.</summary>
    public const float DoorCenterZ = MegaHubDistrictBuilder.ElevatorLobbyDoorCenterZ;

    /// <summary>Ширина проёма дверей, метры.</summary>
    public const float DoorWidth = MegaHubDistrictBuilder.ElevatorShaftDoorWidthMeters;

    /// <summary>Высота проёма дверей, метры.</summary>
    public const float DoorHeight = MegaHubDistrictBuilder.ElevatorShaftDoorHeightMeters;

    /// <summary>Высота площадки палубы (от пола до потолка), метры.</summary>
    public const float LandingHeight = MegaHubDistrictBuilder.CorridorHeightMeters;

    /// <summary>Толщина стен/перегородок шахты и площадок, метры (совпадает с хабом).</summary>
    public const float WallThickness = 0.30f;

    /// <summary>Толщина пола площадки палубы, метры.</summary>
    public const float LandingFloorThickness = 0.30f;

    /// <summary>Полуширина внутреннего объёма кабины, метры.</summary>
    public const float CabinHalfWidth = 1.02f;

    /// <summary>Полуглубина внутреннего объёма кабины, метры.</summary>
    public const float CabinHalfDepth = 1.15f;

    /// <summary>Высота кабины от пола до потолка, метры.</summary>
    public const float CabinHeight = 2.60f;

    /// <summary>Толщина обшивки кабины, метры.</summary>
    public const float CabinShell = 0.10f;

    /// <summary>Толщина пола кабины, метры.</summary>
    public const float CabinFloorThickness = 0.20f;

    /// <summary>Толщина потолка кабины, метры.</summary>
    public const float CabinCeilingThickness = 0.12f;

    /// <summary>Зазор между восточной обшивкой кабины и внутренней плоскостью стены шахты, метры.</summary>
    public const float CabinEastGap = 0.03f;

    /// <summary>Толщина створок дверей, метры.</summary>
    public const float DoorPanelThickness = 0.05f;

    /// <summary>Ход створки при полном открытии, метры (створка уходит в карман стены).</summary>
    public const float DoorPanelTravel = DoorWidth * 0.5f;

    /// <summary>Доля открытия, ниже которой проём перекрыт коллайдером-заглушкой.</summary>
    public const float DoorwaySealOpenFraction = 0.5f;

    /// <summary>Запас обшивки шахты над верхней площадкой, метры.</summary>
    public const float TopClearance = 0.40f;

    /// <summary>Глубина дна шахты ниже нулевой палубы, метры.</summary>
    public const float ShaftBottomDepth = 0.40f;

    /// <summary>Допуск геометрических проверок (совпадение плоскостей), метры.</summary>
    public const float SealEpsilon = 0.001f;

    /// <summary>Центр кабины по X: восточная обшивка не задевает внутреннюю плоскость стены шахты.</summary>
    public const float CarCenterX = ShaftMaxX - (WallThickness * 0.5f) - CabinEastGap - (CabinHalfWidth + (CabinShell * 0.5f));

    /// <summary>Центр кабины по Z (совпадает с центром проёма дверей), метры.</summary>
    public const float CarCenterZ = DoorCenterZ;

    /// <summary>Полуширина пола кабины: доходит до внутренней плоскости стены шахты, метры.</summary>
    public const float CabinFloorHalfWidth = (ShaftMaxX - (WallThickness * 0.5f)) - CarCenterX;

    /// <summary>Полуширина внутреннего объёма кабины по X (между обшивками), метры.</summary>
    public const float InteriorHalfWidth = CabinHalfWidth - (CabinShell * 0.5f);

    /// <summary>Полуглубина внутреннего объёма кабины по Z (между обшивками), метры.</summary>
    public const float InteriorHalfDepth = CabinHalfDepth - (CabinShell * 0.5f);

    /// <summary>Ширина одной створки дверей, метры.</summary>
    public const float DoorPanelWidth = DoorWidth * 0.5f;

    /// <summary>Наружная полуширина кабины по X, метры.</summary>
    public const float CabinOuterHalfWidth = CabinHalfWidth + (CabinShell * 0.5f);

    /// <summary>Наружная полуглубина кабины по Z, метры.</summary>
    public const float CabinOuterHalfDepth = CabinHalfDepth + (CabinShell * 0.5f);

    private readonly List<ElevatorSealSpan> _sealSpans;
    private readonly List<ElevatorSealSpan> _landingSpans;
    private readonly List<ElevatorDoorOpening> _doorOpenings;
    private readonly ElevatorShellFace[] _shellFaces;

    private StationElevatorGeometry(
        int deckCount,
        float bottomY,
        float topY,
        List<ElevatorSealSpan> sealSpans,
        List<ElevatorSealSpan> landingSpans,
        List<ElevatorDoorOpening> doorOpenings)
    {
        DeckCount = deckCount;
        BottomY = bottomY;
        TopY = topY;
        _sealSpans = sealSpans;
        _landingSpans = landingSpans;
        _doorOpenings = doorOpenings;
        _shellFaces = BuildShellFaces();
    }

    /// <summary>Число палуб-остановок.</summary>
    public int DeckCount { get; }

    /// <summary>Нижняя точка обшивки шахты (под нулевой палубой), метры.</summary>
    public float BottomY { get; }

    /// <summary>Верхняя точка обшивки шахты (над верхней площадкой), метры.</summary>
    public float TopY { get; }

    /// <summary>Сплошные полосы восточной обшивки шахты (пол, межпалубные пояса, верх), метры.</summary>
    public IReadOnlyList<ElevatorSealSpan> SealSpans => _sealSpans;

    /// <summary>Высоты площадок палуб: стены площадки от пола до потолка, метры.</summary>
    public IReadOnlyList<ElevatorSealSpan> LandingSpans => _landingSpans;

    /// <summary>Проёмы дверей по палубам (мир, метры).</summary>
    public IReadOnlyList<ElevatorDoorOpening> DoorOpenings => _doorOpenings;

    /// <summary>Грани оболочки кабины в локальных координатах.</summary>
    public IReadOnlyList<ElevatorShellFace> ShellFaces => _shellFaces;

    /// <summary>Ширина шахты (внутри стен), метры.</summary>
    public static float ShaftWidth => ShaftMaxX - ShaftMinX;

    /// <summary>Глубина шахты (внутри стен), метры.</summary>
    public static float ShaftDepth => ShaftMaxZ - ShaftMinZ;

    /// <summary>Строит геометрию лифта по готовому плану остановок.</summary>
    /// <param name="plan">План лифта (как минимум одна палуба).</param>
    /// <returns>Геометрия, согласованная с планом палуб.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">План без палуб.</exception>
    public static StationElevatorGeometry Build(StationElevatorPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Decks.Count == 0)
        {
            throw new ArgumentException("План лифта без палуб: геометрию строить не из чего.", nameof(plan));
        }

        float bottom = -ShaftBottomDepth;
        var landingSpans = new List<ElevatorSealSpan>(plan.Decks.Count);
        var sealSpans = new List<ElevatorSealSpan>(plan.Decks.Count + 1);
        var openings = new List<ElevatorDoorOpening>(plan.Decks.Count);

        float firstFloor = (float)plan.Decks[0].FloorY;
        if (firstFloor > bottom + SealEpsilon)
        {
            // Под нулевой площадкой восточная плоскость тоже должна быть закрыта.
            sealSpans.Add(new ElevatorSealSpan(bottom, firstFloor));
        }

        float top = firstFloor + LandingHeight + TopClearance;
        for (int i = 0; i < plan.Decks.Count; i++)
        {
            float floorY = (float)plan.Decks[i].FloorY;
            landingSpans.Add(new ElevatorSealSpan(floorY, floorY + LandingHeight));
            openings.Add(new ElevatorDoorOpening(
                plan.Decks[i].DeckIndex,
                floorY,
                DoorCenterZ - (DoorWidth * 0.5f),
                DoorCenterZ + (DoorWidth * 0.5f),
                floorY,
                floorY + DoorHeight));

            float wallTop = floorY + LandingHeight;
            float nextFloor = i + 1 < plan.Decks.Count ? (float)plan.Decks[i + 1].FloorY : wallTop + TopClearance;
            if (nextFloor > wallTop + SealEpsilon)
            {
                // Межпалубный пояс: между потолком площадки и полом следующей палубы.
                sealSpans.Add(new ElevatorSealSpan(wallTop, nextFloor));
            }

            top = Math.Max(top, wallTop + TopClearance);
        }

        return new StationElevatorGeometry(plan.Decks.Count, bottom, top, sealSpans, landingSpans, openings);
    }

    /// <summary>
    /// Закрыта ли восточная плоскость шахты в точке (y, z) обшивкой площадки или поясом.
    /// </summary>
    /// <param name="y">Высота, метры.</param>
    /// <param name="z">Координата вдоль проёма, метры.</param>
    /// <returns>Истина, если точка лежит в сплошной обшивке (вне проёмов).</returns>
    public bool IsEastPlaneCovered(float y, float z)
    {
        if (!IsInShellRange(y))
        {
            return false;
        }

        for (int i = 0; i < _doorOpenings.Count; i++)
        {
            ElevatorDoorOpening opening = _doorOpenings[i];
            if (z >= opening.MinZ && z <= opening.MaxZ && y >= opening.MinY && y <= opening.MaxY)
            {
                return false;
            }
        }

        for (int i = 0; i < _landingSpans.Count; i++)
        {
            if (_landingSpans[i].Contains(y))
            {
                return true;
            }
        }

        for (int i = 0; i < _sealSpans.Count; i++)
        {
            if (_sealSpans[i].Contains(y))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Лежит ли точка внутри проёма дверей какой-либо палубы.</summary>
    /// <param name="y">Высота, метры.</param>
    /// <param name="z">Координата вдоль проёма, метры.</param>
    public bool IsInDoorOpening(float y, float z)
    {
        for (int i = 0; i < _doorOpenings.Count; i++)
        {
            ElevatorDoorOpening opening = _doorOpenings[i];
            if (z >= opening.MinZ && z <= opening.MaxZ && y >= opening.MinY && y <= opening.MaxY)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Точка внутри вертикального диапазона обшивки шахты.</summary>
    /// <param name="y">Высота, метры.</param>
    public bool IsInShellRange(float y) => y >= BottomY && y <= TopY;

    /// <summary>
    /// Задевает ли кабина стены шахты в положении <paramref name="carY"/>.
    /// </summary>
    /// <param name="carY">Высота пола кабины, метры.</param>
    public bool IsCarInsideShaft(double carY) => CarClearance(carY) >= 0.0f;

    /// <summary>Минимальный зазор между обшивкой кабины и стенами шахты, метры (отрицательный — пересечение).</summary>
    /// <param name="carY">Высота пола кабины, метры.</param>
    public float CarClearance(double carY)
    {
        float y = (float)carY;
        float floorTop = y;
        float floorBottom = y - CabinFloorThickness;
        float ceilingTop = y + CabinHeight + CabinCeilingThickness;

        // По X: обшивка кабины и пол между западной и восточной стенами шахты.
        float minX = Math.Min(CarCenterX - CabinOuterHalfWidth, CarCenterX - CabinFloorHalfWidth);
        float clearanceX = Math.Min(minX - ShaftMinX, ShaftMaxX - (CarCenterX + CabinOuterHalfWidth));

        // По Z: обшивка кабины между северной и южной стенами.
        float clearanceZ = Math.Min((CarCenterZ - CabinOuterHalfDepth) - ShaftMinZ, ShaftMaxZ - (CarCenterZ + CabinOuterHalfDepth));

        // По Y: кабина не выходит за обшивку шахты ни полом, ни потолком.
        float clearanceY = Math.Min(floorBottom - BottomY, TopY - ceilingTop);
        return Math.Min(Math.Min(clearanceX, clearanceZ), clearanceY);
    }

    /// <summary>Точка пола кабины совпадает с полом площадки палубы.</summary>
    /// <param name="carY">Текущая высота пола кабины, метры.</param>
    /// <param name="deckIndex">Индекс палубы.</param>
    public bool IsCabinAlignedWithDeck(double carY, int deckIndex)
    {
        for (int i = 0; i < _landingSpans.Count; i++)
        {
            if (_doorOpenings[i].DeckIndex != deckIndex)
            {
                continue;
            }

            return Math.Abs(carY - _doorOpenings[i].FloorY) <= SealEpsilon;
        }

        return false;
    }

    /// <summary>Ширина свободного проёма между створками кабины при доле открытия <paramref name="openFraction"/>.</summary>
    /// <param name="openFraction">Доля открытия дверей 0..1.</param>
    public static float DoorApertureWidth(double openFraction)
    {
        double clamped = Math.Clamp(openFraction, 0.0, 1.0);
        return (float)Math.Min(DoorWidth, (2.0 * DoorPanelTravel * clamped));
    }

    /// <summary>Перекрыт ли проём створками кабины при доле открытия <paramref name="openFraction"/>.</summary>
    /// <param name="openFraction">Доля открытия дверей 0..1.</param>
    public static bool IsDoorwaySealed(double openFraction) => DoorApertureWidth(openFraction) <= SealEpsilon;

    /// <summary>Перекрывает ли створка дверей точку проёма (локальные координаты кабины).</summary>
    /// <param name="openFraction">Доля открытия дверей 0..1.</param>
    /// <param name="localY">Локальная высота, метры.</param>
    /// <param name="localZ">Локальная координата вдоль проёма, метры.</param>
    public static bool DoorPanelsCoverOpening(double openFraction, float localY, float localZ)
    {
        if (localY < 0.0f || localY > DoorHeight)
        {
            return false;
        }

        double clamped = Math.Clamp(openFraction, 0.0, 1.0);
        float slide = (float)(DoorPanelTravel * clamped);
        float distance = Math.Abs(localZ);
        return distance >= slide && distance <= DoorPanelWidth + slide;
    }

    /// <summary>Точка принадлежит сплошной оболочке кабины (створки не учитываются).</summary>
    /// <param name="localX">Локальный X, метры.</param>
    /// <param name="localY">Локальный Y, метры.</param>
    /// <param name="localZ">Локальный Z, метры.</param>
    public bool IsCabinShellAt(float localX, float localY, float localZ)
    {
        for (int i = 0; i < _shellFaces.Length; i++)
        {
            ElevatorShellFace face = _shellFaces[i];
            if (!face.Contains(localX, localY, localZ))
            {
                continue;
            }

            if (face.HasDoorway && IsDoorwayHole(localY, localZ))
            {
                return false;
            }

            return true;
        }

        return false;
    }

    /// <summary>Точка попадает в проём дверей кабины (локальные координаты кабины).</summary>
    /// <param name="localY">Локальный Y, метры.</param>
    /// <param name="localZ">Локальный Z, метры.</param>
    public static bool IsDoorwayHole(float localY, float localZ)
        => localY >= 0.0f && localY <= DoorHeight && Math.Abs(localZ) <= DoorWidth * 0.5f;

    private static ElevatorShellFace[] BuildShellFaces()
    {
        float outerX = CabinOuterHalfWidth;
        float outerZ = CabinOuterHalfDepth;
        return new[]
        {
            new ElevatorShellFace("floor", -CabinFloorHalfWidth, CabinFloorHalfWidth, -CabinFloorThickness, 0.0f, -outerZ, outerZ, false),
            new ElevatorShellFace("ceiling", -CabinFloorHalfWidth, CabinFloorHalfWidth, CabinHeight, CabinHeight + CabinCeilingThickness, -outerZ, outerZ, false),
            new ElevatorShellFace("north", -outerX, outerX, 0.0f, CabinHeight, -outerZ, -InteriorHalfDepth, false),
            new ElevatorShellFace("south", -outerX, outerX, 0.0f, CabinHeight, InteriorHalfDepth, outerZ, false),
            new ElevatorShellFace("west", -outerX, -InteriorHalfWidth, 0.0f, CabinHeight, -outerZ, outerZ, false),
            new ElevatorShellFace("east", InteriorHalfWidth, outerX, 0.0f, CabinHeight, -outerZ, outerZ, true),
        };
    }
}