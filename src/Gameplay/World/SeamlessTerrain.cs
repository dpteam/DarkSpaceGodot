using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Planets;
using DarkSpace.UI.Widgets;
using Godot;

namespace DarkSpace.Gameplay.World;

/// <summary>
/// Детерминированный рельеф посадочного региона бесшовной сцены: макро-высота
/// <see cref="PlanetTerrain"/> плюс локальная детализация <see cref="SeamlessDeterministic.LocalDetail01"/>.
/// </summary>
/// <remarks>
/// <para>
/// Высота над опорной сферой радиуса R: <c>BaseOffsetKm + PlanetTerrain.ElevationKm + 0.45·LocalDetail01</c>,
/// то есть 0.35…1.15 км. Один и тот же сэмплер используется и для сетки патча, и для высоты
/// камеры/корабля при посадке.
/// </para>
/// <para>
/// Сетка патча строится в рантайме один раз (ArrayMesh) в километрах относительно якоря площадки;
/// в мировые рендер-единицы её переводит узел-якорь (двойная позиция в AU × текущий масштаб сцены).
/// </para>
/// </remarks>
public sealed class SeamlessTerrain
{
    /// <summary>Базовое превышение рельефа над опорной сферой R, км (гарантирует, что патч выше сферы).</summary>
    public const double BaseOffsetKm = 0.35;

    /// <summary>Амплитуда локальной детализации, км.</summary>
    public const double DetailAmplitudeKm = 1.6;

    private readonly PlanetData _planet;
    private readonly double _radiusAu;
    private readonly double _siteHeightKm;

    /// <summary>Создаёт сэмплер рельефа для планеты и посадочного направления.</summary>
    /// <param name="planet">Данные планеты (тип и сид).</param>
    /// <param name="radiusAu">Опорный радиус планеты R, AU.</param>
    /// <param name="siteDirection">Единичное направление от центра планеты к площадке.</param>
    public SeamlessTerrain(PlanetData planet, double radiusAu, Vector3D siteDirection)
    {
        ArgumentNullException.ThrowIfNull(planet);
        _planet = planet;
        _radiusAu = radiusAu;
        SiteDirection = siteDirection.Normalized();
        if (SiteDirection.Length <= 0.0)
        {
            SiteDirection = new Vector3D(0.0, 0.0, 1.0);
        }

        _siteHeightKm = HeightKm(SiteDirection);
        SeamlessDeterministic.TangentBasis(SiteDirection, out Vector3D east, out Vector3D north);
        East = east;
        North = north;
    }

    /// <summary>Данные планеты.</summary>
    public PlanetData Planet => _planet;

    /// <summary>Опорный радиус планеты R, AU.</summary>
    public double RadiusAu => _radiusAu;

    /// <summary>Радиус планеты в км.</summary>
    public double RadiusKm => _radiusAu * ScaleModelV2.AuKm;

    /// <summary>Направление на посадочную площадку (единичное, от центра планеты).</summary>
    public Vector3D SiteDirection { get; }

    /// <summary>Касательный «восток» площадки.</summary>
    public Vector3D East { get; }

    /// <summary>Касательный «север» площадки.</summary>
    public Vector3D North { get; }

    /// <summary>Высота рельефа над R в точке площадки, км.</summary>
    public double SiteHeightKm => _siteHeightKm;

    /// <summary>Радиус поверхности в точке площадки (R + рельеф), AU.</summary>
    public double SiteSurfaceRadiusAu => _radiusAu + (_siteHeightKm / ScaleModelV2.AuKm);

    /// <summary>
    /// Высота рельефа над опорной сферой R в направлении <paramref name="unitDirection"/>, км.
    /// Детерминирована по сиду планеты и направлению; результат в [BaseOffsetKm, ~1.15].
    /// </summary>
    /// <param name="unitDirection">Направление от центра планеты.</param>
    public double HeightKm(Vector3D unitDirection)
        => BaseOffsetKm + PlanetTerrain.ElevationKm(_planet, unitDirection)
            + (SeamlessDeterministic.LocalDetail01(_planet.Seed, RadiusKm, unitDirection) * DetailAmplitudeKm);

    /// <summary>Радиус поверхности планеты (R + рельеф) в направлении, AU.</summary>
    /// <param name="unitDirection">Направление от центра планеты.</param>
    public double SurfaceRadiusAu(Vector3D unitDirection)
        => _radiusAu + (HeightKm(unitDirection) / ScaleModelV2.AuKm);

    /// <summary>Точка поверхности в направлении, км от центра планеты.</summary>
    /// <param name="unitDirection">Направление от центра планеты.</param>
    public Vector3D SurfacePointKm(Vector3D unitDirection)
    {
        Vector3D dir = unitDirection.Normalized();
        return dir * (RadiusKm + HeightKm(dir));
    }

