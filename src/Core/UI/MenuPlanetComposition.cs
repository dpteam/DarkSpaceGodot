using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.UI;

/// <summary>
/// Границы проекции диска планеты на экране в нормированных координатах кадра [0; 1].
/// </summary>
/// <param name="MinX">Левый край попавшей в кадр части диска (доля ширины кадра).</param>
/// <param name="MaxX">Правый край попавшей в кадр части диска (доля ширины кадра).</param>
/// <param name="MinY">Верхний край попавшей в кадр части диска (доля высоты кадра).</param>
/// <param name="MaxY">Нижний край попавшей в кадр части диска (доля высоты кадра).</param>
public readonly record struct ScreenDiscBounds(double MinX, double MaxX, double MinY, double MaxY)
{
    /// <summary>Пустая проекция: диск не попал в кадр.</summary>
    public static ScreenDiscBounds Empty => new(0.0, 0.0, 0.0, 0.0);

    /// <summary>Ширина видимой части диска в долях ширины кадра.</summary>
    public double Width => Math.Max(0.0, MaxX - MinX);

    /// <summary>Высота видимой части диска в долях высоты кадра.</summary>
    public double Height => Math.Max(0.0, MaxY - MinY);

    /// <summary>Попал ли диск хотя бы одной точкой в кадр.</summary>
    public bool IsEmpty => MaxX <= MinX || MaxY <= MinY;
}

/// <summary>
/// Композиция 3D-космоса главного меню и сетевого лобби: камера, крупная планета сбоку кадра,
/// медленное вращение, покачивание камеры и доля диска, видимая в кадре 640×480 (4:3).
/// </summary>
/// <remarks>
/// <para>
/// Чистая математика без Godot: <c>MenuCosmosView</c> берёт отсюда позицию/цель камеры,
/// направление на звезду, скорости вращения и параметры LowSpec, а тесты проверяют, что в кадре
/// видно 35–40 % диска планеты и что она не заезжает на левую колонку меню.
/// </para>
/// <para>
/// Детерминизм: начальный разворот поверхности и наличие колец у ледяной планеты зависят только
/// от сида планеты через <see cref="DeterministicRandom"/>, без <see cref="System.Random"/>.
/// </para>
/// </remarks>
public static class MenuPlanetComposition
{
    /// <summary>Ширина внутреннего рендера меню: базовое разрешение игры (PS1, 4:3).</summary>
    public const int RenderWidth = 640;

    /// <summary>Высота внутреннего рендера меню: базовое разрешение игры (PS1, 4:3).</summary>
    public const int RenderHeight = 480;

    /// <summary>Соотношение сторон кадра меню (4:3).</summary>
    public const double AspectRatio = (double)RenderWidth / RenderHeight;

    /// <summary>Вертикальный угол обзора камеры меню, градусы.</summary>
    public const float FieldOfViewDegrees = 62.0f;

    /// <summary>Радиус планеты-героя в единицах сцены (совпадает с <c>ProceduralPlanetView</c>).</summary>
    public const double PlanetRadius = 1.0;

    /// <summary>Максимальный шаг анимации за кадр, с: защита от рывка после лага окна.</summary>
    public const float MaxStepSeconds = 0.25f;

    /// <summary>
    /// Угловая скорость вращения поверхности планеты, рад/с (≈0.022 — один оборот за ~4.8 минуты):
    /// диск заметно дрейфует, но не мельтешит.
    /// </summary>
    public const float PlanetSpinRadiansPerSecond = 0.022f;

    /// <summary>Амплитуда медленного покачивания камеры по рысканью, рад (около 2.3°).</summary>
    public const float CameraSwayYawAmplitude = 0.04f;

    /// <summary>Амплитуда медленного покачивания камеры по тангажу, рад (около 0.9°).</summary>
    public const float CameraSwayPitchAmplitude = 0.015f;

    /// <summary>Угловая скорость покачивания камеры, рад/с (полный цикл ≈ 114 с).</summary>
    public const float CameraSwayAngularSpeed = 0.055f;

    /// <summary>Интервал обновления 3D-вида в LowSpec, с (≈15 кадров/с вместо каждого кадра).</summary>
    public const float LowSpecFrameIntervalSeconds = 1.0f / 15.0f;

