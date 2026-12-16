using System;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Оптические свойства атмосферы: рэлеевское рассеяние, дымка, цвет неба, закат, видимость.</summary>
public sealed record AtmosphereOpticalProperties
{
    /// <summary>Рэлеевская оптическая толща на красном канале (вертикальный столб, безразмерная).</summary>
    public double RayleighOpticalDepthRed { get; init; }

    /// <summary>Рэлеевская оптическая толща на зелёном канале (вертикальный столб, безразмерная).</summary>
    public double RayleighOpticalDepthGreen { get; init; }

    /// <summary>Рэлеевская оптическая толща на синем канале (вертикальный столб, безразмерная).</summary>
    public double RayleighOpticalDepthBlue { get; init; }

    /// <summary>Рэлеевская оптическая толща в видимом диапазоне (зелёный канал).</summary>
    public double RayleighOpticalDepthVisible => RayleighOpticalDepthGreen;

    /// <summary>Оптическая толща газовой/аэрозольной дымки в столбе.</summary>
    public double GasHazeOpticalDepth { get; init; }

    /// <summary>Вклад облачных слоёв в оптическую толщу неба (взвешенный по покрытию, плотности и высоте).</summary>
    public double CloudSkyOpticalDepth { get; init; }

    /// <summary>Суммарная оптическая толща дымки и облаков, влияющая на цвет неба.</summary>
    public double HazeOpticalDepth => GasHazeOpticalDepth + CloudSkyOpticalDepth;

    /// <summary>Цвет рэлеевского рассеяния с учётом многократного рассеяния (хроматичность).</summary>
    public AtmosphereColor RayleighScatterColor { get; init; }

    /// <summary>Цвет газовой/аэрозольной дымки (взвешенное смешение оттенков видов).</summary>
    public AtmosphereColor GasHazeColor { get; init; }

    /// <summary>Цвет облачной дымки (взвешенное смешение цветов облачных слоёв).</summary>
    public AtmosphereColor CloudSkyColor { get; init; }

    /// <summary>Эффективный цвет дымки (газ + облака).</summary>
    public AtmosphereColor HazeColor { get; init; }

    /// <summary>Цвет неба в зените (display-referred RGB, 0..1).</summary>
    public AtmosphereColor SkyColorZenith { get; init; }

    /// <summary>Цвет неба у горизонта (display-referred RGB, 0..1).</summary>
    public AtmosphereColor SkyColorHorizon { get; init; }

    /// <summary>Цвет заката/терминатора (тёплый оттенок, display-referred RGB).</summary>
    public AtmosphereColor SunsetColor { get; init; }

    /// <summary>Яркость неба в зените (яркость sRGB-канала, 0..1).</summary>
    public double SkyLuminance01 { get; init; }

    /// <summary>Затенение прямого солнечного света дымкой/облаками: 1 − exp(−HazeOpticalDepth), 0..1.</summary>
    public double SunDimming01 { get; init; }

    /// <summary>Горизонтальная видимость у поверхности, км (0.05…500; 500 для вакуума).</summary>
    public double VisibilityKm { get; init; }
}

