using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Доля одного вида в молярном (объёмном) составе атмосферы.</summary>
/// <param name="Species">Вид атмосферы.</param>
/// <param name="MoleFraction">Молярная (объёмная) доля в составе; сумма долей нормированной композиции равна 1.</param>
public readonly record struct AtmosphereGasShare(AtmosphereSpecies Species, double MoleFraction);

/// <summary>
/// Неизменяемый нормированный молярный (объёмный) состав атмосферы.
/// </summary>
/// <remarks>
/// <para>
/// Доли хранятся в молярных (объёмных) долях; сумма долей непустого состава равна 1 (с точностью
/// машинной арифметики). Отрицательные и нефинитные доли отбрасываются, дубликаты видов суммируются,
/// затем смесь нормируется. Пустой состав (<see cref="Empty"/>) — вакуум/безвоздушный мир.
/// </para>
/// <para>
/// Порядок долей детерминирован и не зависит от порядка входных элементов: сортировка по значению
/// <see cref="AtmosphereSpecies"/>. Класс не использует состояние, время и генераторы случайных чисел.
/// </para>
/// </remarks>
public sealed class AtmosphereComposition : IEquatable<AtmosphereComposition>
{
    private readonly AtmosphereGasShare[] _shares;
    private readonly ReadOnlyCollection<AtmosphereGasShare> _readOnlyShares;

    private AtmosphereComposition(AtmosphereGasShare[] shares)
    {
        _shares = shares;
        _readOnlyShares = Array.AsReadOnly(shares);
        double molarMass = 0.0;
        double weightedGamma = 0.0;
        for (int i = 0; i < shares.Length; i++)
        {
            AtmosphereSpeciesInfo info = AtmosphereSpeciesTable.Get(shares[i].Species);
            molarMass += shares[i].MoleFraction * info.MolarMassGPerMol;
            weightedGamma += shares[i].MoleFraction * info.AdiabaticIndex;
        }

        MeanMolarMassGPerMol = molarMass;
        AdiabaticIndex = weightedGamma > 0.0 ? weightedGamma : 1.4;
    }

    /// <summary>Пустой состав (вакуум, безвоздушный мир).</summary>
    public static AtmosphereComposition Empty { get; } = new(Array.Empty<AtmosphereGasShare>());

    /// <summary>Доли видов в порядке возрастания <see cref="AtmosphereSpecies"/>.</summary>
    public IReadOnlyList<AtmosphereGasShare> Shares => _readOnlyShares;

    /// <summary>Количество видов с ненулевой долей.</summary>
    public int Count => _shares.Length;

    /// <summary>Истина для пустого состава (нет ни одного вида).</summary>
    public bool IsEmpty => _shares.Length == 0;

    /// <summary>Сумма молярных долей: 1 для непустого состава, 0 для пустого.</summary>
    public double TotalMoleFraction
    {
        get
        {
            double sum = 0.0;
            for (int i = 0; i < _shares.Length; i++)
            {
                sum += _shares[i].MoleFraction;
            }

            return sum;
        }
    }

    /// <summary>Средняя молярная масса смеси, г/моль (0 для пустого состава).</summary>
    public double MeanMolarMassGPerMol { get; }

    /// <summary>Средний показатель адиабаты смеси (1.4 для пустого состава).</summary>
    public double AdiabaticIndex { get; }

    /// <summary>Наиболее распространённый вид (с максимальной долей) или <see langword="null"/> для пустого состава.</summary>
    public AtmosphereSpecies? MajorSpecies
    {
        get
        {
            if (_shares.Length == 0)
            {
                return null;
            }

            AtmosphereSpecies best = _shares[0].Species;
            double bestFraction = _shares[0].MoleFraction;
            for (int i = 1; i < _shares.Length; i++)
            {
                if (_shares[i].MoleFraction > bestFraction)
                {
                    best = _shares[i].Species;
                    bestFraction = _shares[i].MoleFraction;
                }
            }

            return best;
        }
    }

    /// <summary>Машиночитаемый слаг состава (например, <c>co2-n2-so2</c>); пустая строка для вакуума.</summary>
    public string CompositionCode
    {
        get
        {
            if (_shares.Length == 0)
            {
                return string.Empty;
            }

            var builder = new StringBuilder();
            for (int i = 0; i < _shares.Length; i++)
            {
                if (i > 0)
                {
                    builder.Append('-');
                }

                builder.Append(AtmosphereSpeciesTable.Get(_shares[i].Species).Formula.ToLowerInvariant());
            }

            return builder.ToString();
        }
    }