    /// <summary>Коэффициент масштаба процедурной луны (одно-планетные системы).</summary>
    public const float MoonScale = 0.24f;

    /// <summary>Скорость вращения второй планеты/луны, рад/с.</summary>
    public const float SecondarySpinRadiansPerSecond = 0.004f;

    /// <summary>Вероятность колец у ледяной планеты (газовый гигант получает кольца всегда).</summary>
    public const double IceRingProbability = 0.35;

    private const double Tau = Math.PI * 2.0;
    private const double PitchFrequencyFactor = 0.63;
    private const double PitchPhaseOffset = 1.1;
    private const ulong InitialSpinSalt = 0x4D454E555370696EUL; // "MENUSpin"
    private const ulong IceRingSalt = 0x4D454E5552696E67UL;     // "MENURing"
    private const int MinSampleSize = 8;
    private const int MaxSampleSize = 512;
    private const double RayEpsilon = 1e-9;

    private static readonly Vector3D Eye = new(0.0, 0.26, 1.67);

    /// <summary>
    /// Точка, куда смотрит камера: смещена влево от планеты, поэтому огромный диск оказывается
    /// справа, обрезан правым/верхним/нижним краем и оставляет левую колонку под меню.
    /// </summary>
    private static readonly Vector3D Target = new(-1.58, 0.04, 0.0);

    /// <summary>
    /// Направление на звезду: свет слева-сверху-чуть сзади, поэтому видимая часть диска
    /// освещена и подробна, а терминатор с тёмной ночной стороной проходит у правого края кадра.
    /// </summary>
    private static readonly Vector3D Sun = new Vector3D(-0.84, 0.44, -0.22).Normalized();

    /// <summary>Вторая планета/луна в разрыве неба между меню и лимбом планеты-героя.</summary>
    private static readonly Vector3D Secondary = new(-4.3, 2.1, -6.4);

    private static readonly CameraFrame Frame = CameraFrame.Create(Eye, Target);

    /// <summary>Позиция камеры относительно планеты в центре мира (радиус планеты = 1).</summary>
    public static Vector3D CameraEye => Eye;

    /// <summary>Точка, куда смотрит камера меню.</summary>
    public static Vector3D CameraTarget => Target;

    /// <summary>Центр планеты-героя в мировых координатах сцены меню.</summary>
    public static Vector3D PlanetCenter => Vector3D.Zero;

    /// <summary>Мировое направление НА звезду (для шейдеров поверхности и атмосферы).</summary>
    public static Vector3D SunDirection => Sun;

    /// <summary>Позиция второй планеты/луны в мировых координатах сцены меню.</summary>
    public static Vector3D SecondaryPosition => Secondary;

    /// <summary>Возвращает детерминированный начальный разворот поверхности планеты по её сиду, радианы [0; 2π).</summary>
    /// <param name="seed">Сид планеты.</param>
    /// <returns>Угол вокруг оси Y для меша поверхности.</returns>
    public static double InitialSpinAngle(ulong seed)
    {
        var rng = new DeterministicRandom(seed, InitialSpinSalt);
        return rng.NextDouble() * Tau;
    }

    /// <summary>
    /// Определяет, есть ли у планеты кольца: газовый гигант — всегда, ледяная — по сиду,
    /// остальные типы — без колец (кольцо у землеподобного мира читается как артефакт).
    /// </summary>
    /// <param name="type">Тип планеты.</param>
    /// <param name="seed">Сид планеты.</param>
    /// <returns><see langword="true"/>, если нужно создавать кольцевую систему.</returns>
    public static bool ShouldShowRings(PlanetType type, ulong seed)
    {
        if (type == PlanetType.GasGiant)
        {
            return true;
        }

        if (type != PlanetType.Ice)
        {
            return false;
        }

        var rng = new DeterministicRandom(seed, IceRingSalt);
        return rng.NextDouble() < IceRingProbability;
    }