/// <summary>
/// Детерминированный вывод оптических свойств (цвет неба, дымка, видимость) из состава и колонки атмосферы.
/// </summary>
/// <remarks>
/// <para>
/// Рэлеевская оптическая толща: τ(λ) = τ⊕(λ)·(p/p⊕)·(g⊕/g)·(M⊕/M)·Σ xᵢ·wᵢ,
/// где τ⊕(450/550/650 нм) = 0.2269/0.100/0.0508, wᵢ — относительное рэлеевское рассеяние вида на молекулу.
/// Газовая дымка: 0.25·(p/p⊕)·(g⊕/g)·(M⊕/M)·Σ xᵢ·hazeᵢ; аэрозоли (пыль, пепел) — по массе столба:
/// m_столба = p·1000/g, вклад = m_столба·(xᵢ·Mᵢ/M)·k_экстинкции.
/// </para>
/// <para>
/// Цвет неба в зените: <c>C_zenith = C_rayleigh·exp(−4·τ_haze) + C_haze·(1 − exp(−4·τ_haze))</c>,
/// где C_haze — смесь газовой дымки и облачной дымки (оптическая толща облаков для неба —
/// 0.02·Σ OD·покрытие·плотность). Горизонт — та же формула с exp(−6·τ_haze) и чуть более светлым
/// оттенком дымки; закат — тёплый фильтр от смеси зенита и дымки. Для вакуума все цвета чёрные,
/// видимость — максимум (500 км).
/// </para>
/// <para>Все методы детерминированы, не используют состояние и генераторы случайных чисел.</para>
/// </remarks>
public static class AtmosphereOptics
{
    /// <summary>Эталонная рэлеевская оптическая толща Земли на красном канале (≈650 нм).</summary>
    public const double EarthRayleighRed = 0.0508;

    /// <summary>Эталонная рэлеевская оптическая толща Земли на зелёном канале (≈550 нм).</summary>
    public const double EarthRayleighGreen = 0.100;

    /// <summary>Эталонная рэлеевская оптическая толща Земли на синем канале (≈450 нм).</summary>
    public const double EarthRayleighBlue = 0.2269;

    /// <summary>Коэффициент газовой дымки к относительному числу молекул в столбе.</summary>
    public const double HazePerColumn = 0.25;

    /// <summary>Доля оптической толщи облачного слоя, влияющая на цвет неба.</summary>
    public const double CloudSkyFactor = 0.02;

    /// <summary>Показатель экспоненциального затухания рэлеевского цвета в зените дымкой.</summary>
    public const double ZenithHazeExtinction = 4.0;

    /// <summary>Показатель экспоненциального затухания рэлеевского цвета у горизонта дымкой.</summary>
    public const double HorizonHazeExtinction = 6.0;

    /// <summary>Коэффициент осветления рэлеевского цвета многократным рассеянием.</summary>
    public const double RayleighWhiteningFactor = 0.6;

    /// <summary>Базовое значение видимости для формулы Кошмидера, км.</summary>
    public const double VisibilityBaseKm = 120.0;

    /// <summary>Весовой коэффициент газовой дымки в видимости.</summary>
    public const double VisibilityGasHazeFactor = 45.0;

    /// <summary>Весовой коэффициент облачной дымки в видимости.</summary>
    public const double VisibilityCloudFactor = 20.0;

    /// <summary>Максимальная видимость (вакуум/предел), км.</summary>
    public const double MaxVisibilityKm = 500.0;

    /// <summary>Минимальная видимость, км.</summary>
    public const double MinVisibilityKm = 0.05;

    private static readonly AtmosphereColor DefaultHazeColor = new(0.88, 0.92, 1.0);