    /// <summary>
    /// Строит низкополигональный радиальный патч рельефа вокруг площадки.
    /// Вершины заданы в км относительно якоря площадки (в осях инерциальной системы),
    /// с вершинными цветами по высоте/склону и нормалями для освещения.
    /// </summary>
    /// <param name="rings">Число колец (без центра).</param>
    /// <param name="segments">Число сегментов по окружности.</param>
    /// <param name="patchRadiusKm">Радиус патча в км.</param>
    /// <param name="palette">Палитра планеты.</param>
    /// <param name="hasWater">Есть ли на планете океан (низины окрашиваются как вода).</param>
    /// <returns>Готовая поверхность ArrayMesh.</returns>
    public ArrayMesh BuildPatchMesh(int rings, int segments, double patchRadiusKm, PlanetVisuals.Palette palette, bool hasWater)
    {
        int ringCount = Math.Max(3, rings);
        int segmentCount = Math.Max(6, segments);
        int vertexCount = 1 + (ringCount * segmentCount);
        var vertices = new Vector3[vertexCount];
        var normals = new Vector3[vertexCount];
        var colors = new Color[vertexCount];
        var indices = new int[segmentCount * 3 + (ringCount - 1) * segmentCount * 6];

        Vector3D anchor = SurfacePointKm(SiteDirection);

        // Центр патча.
        Vector3D centerDir = SiteDirection;
        FillVertex(0, 0.0, 0.0, anchor, centerDir, 0.0, palette, hasWater, vertices, normals, colors);

        for (int ring = 1; ring <= ringCount; ring++)
        {
            double rr = patchRadiusKm * Math.Pow((double)ring / ringCount, 1.75);
            for (int seg = 0; seg < segmentCount; seg++)
            {
                double angle = Math.Tau * seg / segmentCount;
                double x = Math.Cos(angle) * rr;
                double y = Math.Sin(angle) * rr;
                int index = 1 + ((ring - 1) * segmentCount) + seg;
                Vector3D dir = DirectionFromGround(x, y);
                FillVertex(index, x, y, anchor, dir, rr, palette, hasWater, vertices, normals, colors);
            }
        }

        int cursor = 0;
        // Веер от центра к первому кольцу.
        for (int seg = 0; seg < segmentCount; seg++)
        {
            int next = (seg + 1) % segmentCount;
            indices[cursor++] = 0;
            indices[cursor++] = 1 + seg;
            indices[cursor++] = 1 + next;
        }

        // Кольца.
        for (int ring = 1; ring < ringCount; ring++)
        {
            int ringStart = 1 + ((ring - 1) * segmentCount);
            int nextStart = ringStart + segmentCount;
            for (int seg = 0; seg < segmentCount; seg++)
            {
                int next = (seg + 1) % segmentCount;
                int a = ringStart + seg;
                int b = ringStart + next;
                int c = nextStart + seg;
                int d = nextStart + next;
                indices[cursor++] = a;
                indices[cursor++] = c;
                indices[cursor++] = b;
                indices[cursor++] = b;
                indices[cursor++] = c;
                indices[cursor++] = d;
            }
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Index] = indices;

        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private Vector3D DirectionFromGround(double x, double y)
    {
        // Точка на касательной плоскости на расстоянии rr от площадки проецируется на сферу радиуса R.
        double r = RadiusKm;
        Vector3D p = (SiteDirection * r) + (East * x) + (North * y);
        return p.Normalized();
    }

    private void FillVertex(
        int index,
        double x,
        double y,
        Vector3D anchorKm,
        Vector3D dir,
        double radiusFromSite,
        PlanetVisuals.Palette palette,
        bool hasWater,
        Vector3[] vertices,
        Vector3[] normals,
        Color[] colors)
    {
        double h = HeightKm(dir);
        Vector3D point = dir * (RadiusKm + h);
        Vector3D local = point - anchorKm;
        vertices[index] = new Vector3((float)local.X, (float)local.Y, (float)local.Z);

        // Нормаль конечными разностями по касательной плоскости (шаг ~0.8–2 км).
        double eps = Math.Max(0.7, radiusFromSite * 0.025);
        Vector3D p0 = SurfacePointKm(dir);
        Vector3D px = SurfacePointKm(DirectionFromGround(x + eps, y));
        Vector3D py = SurfacePointKm(DirectionFromGround(x, y + eps));
        Vector3D normal = Vector3D.Cross(px - p0, py - p0).Normalized();
        if (Vector3D.Dot(normal, dir) < 0.0)
        {
            normal = normal * -1.0;
        }

        if (normal.Length <= 0.0)
        {
            normal = dir;
        }

        normals[index] = new Vector3((float)normal.X, (float)normal.Y, (float)normal.Z);

        double elevationNorm = SeamlessDeterministic.Clamp01((h - BaseOffsetKm) / (PlanetTerrain.MaxElevationKm + DetailAmplitudeKm));
        float slope = (float)SeamlessDeterministic.Clamp01(1.0 - Vector3D.Dot(normal, dir));
        float slopeFactor = (float)SeamlessDeterministic.SmoothStep(0.0012, 0.020, slope);

        Color low = palette.Deep;
        Color mid = palette.Land;
        Color high = palette.High;
        Color col = low.Lerp(mid, (float)SeamlessDeterministic.SmoothStep(0.10, 0.44, elevationNorm));
        col = col.Lerp(high, (float)SeamlessDeterministic.SmoothStep(0.78, 0.99, elevationNorm));
        col = col.Lerp(low, slopeFactor * 0.86f);

        if (hasWater && elevationNorm < 0.10)
        {
            float water = (float)(1.0 - (elevationNorm / 0.10));
            col = col.Lerp(palette.Deep.Lerp(palette.Atmosphere, 0.3f), water * 0.85f);
        }

        colors[index] = col;
    }
}
