using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Systems.MultiStar;

/// <summary>
/// Валидация устойчивости иерархических кратных систем с детерминированными предупреждениями.
/// </summary>
/// <remarks>
/// <para>
/// Иерархическая устойчивость проверяется критерием Мардлинга — Аарсета для копланарных
/// иерархий (с поправкой на взаимное наклонение): отношение перицентра внешней орбиты к
/// апоцентру внутренней должно превышать
/// <c>2.8·((1+q)(1+e_out))^(2/5)·(1−e_out)^(−6/5)·(1−0.3·i/π)</c>, где <c>q = m_inner/m_outer</c>.
/// </para>
/// <para>
/// Дополнительно проверяются пересечение орбит, столкновения/контактные пары, экстремальные
/// эксцентриситеты, большие взаимные наклонения, согласованность периода с третьим законом
/// Кеплера и устойчивость габитальных зон. Уровни <see cref="MultiStarStabilitySeverity.Warning"/>
/// и <see cref="MultiStarStabilitySeverity.Error"/> делают отчёт неустойчивым; Info — нет.
/// </para>
/// </remarks>
public static class MultiStarStability
{
    /// <summary>Порог экстремального эксцентриситета.</summary>
    public const double ExtremeEccentricityThreshold = 0.9;

    /// <summary>Порог большого взаимного наклонения, рад (40°).</summary>
    public const double HighMutualInclinationRadians = 40.0 * Math.PI / 180.0;

    /// <summary>Допуск согласованности периода Кеплера (относительный).</summary>
    public const double KeplerTolerance = 1.0e-6;

    /// <summary>Порог столкновения: перицентр ≤ этого множителя суммы радиусов.</summary>
    public const double CollisionRadiusFactor = 1.02;

    /// <summary>Порог контактной пары: перицентр ≤ этого множителя суммы радиусов.</summary>
    public const double ContactRadiusFactor = 1.25;

    /// <summary>
    /// Пороговое отношение перицентра внешней орбиты к апоцентру внутренней (Мардлинг — Аарсет).
    /// </summary>
    /// <param name="innerMass">Суммарная масса внутренней подсистемы.</param>
    /// <param name="outerMass">Масса внешнего компаньона (соседней подсистемы).</param>
    /// <param name="outerEccentricity">Эксцентриситет внешней орбиты.</param>
    /// <param name="mutualInclinationRadians">Взаимное наклонение орбит, рад.</param>
    public static double HierarchyThresholdRatio(
        double innerMass,
        double outerMass,
        double outerEccentricity,
        double mutualInclinationRadians)
    {
        if (!(innerMass > 0.0) || !(outerMass > 0.0) || !double.IsFinite(innerMass) || !double.IsFinite(outerMass))
        {
            return double.PositiveInfinity;
        }

        double q = innerMass / outerMass;
        double e = Math.Clamp(double.IsFinite(outerEccentricity) ? outerEccentricity : 0.0, 0.0, 0.95);
        double inclination = double.IsFinite(mutualInclinationRadians) ? Math.Abs(mutualInclinationRadians) : 0.0;
        double inclinationFactor = Math.Clamp(1.0 - (0.3 * inclination / Math.PI), 0.5, 1.0);
        double massFactor = Math.Pow((1.0 + q) * (1.0 + e), 0.4);
        double eccFactor = Math.Pow(1.0 - e, -1.2);
        return 2.8 * massFactor * eccFactor * inclinationFactor;
    }

    /// <summary>Валидирует систему и возвращает детерминированно отсортированный отчёт.</summary>
    /// <param name="system">Кратная система.</param>
    /// <returns>Отчёт с предупреждениями; <see cref="MultiStarStabilityReport.IsStable"/> истинно при отсутствии Warning/Error.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public static MultiStarStabilityReport Validate(MultiStarSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        var report = new MultiStarStabilityReport();
        var warnings = report.Warnings;

        if (system.Stars.Count < MultiStarGenerator.MinStars || system.Stars.Count > MultiStarGenerator.MaxStars)
        {
            warnings.Add(new MultiStarStabilityWarning
            {
                Code = MultiStarStabilityCode.InvalidStar,
                Severity = MultiStarStabilitySeverity.Error,
                Scope = "system",
                Message = string.Create(CultureInfo.InvariantCulture, $"Число звёзд {system.Stars.Count} вне диапазона 2..5."),
                Measured = system.Stars.Count,
                Limit = MultiStarGenerator.MaxStars,
            });
        }

        ValidateStars(system, warnings);
        ValidateOrbits(system, warnings);
        ValidateZones(system, warnings);