    /// <summary>Углы покачивания камеры (рысканье, тангаж) в радианах для фазы времени.</summary>
    /// <param name="phaseSeconds">Фаза анимации, с (нечисловое значение трактуется как 0).</param>
    /// <returns>Пара (Yaw, Pitch) в радианах.</returns>
    public static (double Yaw, double Pitch) SwayAngles(double phaseSeconds)
    {
        double phase = double.IsFinite(phaseSeconds) ? phaseSeconds : 0.0;
        double baseAngle = phase * CameraSwayAngularSpeed;
        double yaw = Math.Sin(baseAngle) * CameraSwayYawAmplitude;
        double pitch = Math.Sin((baseAngle * PitchFrequencyFactor) + PitchPhaseOffset) * CameraSwayPitchAmplitude;
        return (yaw, pitch);
    }

    /// <summary>
    /// Ограничивает шаг анимации: отрицательные/NaN/∞ дают 0, слишком большие режутся
    /// до <see cref="MaxStepSeconds"/>, чтобы после лага планета не прыгала.
    /// </summary>
    /// <param name="deltaSeconds">Кадровое время, с.</param>
    /// <returns>Безопасный шаг в диапазоне [0; MaxStepSeconds].</returns>
    public static double SanitizeDelta(double deltaSeconds)
    {
        if (!double.IsFinite(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return 0.0;
        }

        return Math.Min(deltaSeconds, MaxStepSeconds);
    }

    /// <summary>
    /// Продвигает фазу анимации с защитой от рывков и заворачивает её в [0; 2π).
    /// </summary>
    /// <param name="phase">Текущая фаза, радианы (нечисловая сбрасывается в 0).</param>
    /// <param name="deltaSeconds">Прошедшее время, с.</param>
    /// <returns>Новая фаза в [0; 2π).</returns>
    public static double AdvancePhase(double phase, double deltaSeconds)
    {
        if (!double.IsFinite(phase))
        {
            phase = 0.0;
        }

        double next = phase + SanitizeDelta(deltaSeconds);
        if (!double.IsFinite(next))
        {
            return 0.0;
        }

        next %= Tau;
        if (next < 0.0)
        {
            next += Tau;
        }

        return next;
    }

    /// <summary>
    /// Накопитель кадров LowSpec: возвращает <see langword="true"/>, когда пора обновить 3D-вид
    /// (не чаще раза в <see cref="LowSpecFrameIntervalSeconds"/>); после лага не догоняет пачкой.
    /// </summary>
    /// <param name="elapsedSeconds">Накопленное время с последнего обновления, с (изменяется).</param>
    /// <param name="deltaSeconds">Кадровое время, с.</param>
    /// <returns><see langword="true"/> — в этом кадре нужно отрисовать 3D-вид один раз.</returns>
    public static bool ConsumeLowSpecFrame(ref double elapsedSeconds, double deltaSeconds)
    {
        double delta = SanitizeDelta(deltaSeconds);
        if (delta <= 0.0)
        {
            return false;
        }

        if (!double.IsFinite(elapsedSeconds) || elapsedSeconds < 0.0)
        {
            elapsedSeconds = 0.0;
        }

        elapsedSeconds += delta;
        if (elapsedSeconds < LowSpecFrameIntervalSeconds)
        {
            return false;
        }

        elapsedSeconds %= LowSpecFrameIntervalSeconds;
        return true;
    }

    /// <summary>
    /// Проецирует мировую точку в нормированные координаты кадра [0; 1].
    /// </summary>
    /// <param name="worldPoint">Точка в мировых координатах сцены меню.</param>
    /// <param name="screenX">Доля ширины кадра (0 — левый край, 1 — правый).</param>
    /// <param name="screenY">Доля высоты кадра (0 — верх, 1 — низ).</param>
    /// <returns><see langword="false"/>, если точка позади камеры.</returns>
    public static bool TryProjectPoint(Vector3D worldPoint, out double screenX, out double screenY)
    {
        Vector3D v = worldPoint - Eye;
        double depth = Vector3D.Dot(v, Frame.Forward);
        if (!(depth > RayEpsilon) || !double.IsFinite(depth))
        {
            screenX = 0.0;
            screenY = 0.0;
            return false;
        }

        double tanHalf = Math.Tan(FieldOfViewDegrees * Math.PI / 360.0);
        double tanHalfX = tanHalf * AspectRatio;
        double x = Vector3D.Dot(v, Frame.Right) / depth;
        double y = Vector3D.Dot(v, Frame.Up) / depth;
        screenX = ((x / tanHalfX) * 0.5) + 0.5;
        screenY = 0.5 - ((y / tanHalf) * 0.5);
        return double.IsFinite(screenX) && double.IsFinite(screenY);
    }

    /// <summary>
    /// Доля диска планеты, попавшая в кадр: трассирует лучи через сетку кадра и считает
    /// пересечения со сферой планеты (перспектива честная, как у камеры Godot).
    /// </summary>
    /// <param name="columns">Число столбцов выборки (клампится в [8; 512]).</param>
    /// <param name="rows">Число строк выборки (клампится в [8; 512]).</param>
    /// <returns>Доля пикселей диска в кадре от 0 до 1.</returns>
    public static double VisibleDiscFraction(int columns = 160, int rows = 120)
    {
        columns = Math.Clamp(columns, MinSampleSize, MaxSampleSize);
        rows = Math.Clamp(rows, MinSampleSize, MaxSampleSize);
        int hits = 0;
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                if (RayHitsPlanet(RayDirection(column, row, columns, rows)))
                {
                    hits++;
                }
            }
        }