    /// <summary>
    /// Выводит оптические свойства из колонки; облачный профиль вычисляется автоматически.
    /// </summary>
    /// <param name="column">Колонка атмосферы.</param>
    /// <returns>Детерминированные оптические свойства.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="column"/> равен <see langword="null"/>.</exception>
    public static AtmosphereOpticalProperties Derive(AtmosphereColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);
        return Derive(column, AtmosphereCloudModel.Derive(column));
    }

    /// <summary>
    /// Выводит оптические свойства из колонки и уже вычисленного облачного профиля.
    /// </summary>
    /// <param name="column">Колонка атмосферы.</param>
    /// <param name="clouds">Облачный профиль.</param>
    /// <returns>Детерминированные оптические свойства.</returns>
    /// <exception cref="ArgumentNullException">Если любой аргумент равен <see langword="null"/>.</exception>
    public static AtmosphereOpticalProperties Derive(AtmosphereColumn column, AtmosphereCloudProfile clouds)
    {
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(clouds);
        AtmosphereColumn c = column.Clamped();
        if (c.IsAirless || c.MeanMolarMassGPerMol <= 0.0)
        {
            return new AtmosphereOpticalProperties
            {
                RayleighScatterColor = AtmosphereColor.Black,
                GasHazeColor = AtmosphereColor.Black,
                CloudSkyColor = AtmosphereColor.Black,
                HazeColor = AtmosphereColor.Black,
                SkyColorZenith = AtmosphereColor.Black,
                SkyColorHorizon = AtmosphereColor.Black,
                SunsetColor = AtmosphereColor.Black,
                SkyLuminance01 = 0.0,
                SunDimming01 = 0.0,
                VisibilityKm = MaxVisibilityKm,
            };
        }

        double columnFactor = (c.SurfacePressureKPa / AtmosphereColumn.StandardAtmosphereKPa)
            * (AtmosphereColumn.StandardGravityMps2 / c.SurfaceGravityMps2)
            * (AtmosphereColumn.EarthMeanMolarMassGPerMol / c.MeanMolarMassGPerMol);
        double columnMassKgM2 = c.SurfacePressureKPa * 1000.0 / c.SurfaceGravityMps2;

        double rayleighWeighted = 0.0;
        double gasHazeOpticalDepth = 0.0;
        double gasR = 0.0;
        double gasG = 0.0;
        double gasB = 0.0;
        AtmosphereComposition comp = c.Composition;
        for (int i = 0; i < comp.Shares.Count; i++)
        {
            AtmosphereGasShare share = comp.Shares[i];
            AtmosphereSpeciesInfo info = AtmosphereSpeciesTable.Get(share.Species);
            rayleighWeighted += share.MoleFraction * info.RayleighWeight;

            double contribution;
            if (info.IsAerosol)
            {
                double massFraction = share.MoleFraction * info.MolarMassGPerMol / c.MeanMolarMassGPerMol;
                double extinction = share.Species == AtmosphereSpecies.Ash
                    ? AtmosphereSpeciesTable.AshMassExtinctionM2PerKg
                    : AtmosphereSpeciesTable.DustMassExtinctionM2PerKg;
                contribution = columnMassKgM2 * massFraction * extinction;
            }
            else
            {
                contribution = HazePerColumn * columnFactor * share.MoleFraction * info.HazeWeight;
            }

            if (!double.IsFinite(contribution) || contribution <= 0.0)
            {
                continue;
            }

            gasHazeOpticalDepth += contribution;
            gasR += info.HazeTint.R * contribution;
            gasG += info.HazeTint.G * contribution;
            gasB += info.HazeTint.B * contribution;
        }

        double rayleighFactor = columnFactor * rayleighWeighted;
        double tauRed = EarthRayleighRed * rayleighFactor;
        double tauGreen = EarthRayleighGreen * rayleighFactor;
        double tauBlue = EarthRayleighBlue * rayleighFactor;

        AtmosphereColor gasHazeColor = gasHazeOpticalDepth > 0.0
            ? new AtmosphereColor(gasR / gasHazeOpticalDepth, gasG / gasHazeOpticalDepth, gasB / gasHazeOpticalDepth)
            : DefaultHazeColor;

        double cloudSkyOpticalDepth = 0.0;
        double cloudR = 0.0;
        double cloudG = 0.0;
        double cloudB = 0.0;
        for (int i = 0; i < clouds.Layers.Count; i++)
        {
            AtmosphereCloudLayer layer = clouds.Layers[i];
            double contribution = layer.OpticalDepth * layer.Coverage01 * layer.Density01 * CloudSkyFactor;
            if (!double.IsFinite(contribution) || contribution <= 0.0)
            {
                continue;
            }

            cloudSkyOpticalDepth += contribution;
            cloudR += layer.Color.R * contribution;
            cloudG += layer.Color.G * contribution;
            cloudB += layer.Color.B * contribution;
        }

        AtmosphereColor cloudSkyColor = cloudSkyOpticalDepth > 0.0
            ? new AtmosphereColor(cloudR / cloudSkyOpticalDepth, cloudG / cloudSkyOpticalDepth, cloudB / cloudSkyOpticalDepth)
            : AtmosphereColor.White;

        double hazeOpticalDepth = gasHazeOpticalDepth + cloudSkyOpticalDepth;
        AtmosphereColor hazeColor = hazeOpticalDepth > 0.0
            ? new AtmosphereColor(
                (gasR + cloudR) / hazeOpticalDepth,
                (gasG + cloudG) / hazeOpticalDepth,
                (gasB + cloudB) / hazeOpticalDepth)
            : DefaultHazeColor;

        AtmosphereColor rayleighChroma = AtmosphereColor.NormalizeChromaticity(tauRed, tauGreen, tauBlue);
        double whitening = 1.0 - Math.Exp(-RayleighWhiteningFactor * Math.Max(0.0, tauGreen));
        AtmosphereColor rayleighColor = rayleighChroma.Lerp(AtmosphereColor.White, whitening);

        double zenithAtt = Math.Exp(-ZenithHazeExtinction * hazeOpticalDepth);
        AtmosphereColor zenith = Mix(rayleighColor, zenithAtt, hazeColor, 1.0 - zenithAtt);

        double horizonAtt = Math.Exp(-HorizonHazeExtinction * hazeOpticalDepth);
        AtmosphereColor horizonHaze = hazeColor.Lerp(AtmosphereColor.White, 0.10);
        AtmosphereColor horizon = Mix(rayleighColor, horizonAtt, horizonHaze, 1.0 - horizonAtt);

        AtmosphereColor sunsetBase = zenith.Lerp(hazeColor, 0.5);
        var sunset = new AtmosphereColor(
            (sunsetBase.R * 1.15) + 0.10,
            (sunsetBase.G * 0.82) + 0.06,
            sunsetBase.B * 0.55);

        double visibility = VisibilityBaseKm / (1.0 + (VisibilityGasHazeFactor * gasHazeOpticalDepth) + (VisibilityCloudFactor * cloudSkyOpticalDepth));
        visibility = Math.Clamp(double.IsFinite(visibility) ? visibility : MinVisibilityKm, MinVisibilityKm, MaxVisibilityKm);

        return new AtmosphereOpticalProperties
        {
            RayleighOpticalDepthRed = tauRed,
            RayleighOpticalDepthGreen = tauGreen,
            RayleighOpticalDepthBlue = tauBlue,
            GasHazeOpticalDepth = gasHazeOpticalDepth,
            CloudSkyOpticalDepth = cloudSkyOpticalDepth,
            RayleighScatterColor = rayleighColor,
            GasHazeColor = gasHazeColor,
            CloudSkyColor = cloudSkyColor,
            HazeColor = hazeColor,
            SkyColorZenith = zenith,
            SkyColorHorizon = horizon,
            SunsetColor = sunset,
            SkyLuminance01 = zenith.Luminance,
            SunDimming01 = 1.0 - Math.Exp(-hazeOpticalDepth),
            VisibilityKm = visibility,
        };
    }

    private static AtmosphereColor Mix(AtmosphereColor a, double weightA, AtmosphereColor b, double weightB)
    {
        double wa = double.IsFinite(weightA) && weightA > 0.0 ? weightA : 0.0;
        double wb = double.IsFinite(weightB) && weightB > 0.0 ? weightB : 0.0;
        double total = wa + wb;
        if (total <= 0.0)
        {
            return AtmosphereColor.Black;
        }

        return new AtmosphereColor(
            ((a.R * wa) + (b.R * wb)) / total,
            ((a.G * wa) + (b.G * wb)) / total,
            ((a.B * wa) + (b.B * wb)) / total);
    }
}