        warnings.Sort((a, b) =>
        {
            int byScope = string.CompareOrdinal(a.Scope, b.Scope);
            if (byScope != 0)
            {
                return byScope;
            }

            int byCode = ((int)a.Code).CompareTo((int)b.Code);
            if (byCode != 0)
            {
                return byCode;
            }

            int bySeverity = ((int)a.Severity).CompareTo((int)b.Severity);
            return bySeverity != 0 ? bySeverity : string.CompareOrdinal(a.Message, b.Message);
        });

        return report;
    }

    private static void ValidateStars(MultiStarSystem system, List<MultiStarStabilityWarning> warnings)
    {
        for (int i = 0; i < system.Stars.Count; i++)
        {
            MultiStarStar star = system.Stars[i];
            string scope = string.IsNullOrEmpty(star.Id) ? "star-" + i.ToString(CultureInfo.InvariantCulture) : star.Id;
            bool invalid = false;
            if (!double.IsFinite(star.MassSolar) || star.MassSolar <= 0.0)
            {
                invalid = true;
            }

            if (!double.IsFinite(star.RadiusSolar) || star.RadiusSolar <= 0.0)
            {
                invalid = true;
            }

            if (!double.IsFinite(star.LuminositySolar) || star.LuminositySolar < 0.0)
            {
                invalid = true;
            }

            if (!double.IsFinite(star.TemperatureK) || star.TemperatureK < 0.0)
            {
                invalid = true;
            }

            if (invalid)
            {
                warnings.Add(new MultiStarStabilityWarning
                {
                    Code = MultiStarStabilityCode.InvalidStar,
                    Severity = MultiStarStabilitySeverity.Error,
                    Scope = scope,
                    Message = "Некорректные масса/радиус/температура/светимость звезды.",
                    Measured = star.MassSolar,
                    Limit = MultiStarCatalog.MinMassSolar,
                });
            }
        }
    }

    private static void ValidateOrbits(MultiStarSystem system, List<MultiStarStabilityWarning> warnings)
    {
        if (system.Orbits.Count == 0)
        {
            warnings.Add(new MultiStarStabilityWarning
            {
                Code = MultiStarStabilityCode.InvalidOrbit,
                Severity = MultiStarStabilitySeverity.Error,
                Scope = "system",
                Message = "В системе отсутствуют орбитальные узлы.",
                Measured = 0.0,
                Limit = 1.0,
            });
            return;
        }

        bool hasRoot = false;
        for (int i = 0; i < system.Orbits.Count; i++)
        {
            MultiStarOrbit orbit = system.Orbits[i];
            string scope = string.IsNullOrEmpty(orbit.Id) ? "orbit-" + i.ToString(CultureInfo.InvariantCulture) : orbit.Id;
            if (orbit.ParentOrbitIndex < 0)
            {
                hasRoot = true;
            }

            bool invalid = false;
            if (orbit.Index != i)
            {
                invalid = true;
            }

            if (!ValidateChild(system, orbit.PrimaryIsStar, orbit.PrimaryIndex) || !ValidateChild(system, orbit.SecondaryIsStar, orbit.SecondaryIndex))
            {
                invalid = true;
            }

            if (!double.IsFinite(orbit.SemiMajorAxisAu) || orbit.SemiMajorAxisAu <= 0.0)
            {
                invalid = true;
            }

            if (!double.IsFinite(orbit.Eccentricity) || orbit.Eccentricity < 0.0 || orbit.Eccentricity >= 1.0)
            {
                invalid = true;
            }

            if (!double.IsFinite(orbit.PrimaryMassSolar) || orbit.PrimaryMassSolar <= 0.0 ||
                !double.IsFinite(orbit.SecondaryMassSolar) || orbit.SecondaryMassSolar <= 0.0 ||
                !double.IsFinite(orbit.TotalMassSolar) || orbit.TotalMassSolar <= 0.0 ||
                Math.Abs((orbit.PrimaryMassSolar + orbit.SecondaryMassSolar) - orbit.TotalMassSolar) > 1.0e-6 * Math.Max(1.0, orbit.TotalMassSolar))
            {
                invalid = true;
            }

            if (!double.IsFinite(orbit.PeriodYears) || orbit.PeriodYears <= 0.0)
            {
                invalid = true;
            }

            if (invalid)
            {
                warnings.Add(new MultiStarStabilityWarning
                {
                    Code = MultiStarStabilityCode.InvalidOrbit,
                    Severity = MultiStarStabilitySeverity.Error,
                    Scope = scope,
                    Message = "Некорректные элементы орбиты или ссылки на детей.",
                    Measured = orbit.SemiMajorAxisAu,
                    Limit = 0.0,
                });
                continue;
            }

            double expectedPeriod = KeplerMechanics.PeriodYears(orbit.SemiMajorAxisAu, orbit.TotalMassSolar);
            if (Math.Abs(orbit.PeriodYears - expectedPeriod) > KeplerTolerance * Math.Max(1.0, expectedPeriod))
            {
                warnings.Add(new MultiStarStabilityWarning
                {
                    Code = MultiStarStabilityCode.KeplerMismatch,
                    Severity = MultiStarStabilitySeverity.Warning,
                    Scope = scope,
                    Message = "Период орбиты не согласуется с третьим законом Кеплера.",
                    Measured = orbit.PeriodYears,
                    Limit = expectedPeriod,
                });
            }

            if (orbit.Eccentricity >= ExtremeEccentricityThreshold)
            {
                warnings.Add(new MultiStarStabilityWarning
                {
                    Code = MultiStarStabilityCode.ExtremeEccentricity,
                    Severity = MultiStarStabilitySeverity.Warning,
                    Scope = scope,
                    Message = "Экстремальный эксцентриситет орбиты (≥ 0.9).",
                    Measured = orbit.Eccentricity,
                    Limit = ExtremeEccentricityThreshold,
                });
            }

            if (orbit.PrimaryIsStar && orbit.SecondaryIsStar)
            {
                MultiStarStar primary = system.Stars[orbit.PrimaryIndex];
                MultiStarStar secondary = system.Stars[orbit.SecondaryIndex];
                double radiusSum = primary.RadiusAu + secondary.RadiusAu;
                double periastron = orbit.SemiMajorAxisAu * (1.0 - orbit.Eccentricity);
                if (radiusSum > 0.0 && periastron <= radiusSum * CollisionRadiusFactor)
                {
                    warnings.Add(new MultiStarStabilityWarning
                    {
                        Code = MultiStarStabilityCode.StellarCollision,
                        Severity = MultiStarStabilitySeverity.Warning,
                        Scope = scope,
                        Message = "Звёзды соприкасаются или сталкиваются на перицентре.",
                        Measured = periastron,
                        Limit = radiusSum * CollisionRadiusFactor,
                    });
                }
                else if (radiusSum > 0.0 && periastron <= radiusSum * ContactRadiusFactor)
                {
                    warnings.Add(new MultiStarStabilityWarning
                    {
                        Code = MultiStarStabilityCode.ContactBinary,
                        Severity = MultiStarStabilitySeverity.Info,
                        Scope = scope,
                        Message = "Тесная/контактная пара: перицентр близок к сумме радиусов.",
                        Measured = periastron,
                        Limit = radiusSum * ContactRadiusFactor,
                    });
                }
            }

            if (orbit.ParentOrbitIndex >= 0)
            {
                if (orbit.ParentOrbitIndex >= system.Orbits.Count)
                {
                    warnings.Add(new MultiStarStabilityWarning
                    {
                        Code = MultiStarStabilityCode.InvalidOrbit,
                        Severity = MultiStarStabilitySeverity.Error,
                        Scope = scope,
                        Message = "Родительский индекс орбиты вне диапазона.",
                        Measured = orbit.ParentOrbitIndex,
                        Limit = system.Orbits.Count - 1,
                    });
                    continue;
                }

                MultiStarOrbit parent = system.Orbits[orbit.ParentOrbitIndex];
                double mutualInclination = Math.Abs(orbit.InclinationRadians - parent.InclinationRadians);
                if (mutualInclination > HighMutualInclinationRadians)
                {
                    warnings.Add(new MultiStarStabilityWarning
                    {
                        Code = MultiStarStabilityCode.HighMutualInclination,
                        Severity = MultiStarStabilitySeverity.Warning,
                        Scope = scope,
                        Message = "Большое взаимное наклонение с родительской орбитой (риск механизма Козаи — Лидова).",
                        Measured = mutualInclination,
                        Limit = HighMutualInclinationRadians,
                    });
                }

                if (parent.SemiMajorAxisAu > 0.0 && parent.Eccentricity >= 0.0 && parent.Eccentricity < 1.0 && orbit.SemiMajorAxisAu > 0.0)
                {
                    double parentPeriastron = parent.SemiMajorAxisAu * (1.0 - parent.Eccentricity);
                    double childApoastron = orbit.SemiMajorAxisAu * (1.0 + orbit.Eccentricity);
                    double ratio = childApoastron > 0.0 ? parentPeriastron / childApoastron : 0.0;
                    double siblingMass = GetSiblingMass(parent, orbit);
                    double threshold = HierarchyThresholdRatio(orbit.TotalMassSolar, siblingMass, parent.Eccentricity, mutualInclination);
                    if (ratio < 1.0)
                    {
                        warnings.Add(new MultiStarStabilityWarning
                        {
                            Code = MultiStarStabilityCode.OrbitCrossing,
                            Severity = MultiStarStabilitySeverity.Warning,
                            Scope = scope,
                            Message = "Перицентр родительской орбиты меньше апоцентра дочерней — орбиты пересекаются.",
                            Measured = ratio,
                            Limit = 1.0,
                        });
                    }

                    if (double.IsFinite(threshold) && ratio < threshold)
                    {
                        warnings.Add(new MultiStarStabilityWarning
                        {
                            Code = MultiStarStabilityCode.HierarchyTooTight,
                            Severity = MultiStarStabilitySeverity.Warning,
                            Scope = scope,
                            Message = "Иерархия слишком тесная по критерию Мардлинга — Аарсета.",
                            Measured = ratio,
                            Limit = threshold,
                        });
                    }
                }
            }
        }

        if (!hasRoot)
        {
            AddMissingRoot(system, warnings);
        }
    }

    private static void AddMissingRoot(MultiStarSystem system, List<MultiStarStabilityWarning> warnings)
    {
        // Если корень не найден (например, все ParentOrbitIndex заданы положительными), отмечаем это.
        bool anyRoot = false;
        for (int i = 0; i < system.Orbits.Count; i++)
        {
            if (system.Orbits[i].ParentOrbitIndex < 0)
            {
                anyRoot = true;
                break;
            }
        }

        if (!anyRoot)
        {
            warnings.Add(new MultiStarStabilityWarning
            {
                Code = MultiStarStabilityCode.InvalidOrbit,
                Severity = MultiStarStabilitySeverity.Error,
                Scope = "system",
                Message = "В иерархии отсутствует корневой узел (ParentOrbitIndex = −1).",
                Measured = system.Orbits.Count,
                Limit = 1.0,
            });
        }
    }

    private static void ValidateZones(MultiStarSystem system, List<MultiStarStabilityWarning> warnings)
    {
        for (int i = 0; i < system.Zones.Count; i++)
        {
            MultiStarPlanetZone zone = system.Zones[i];
            string scope = string.IsNullOrEmpty(zone.Id) ? "zone-" + i.ToString(CultureInfo.InvariantCulture) : zone.Id;
            if (!zone.HasHabitableZone)
            {
                continue;
            }

            if (zone.Kind == PlanetOrbitZoneKind.SType)
            {
                if (!zone.HabitableZoneFullyStable)
                {
                    warnings.Add(new MultiStarStabilityWarning
                    {
                        Code = MultiStarStabilityCode.HabitableZoneOutsideStableZone,
                        Severity = MultiStarStabilitySeverity.Info,
                        Scope = scope,
                        Message = zone.HabitableZonePartiallyStable
                            ? "Габитальная зона S-type частично выходит за устойчивую область."
                            : "Габитальная зона S-type полностью лежит вне устойчивой области.",
                        Measured = zone.HabitableZoneOuterAu,
                        Limit = zone.StableOuterAu,
                    });
                }
            }
            else
            {
                if (zone.HabitableZoneInnerAu < zone.StableInnerAu)
                {
                    warnings.Add(new MultiStarStabilityWarning
                    {
                        Code = MultiStarStabilityCode.CircumbinaryZoneUnstable,
                        Severity = MultiStarStabilitySeverity.Info,
                        Scope = scope,
                        Message = !zone.HabitableZoneFullyStable
                            ? "Габитальная зона P-type пересекает внутренний предел устойчивости."
                            : "Габитальная зона P-type у внутреннего края устойчивости.",
                        Measured = zone.HabitableZoneInnerAu,
                        Limit = zone.StableInnerAu,
                    });
                }
                else if (!zone.HabitableZoneFullyStable)
                {
                    warnings.Add(new MultiStarStabilityWarning
                    {
                        Code = MultiStarStabilityCode.CircumbinaryZoneUnstable,
                        Severity = MultiStarStabilitySeverity.Info,
                        Scope = scope,
                        Message = "Габитальная зона P-type ограничена внешним пределом устойчивости.",
                        Measured = zone.HabitableZoneOuterAu,
                        Limit = zone.StableOuterAu,
                    });
                }
            }
        }
    }

    private static bool ValidateChild(MultiStarSystem system, bool isStar, int childIndex)
    {
        if (isStar)
        {
            return childIndex >= 0 && childIndex < system.Stars.Count;
        }

        return childIndex >= 0 && childIndex < system.Orbits.Count;
    }

    private static double GetSiblingMass(MultiStarOrbit parent, MultiStarOrbit child)
    {
        if (!parent.PrimaryIsStar && parent.PrimaryIndex == child.Index)
        {
            return parent.SecondaryMassSolar;
        }

        if (!parent.SecondaryIsStar && parent.SecondaryIndex == child.Index)
        {
            return parent.PrimaryMassSolar;
        }

        // Повреждённая ссылка: оцениваем массу соседа как остаток массы родителя.
        return Math.Max(0.0, parent.TotalMassSolar - child.TotalMassSolar);
    }
}