    /// <summary>Краткое русское описание состава с долями (детерминированный формат, инвариантная культура).</summary>
    public string Description
    {
        get
        {
            if (_shares.Length == 0)
            {
                return "вакуум";
            }

            var builder = new StringBuilder();
            for (int i = 0; i < _shares.Length; i++)
            {
                AtmosphereSpeciesInfo info = AtmosphereSpeciesTable.Get(_shares[i].Species);
                double percent = _shares[i].MoleFraction * 100.0;
                if (i > 0)
                {
                    builder.Append(", ");
                }

                if (percent >= 0.01)
                {
                    builder.Append(info.Formula);
                    builder.Append(' ');
                    builder.Append(percent.ToString("0.##", CultureInfo.InvariantCulture));
                    builder.Append(" %");
                }
                else
                {
                    builder.Append(info.Formula);
                    builder.Append(' ');
                    builder.Append(FormatPpm(_shares[i].MoleFraction * 1e6));
                    builder.Append(" ppm");
                }
            }

            return builder.ToString();
        }
    }

    /// <summary>Нормирует и прижимает доли, возвращая новую композицию (дубликаты суммируются).</summary>
    /// <param name="parts">Пары «вид — доля» (отрицательные и нефинитные доли игнорируются).</param>
    /// <returns>Нормированная композиция; <see cref="Empty"/>, если положительных долей нет.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="parts"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если встретился неизвестный вид.</exception>
    public static AtmosphereComposition Create(IEnumerable<AtmosphereGasShare> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        var acc = new double[AtmosphereSpeciesTable.Count];
        foreach (AtmosphereGasShare part in parts)
        {
            EnsureDefined(part.Species);
            double value = part.MoleFraction;
            if (!double.IsFinite(value) || value <= 0.0)
            {
                continue;
            }

            acc[(int)part.Species] += value;
        }

        return FromAccumulator(acc);
    }

    /// <summary>Создаёт нормированную композицию из пар «вид — доля».</summary>
    /// <param name="parts">Пары «вид — доля».</param>
    /// <returns>Нормированная композиция.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="parts"/> равен <see langword="null"/>.</exception>
    public static AtmosphereComposition FromParts(params (AtmosphereSpecies Species, double Fraction)[] parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        return Create(ConvertParts(parts, 1.0));
    }

    /// <summary>Создаёт нормированную композицию из концентраций в ppm (1 ppm = 10⁻⁶ молярной доли).</summary>
    /// <param name="parts">Пары «вид — концентрация в ppm».</param>
    /// <returns>Нормированная композиция.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="parts"/> равен <see langword="null"/>.</exception>
    public static AtmosphereComposition FromPpm(params (AtmosphereSpecies Species, double Ppm)[] parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        return Create(ConvertParts(parts, 1e-6));
    }

    /// <summary>Возвращает молярную долю вида (0, если вида нет в составе).</summary>
    /// <param name="species">Вид атмосферы.</param>
    /// <returns>Молярная доля в [0, 1].</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если вид не определён.</exception>
    public double GetFraction(AtmosphereSpecies species)
    {
        EnsureDefined(species);
        for (int i = 0; i < _shares.Length; i++)
        {
            if (_shares[i].Species == species)
            {
                return _shares[i].MoleFraction;
            }
        }

        return 0.0;
    }

    /// <summary>Возвращает концентрацию вида в ppm (млн⁻¹).</summary>
    /// <param name="species">Вид атмосферы.</param>
    /// <returns>Концентрация в ppm.</returns>
    public double GetPpm(AtmosphereSpecies species) => GetFraction(species) * 1e6;

    /// <summary>Проверяет наличие вида с ненулевой долей.</summary>
    /// <param name="species">Вид атмосферы.</param>
    /// <returns><see langword="true"/>, если вид присутствует.</returns>
    public bool Contains(AtmosphereSpecies species) => GetFraction(species) > 0.0;

    /// <summary>Возвращает новую нормированную композицию с добавленной (или вычтенной) долей вида.</summary>
    /// <param name="species">Вид атмосферы.</param>
    /// <param name="deltaFraction">Прибавка к доле (отрицательная — вычитание; итог прижимается к ≥ 0).</param>
    /// <returns>Новая нормированная композиция.</returns>
    public AtmosphereComposition WithAdded(AtmosphereSpecies species, double deltaFraction)
    {
        EnsureDefined(species);
        var acc = new double[AtmosphereSpeciesTable.Count];
        for (int i = 0; i < _shares.Length; i++)
        {
            acc[(int)_shares[i].Species] = _shares[i].MoleFraction;
        }

        double delta = double.IsFinite(deltaFraction) ? deltaFraction : 0.0;
        acc[(int)species] = Math.Max(0.0, acc[(int)species] + delta);
        return FromAccumulator(acc);
    }