        return (double)hits / (columns * rows);
    }

    /// <summary>
    /// Возвращает границы попавшей в кадр части диска планеты в нормированных координатах.
    /// </summary>
    /// <param name="columns">Число столбцов выборки (клампится в [8; 512]).</param>
    /// <param name="rows">Число строк выборки (клампится в [8; 512]).</param>
    /// <returns>Границы видимой части диска либо <see cref="ScreenDiscBounds.Empty"/>.</returns>
    public static ScreenDiscBounds ComputeDiscBounds(int columns = 160, int rows = 120)
    {
        columns = Math.Clamp(columns, MinSampleSize, MaxSampleSize);
        rows = Math.Clamp(rows, MinSampleSize, MaxSampleSize);
        double minX = double.PositiveInfinity;
        double maxX = double.NegativeInfinity;
        double minY = double.PositiveInfinity;
        double maxY = double.NegativeInfinity;
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                if (!RayHitsPlanet(RayDirection(column, row, columns, rows)))
                {
                    continue;
                }

                double x = (column + 0.5) / columns;
                double y = (row + 0.5) / rows;
                minX = Math.Min(minX, x);
                maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y);
                maxY = Math.Max(maxY, y);
            }
        }

        return double.IsFinite(minX)
            ? new ScreenDiscBounds(minX, maxX, minY, maxY)
            : ScreenDiscBounds.Empty;
    }

    private static Vector3D RayDirection(int column, int row, int columns, int rows)
    {
        double tanHalf = Math.Tan(FieldOfViewDegrees * Math.PI / 360.0);
        double tanHalfX = tanHalf * AspectRatio;
        double ndcX = ((2.0 * (column + 0.5) / columns) - 1.0) * tanHalfX;
        double ndcY = (1.0 - (2.0 * (row + 0.5) / rows)) * tanHalf;
        return (Frame.Forward + (Frame.Right * ndcX) + (Frame.Up * ndcY)).Normalized();
    }

    private static bool RayHitsPlanet(Vector3D direction)
    {
        // Сфера радиуса PlanetRadius в начале координат; камера снаружи (c > 0).
        double b = -Vector3D.Dot(direction, Eye);
        double c = Vector3D.Dot(Eye, Eye) - (PlanetRadius * PlanetRadius);
        double discriminant = (b * b) - c;
        return b > 0.0 && discriminant >= 0.0;
    }

    private readonly record struct CameraFrame(Vector3D Forward, Vector3D Right, Vector3D Up)
    {
        public static CameraFrame Create(Vector3D eye, Vector3D target)
        {
            Vector3D forward = (target - eye).Normalized();
            Vector3D right = Vector3D.Cross(forward, new Vector3D(0.0, 1.0, 0.0)).Normalized();
            Vector3D up = Vector3D.Cross(right, forward);
            return new CameraFrame(forward, right, up);
        }
    }
}