    /// <summary>Мягко нормализует композицию (отбрасывает нефинитные/отрицательные доли и пересчитывает сумму к 1).</summary>
    /// <returns>Нормированная композиция (для корректной композиции — эквивалентная копия).</returns>
    public AtmosphereComposition Clamped() => FromAccumulator(BuildAccumulator());

    /// <summary>
    /// Внутренняя фабрика для уже проверенных нормированных долей (без повторного деления на сумму —
    /// сохраняет бит-в-бит значения при JSON round-trip).
    /// </summary>
    /// <param name="shares">Доли видов (уже прошедшие строгую проверку).</param>
    /// <returns>Композиция с точными долями.</returns>
    internal static AtmosphereComposition FromNormalizedShares(IEnumerable<AtmosphereGasShare> shares)
    {
        ArgumentNullException.ThrowIfNull(shares);
        var acc = new double[AtmosphereSpeciesTable.Count];
        foreach (AtmosphereGasShare part in shares)
        {
            EnsureDefined(part.Species);
            if (double.IsFinite(part.MoleFraction) && part.MoleFraction > 0.0)
            {
                acc[(int)part.Species] += part.MoleFraction;
            }
        }

        int count = 0;
        for (int i = 0; i < acc.Length; i++)
        {
            if (acc[i] > 0.0)
            {
                count++;
            }
        }

        if (count == 0)
        {
            return Empty;
        }

        var sorted = new AtmosphereGasShare[count];
        int index = 0;
        for (int i = 0; i < acc.Length; i++)
        {
            if (acc[i] > 0.0)
            {
                sorted[index++] = new AtmosphereGasShare((AtmosphereSpecies)i, acc[i]);
            }
        }

        return new AtmosphereComposition(sorted);
    }

    /// <inheritdoc/>
    public bool Equals(AtmosphereComposition? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null || other._shares.Length != _shares.Length)
        {
            return false;
        }

        for (int i = 0; i < _shares.Length; i++)
        {
            if (_shares[i].Species != other._shares[i].Species || _shares[i].MoleFraction != other._shares[i].MoleFraction)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Внутренний аккумулятор долей по индексу вида (для производных расчётов).</summary>
    internal double[] BuildAccumulator()
    {
        var acc = new double[AtmosphereSpeciesTable.Count];
        for (int i = 0; i < _shares.Length; i++)
        {
            acc[(int)_shares[i].Species] = _shares[i].MoleFraction;
        }

        return acc;
    }

    private static AtmosphereComposition FromAccumulator(double[] acc)
    {
        double total = 0.0;
        for (int i = 0; i < acc.Length; i++)
        {
            if (double.IsFinite(acc[i]) && acc[i] > 0.0)
            {
                total += acc[i];
            }
        }

        if (total <= 0.0 || !double.IsFinite(total))
        {
            return Empty;
        }

        int count = 0;
        for (int i = 0; i < acc.Length; i++)
        {
            if (double.IsFinite(acc[i]) && acc[i] > 0.0)
            {
                count++;
            }
        }

        // Для уже нормированной смеси сохраняем точные доли (идемпотентность Clamped и стабильность JSON).
        bool alreadyNormalized = Math.Abs(total - 1.0) <= 1.0e-12;
        var shares = new AtmosphereGasShare[count];
        int index = 0;
        for (int i = 0; i < acc.Length; i++)
        {
            if (double.IsFinite(acc[i]) && acc[i] > 0.0)
            {
                double fraction = alreadyNormalized ? acc[i] : acc[i] / total;
                shares[index++] = new AtmosphereGasShare((AtmosphereSpecies)i, fraction);
            }
        }

        return new AtmosphereComposition(shares);
    }

    private static IEnumerable<AtmosphereGasShare> ConvertParts((AtmosphereSpecies Species, double Value)[] parts, double scale)
    {
        var shares = new AtmosphereGasShare[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            shares[i] = new AtmosphereGasShare(parts[i].Species, parts[i].Value * scale);
        }

        return shares;
    }

    private static void EnsureDefined(AtmosphereSpecies species)
    {
        if (!AtmosphereSpeciesTable.IsDefined(species))
        {
            throw new ArgumentOutOfRangeException(nameof(species), species, "Неизвестный вид атмосферы.");
        }
    }

    private static string FormatPpm(double ppm)
    {
        if (ppm >= 100.0)
        {
            return ppm.ToString("0", CultureInfo.InvariantCulture);
        }

        if (ppm >= 1.0)
        {
            return ppm.ToString("0.#", CultureInfo.InvariantCulture);
        }

        if (ppm >= 0.01)
        {
            return ppm.ToString("0.##", CultureInfo.InvariantCulture);
        }

        return ppm.ToString("0.###E+0", CultureInfo.InvariantCulture);
    }
}
