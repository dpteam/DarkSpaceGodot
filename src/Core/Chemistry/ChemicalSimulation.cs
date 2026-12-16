using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Chemistry;

/// <summary>Ячейка химической сетки: температура, объём, освещённость, радиационный фон и состав.</summary>
public sealed class ChemicalCell
{
    /// <summary>Температура ячейки, К.</summary>
    public double TemperatureK { get; set; } = ChemicalLimits.StandardTemperatureK;

    /// <summary>Объём ячейки, л.</summary>
    public double VolumeLiters { get; set; } = ChemicalLimits.DefaultVolumeLiters;

    /// <summary>Уровень освещённости 0..1 (для фотосинтеза).</summary>
    public double LightLevel01 { get; set; }

    /// <summary>Мощность дозы внешнего излучения в ячейке, Зв/ч (условие радиационных реакций).</summary>
    public double RadiationLevelSvPerHour { get; set; }

    /// <summary>Порции веществ в ячейке (отсортированы по идентификатору после шага).</summary>
    public List<MaterialState> Contents { get; } = new();

    /// <summary>Глубокая копия ячейки.</summary>
    public ChemicalCell Clone()
    {
        var copy = new ChemicalCell
        {
            TemperatureK = TemperatureK,
            VolumeLiters = VolumeLiters,
            LightLevel01 = LightLevel01,
            RadiationLevelSvPerHour = RadiationLevelSvPerHour,
        };
        for (int i = 0; i < Contents.Count; i++)
        {
            copy.Contents.Add(Contents[i] with { });
        }

        return copy;
    }
}

/// <summary>Детерминированное состояние химического мира: прямоугольная сетка ячеек.</summary>
public sealed class ChemicalState
{
    private ChemicalState(int width, int height)
    {
        Width = width;
        Height = height;
        Cells = new List<ChemicalCell>(width * height);
    }

    /// <summary>Ширина сетки (1..32).</summary>
    public int Width { get; }

    /// <summary>Высота сетки (1..32).</summary>
    public int Height { get; }

    /// <summary>Ячейки в построчном порядке: индекс = y * Width + x (y = 0 — верхний ряд).</summary>
    public List<ChemicalCell> Cells { get; }

    /// <summary>Создаёт пустую сетку заданного размера с одинаковой начальной температурой и объёмом.</summary>
    /// <param name="width">Ширина 1..32.</param>
    /// <param name="height">Высота 1..32.</param>
    /// <param name="temperatureK">Начальная температура, К (клампится).</param>
    /// <param name="volumeLiters">Объём каждой ячейки, л (клампится).</param>
    /// <exception cref="ArgumentOutOfRangeException">Размеры вне допустимых пределов или сетка больше 256 ячеек.</exception>
    public static ChemicalState Create(
        int width,
        int height,
        double temperatureK = ChemicalLimits.StandardTemperatureK,
        double volumeLiters = ChemicalLimits.DefaultVolumeLiters)
    {
        if (width < 1 || width > ChemicalLimits.MaxGridDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Ширина сетки должна быть в диапазоне 1..32.");
        }

        if (height < 1 || height > ChemicalLimits.MaxGridDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(height), "Высота сетки должна быть в диапазоне 1..32.");
        }

        if (width * height > ChemicalLimits.MaxGridCells)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Число ячеек сетки превышает лимит 256.");
        }

        double t = ChemicalLimits.ClampTemperature(temperatureK);
        double v = ChemicalLimits.ClampVolume(volumeLiters);
        var state = new ChemicalState(width, height);
        for (int i = 0; i < width * height; i++)
        {
            state.Cells.Add(new ChemicalCell { TemperatureK = t, VolumeLiters = v });
        }

        return state;
    }

    /// <summary>Проверяет, что координаты в пределах сетки.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y (0 — верх).</param>
    public bool IsInBounds(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

    /// <summary>Возвращает ячейку по координатам.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <exception cref="ArgumentOutOfRangeException">Координаты вне сетки.</exception>
    public ChemicalCell CellAt(int x, int y)
    {
        if (!IsInBounds(x, y))
        {
            throw new ArgumentOutOfRangeException(nameof(x), "Координаты ячейки вне сетки.");
        }

        return Cells[(y * Width) + x];
    }

    /// <summary>Изменяет температуру/объём/свет/радиационный фон ячейки с клампингом значений.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <param name="temperatureK">Температура, К.</param>
    /// <param name="volumeLiters">Объём, л (null — не менять).</param>
    /// <param name="lightLevel01">Освещённость 0..1 (null — не менять).</param>
    /// <param name="radiationLevelSvPerHour">Мощность дозы, Зв/ч (null — не менять).</param>
    public void SetCellEnvironment(
        int x,
        int y,
        double temperatureK,
        double? volumeLiters = null,
        double? lightLevel01 = null,
        double? radiationLevelSvPerHour = null)
    {
        ChemicalCell cell = CellAt(x, y);
        cell.TemperatureK = ChemicalLimits.ClampTemperature(temperatureK);
        if (volumeLiters.HasValue)
        {
            cell.VolumeLiters = ChemicalLimits.ClampVolume(volumeLiters.Value);
        }

        if (lightLevel01.HasValue)
        {
            cell.LightLevel01 = ChemicalLimits.ClampLight(lightLevel01.Value);
        }

        if (radiationLevelSvPerHour.HasValue)
        {
            cell.RadiationLevelSvPerHour = double.IsFinite(radiationLevelSvPerHour.Value)
                ? Math.Max(0.0, radiationLevelSvPerHour.Value)
                : 0.0;
        }
    }

    /// <summary>Суммарное количество субстанции по всем ячейкам, моль.</summary>
    /// <param name="substanceId">Идентификатор субстанции.</param>
    public double TotalAmountMol(string substanceId)
    {
        double total = 0.0;
        for (int i = 0; i < Cells.Count; i++)
        {
            ChemicalCell cell = Cells[i];
            for (int j = 0; j < cell.Contents.Count; j++)
            {
                if (string.Equals(cell.Contents[j].SubstanceId, substanceId, StringComparison.Ordinal))
                {
                    total += cell.Contents[j].AmountMol;
                }
            }
        }

        return total;
    }

    /// <summary>Глубокая копия состояния.</summary>
    public ChemicalState Clone()
    {
        var copy = new ChemicalState(Width, Height);
        for (int i = 0; i < Cells.Count; i++)
        {
            copy.Cells.Add(Cells[i].Clone());
        }

        return copy;
    }
}

/// <summary>Настройки численного шага химического движка.</summary>
/// <param name="HeatConductanceJPerKPerSecond">Теплопроводность между соседними ячейками, Дж/(К·с).</param>
/// <param name="GasRiseRatePerSecond">Скорость всплытия газа вверх, 1/с.</param>
/// <param name="ExplosionPressureThresholdKPa">Порог давления для учёта взрыва, кПа.</param>
public sealed record ChemicalSimulationOptions(
    double HeatConductanceJPerKPerSecond = ChemicalLimits.DefaultHeatConductanceJPerKPerSecond,
    double GasRiseRatePerSecond = ChemicalLimits.DefaultGasRiseRatePerSecond,
    double ExplosionPressureThresholdKPa = ChemicalLimits.ExplosionPressureThresholdKPa)
{
    /// <summary>Настройки по умолчанию.</summary>
    public static ChemicalSimulationOptions Default { get; } = new();
}

/// <summary>Результат одного шага химической симуляции.</summary>
/// <param name="IntegratedSeconds">Фактически проинтегрированное время, с (с учётом лимита подшагов).</param>
/// <param name="Substeps">Число выполненных подшагов.</param>
/// <param name="ReactionsApplied">Число применений правил реакций.</param>
/// <param name="PhaseChanges">Число фазовых переходов.</param>
/// <param name="Explosions">Число зафиксированных превышений порога давления.</param>
/// <param name="HeatReleasedKJ">Суммарный тепловой эффект реакций, кДж (может быть отрицательным).</param>
/// <param name="MaxPressureKPa">Максимальное давление по ячейкам после шага, кПа.</param>
/// <param name="MaxTemperatureK">Максимальная температура по ячейкам после шага, К.</param>
/// <param name="ComplexityLimited">Было ли время шага ограничено лимитом подшагов.</param>
public sealed record ChemicalStepResult(
    double IntegratedSeconds,
    int Substeps,
    int ReactionsApplied,
    int PhaseChanges,
    int Explosions,
    double HeatReleasedKJ,
    double MaxPressureKPa,
    double MaxTemperatureK,
    bool ComplexityLimited);

/// <summary>
/// Детерминированный движок химии в духе Sandboxels: реакции по фиксированному каталогу,
/// тепловыделение, фазовые переходы с теплотой, теплопроводность между ячейками и всплытие газов/дыма.
/// </summary>
public static class ChemicalSimulation
{
    private const double LightThreshold = 0.1;
    private const double MaxArrheniusFactor = 1000.0;

    /// <summary>Добавляет субстанцию в ячейку с учётом лимитов; возвращает <see langword="false"/> при отказе.</summary>
    /// <param name="state">Химическое состояние.</param>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <param name="substanceId">Идентификатор субстанции.</param>
    /// <param name="amountMol">Количество, моль (&gt; 0).</param>
    public static bool AddSubstance(ChemicalState state, int x, int y, string? substanceId, double amountMol)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!state.IsInBounds(x, y) || !double.IsFinite(amountMol) || amountMol <= 0.0)
        {
            return false;
        }

        if (!SubstanceCatalog.TryGet(substanceId, out Substance? substance) || substance is null)
        {
            return false;
        }

        ChemicalCell cell = state.CellAt(x, y);
        double amount = ChemicalLimits.ClampAmount(amountMol);
        if (amount <= 0.0)
        {
            return false;
        }

        int index = FindIndex(cell, substance.Id);
        if (index >= 0)
        {
            MaterialState existing = cell.Contents[index];
            double total = ChemicalLimits.ClampAmount(existing.AmountMol + amount);
            cell.Contents[index] = existing with { AmountMol = total, TemperatureK = cell.TemperatureK };
            return true;
        }

        if (cell.Contents.Count >= ChemicalLimits.MaxSpeciesPerCell)
        {
            return false;
        }

        MaterialPhase phase = substance.PhaseAt(cell.TemperatureK);
        cell.Contents.Add(new MaterialState(substance.Id, amount, phase, cell.TemperatureK));
        SortContents(cell);
        return true;
    }

    /// <summary>Удаляет часть субстанции из ячейки; возвращает фактически удалённое количество, моль.</summary>
    /// <param name="state">Химическое состояние.</param>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <param name="substanceId">Идентификатор субстанции.</param>
    /// <param name="amountMol">Желаемое количество, моль.</param>
    public static double RemoveSubstance(ChemicalState state, int x, int y, string? substanceId, double amountMol)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!state.IsInBounds(x, y) || !double.IsFinite(amountMol) || amountMol <= 0.0 || string.IsNullOrEmpty(substanceId))
        {
            return 0.0;
        }

        ChemicalCell cell = state.CellAt(x, y);
        int index = FindIndex(cell, substanceId!);
        if (index < 0)
        {
            return 0.0;
        }

        MaterialState existing = cell.Contents[index];
        double removed = Math.Min(existing.AmountMol, amountMol);
        double remaining = existing.AmountMol - removed;
        if (remaining <= ChemicalLimits.EpsilonMol)
        {
            cell.Contents.RemoveAt(index);
        }
        else
        {
            cell.Contents[index] = existing with { AmountMol = remaining };
        }

        return removed;
    }

    /// <summary>Давление газов в ячейке по уравнению состояния идеального газа, кПа.</summary>
    /// <param name="cell">Содержимое ячейки.</param>
    public static double GetPressureKPa(ChemicalCell cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        double gasMoles = 0.0;
        for (int i = 0; i < cell.Contents.Count; i++)
        {
            MaterialState material = cell.Contents[i];
            if (material.Phase == MaterialPhase.Gas)
            {
                gasMoles += Math.Max(0.0, material.AmountMol);
            }
        }

        double volume = ChemicalLimits.ClampVolume(cell.VolumeLiters);
        double temperature = ChemicalLimits.ClampTemperature(cell.TemperatureK);
        double pressure = gasMoles * ChemicalLimits.GasConstantKPaLPerMolK * temperature / volume;
        return double.IsFinite(pressure) && pressure > 0.0 ? pressure : 0.0;
    }

    /// <summary>Теплоёмкость ячейки (содержимое + эффективная теплоёмкость пустой ячейки), Дж/К.</summary>
    /// <param name="cell">Содержимое ячейки.</param>
    public static double GetHeatCapacityJPerK(ChemicalCell cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        double capacity = ChemicalLimits.EmptyCellHeatCapacityJPerK;
        for (int i = 0; i < cell.Contents.Count; i++)
        {
            MaterialState material = cell.Contents[i];
            if (!SubstanceCatalog.TryGet(material.SubstanceId, out Substance? substance) || substance is null)
            {
                continue;
            }

            double massKg = substance.MassKg(material.AmountMol);
            capacity += massKg * Math.Max(1.0, substance.SpecificHeatJPerKgK);
        }

        return capacity;
    }

    /// <summary>Выполняет детерминированный шаг химической симуляции с настройками по умолчанию.</summary>
    /// <param name="state">Химическое состояние (изменяется на месте).</param>
    /// <param name="dt">Шаг времени, с (нечисловое/≤ 0 игнорируется).</param>
    /// <returns>Статистика шага.</returns>
    public static ChemicalStepResult Step(ChemicalState state, double dt)
        => Step(state, dt, ChemicalSimulationOptions.Default);

    /// <summary>Выполняет детерминированный шаг химической симуляции.</summary>
    /// <param name="state">Химическое состояние (изменяется на месте).</param>
    /// <param name="dt">Шаг времени, с (нечисловое/≤ 0 игнорируется; ограничен лимитом подшагов).</param>
    /// <param name="options">Настройки шага или <see langword="null"/> для значений по умолчанию.</param>
    /// <returns>Статистика шага.</returns>
    public static ChemicalStepResult Step(ChemicalState state, double dt, ChemicalSimulationOptions? options)
    {
        ArgumentNullException.ThrowIfNull(state);
        ValidateState(state);
        options ??= ChemicalSimulationOptions.Default;
        double conductance = double.IsFinite(options.HeatConductanceJPerKPerSecond)
            ? Math.Max(0.0, options.HeatConductanceJPerKPerSecond)
            : ChemicalLimits.DefaultHeatConductanceJPerKPerSecond;
        double gasRiseRate = double.IsFinite(options.GasRiseRatePerSecond)
            ? Math.Max(0.0, options.GasRiseRatePerSecond)
            : ChemicalLimits.DefaultGasRiseRatePerSecond;
        double explosionThreshold = double.IsFinite(options.ExplosionPressureThresholdKPa) && options.ExplosionPressureThresholdKPa > 0.0
            ? options.ExplosionPressureThresholdKPa
            : ChemicalLimits.ExplosionPressureThresholdKPa;

        NormalizeContents(state);

        if (!double.IsFinite(dt) || dt <= 0.0)
        {
            return new ChemicalStepResult(0.0, 0, 0, 0, 0, 0.0, MaxPressure(state), MaxTemperature(state), false);
        }

        double maxIntegrated = ChemicalLimits.MaxSubstepsPerStep * ChemicalLimits.MaxSubstepSeconds;
        bool complexityLimited = dt > maxIntegrated;
        double integrated = Math.Min(dt, maxIntegrated);
        int substeps = (int)Math.Ceiling(integrated / ChemicalLimits.MaxSubstepSeconds);
        if (substeps < 1)
        {
            substeps = 1;
        }

        if (substeps > ChemicalLimits.MaxSubstepsPerStep)
        {
            substeps = ChemicalLimits.MaxSubstepsPerStep;
        }

        double dtSub = integrated / substeps;
        int reactionsApplied = 0;
        int phaseChanges = 0;
        int explosions = 0;
        double heatKJ = 0.0;

        for (int sub = 0; sub < substeps; sub++)
        {
            for (int pass = 0; pass < ChemicalLimits.MaxReactionPassesPerSubstep; pass++)
            {
                bool appliedInPass = false;
                IReadOnlyList<ReactionRule> rules = ReactionCatalog.All;
                for (int r = 0; r < rules.Count; r++)
                {
                    ReactionRule rule = rules[r];
                    for (int c = 0; c < state.Cells.Count; c++)
                    {
                        ChemicalCell cell = state.Cells[c];
                        if (cell.Contents.Count == 0)
                        {
                            continue;
                        }

                        if (TryApplyRule(cell, rule, dtSub, out double releasedKJ))
                        {
                            reactionsApplied++;
                            heatKJ += releasedKJ;
                            appliedInPass = true;
                        }
                    }
                }

                if (!appliedInPass)
                {
                    break;
                }
            }

            phaseChanges += ApplyPhaseTransitions(state);
            ApplyHeatConduction(state, dtSub, conductance);
            ApplyGasAdvection(state, dtSub, gasRiseRate);
            NormalizeContents(state);

            for (int c = 0; c < state.Cells.Count; c++)
            {
                if (GetPressureKPa(state.Cells[c]) > explosionThreshold)
                {
                    explosions++;
                }
            }
        }

        return new ChemicalStepResult(
            integrated,
            substeps,
            reactionsApplied,
            phaseChanges,
            explosions,
            heatKJ,
            MaxPressure(state),
            MaxTemperature(state),
            complexityLimited);
    }

    /// <summary>Синхронизирует температуру порций с ячейкой, сортирует и объединяет состав.</summary>
    /// <param name="state">Химическое состояние.</param>
    public static void NormalizeState(ChemicalState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ValidateState(state);
        NormalizeContents(state);
    }

    private static void ValidateState(ChemicalState state)
    {
        if (state.Width < 1 || state.Width > ChemicalLimits.MaxGridDimension
            || state.Height < 1 || state.Height > ChemicalLimits.MaxGridDimension
            || state.Width * state.Height > ChemicalLimits.MaxGridCells
            || state.Cells is null
            || state.Cells.Count != state.Width * state.Height)
        {
            throw new InvalidOperationException("Повреждённое состояние химической сетки.");
        }
    }

    private static void NormalizeContents(ChemicalState state)
    {
        for (int c = 0; c < state.Cells.Count; c++)
        {
            ChemicalCell cell = state.Cells[c];
            cell.TemperatureK = ChemicalLimits.ClampTemperature(cell.TemperatureK);
            cell.VolumeLiters = ChemicalLimits.ClampVolume(cell.VolumeLiters);
            cell.LightLevel01 = ChemicalLimits.ClampLight(cell.LightLevel01);
            cell.RadiationLevelSvPerHour = double.IsFinite(cell.RadiationLevelSvPerHour)
                ? Math.Max(0.0, cell.RadiationLevelSvPerHour)
                : 0.0;

            var cleaned = new List<MaterialState>(cell.Contents.Count);
            for (int i = 0; i < cell.Contents.Count; i++)
            {
                MaterialState material = cell.Contents[i];
                if (string.IsNullOrEmpty(material.SubstanceId) || !SubstanceCatalog.Contains(material.SubstanceId))
                {
                    continue;
                }

                double amount = ChemicalLimits.ClampAmount(material.AmountMol);
                if (amount <= ChemicalLimits.EpsilonMol)
                {
                    continue;
                }

                bool merged = false;
                for (int j = 0; j < cleaned.Count; j++)
                {
                    if (string.Equals(cleaned[j].SubstanceId, material.SubstanceId, StringComparison.Ordinal))
                    {
                        cleaned[j] = cleaned[j] with
                        {
                            AmountMol = ChemicalLimits.ClampAmount(cleaned[j].AmountMol + amount),
                            TemperatureK = cell.TemperatureK,
                        };
                        merged = true;
                        break;
                    }
                }

                if (!merged)
                {
                    cleaned.Add(material with { AmountMol = amount, TemperatureK = cell.TemperatureK });
                }
            }

            if (cleaned.Count > ChemicalLimits.MaxSpeciesPerCell)
            {
                throw new InvalidOperationException("Превышен лимит числа субстанций в ячейке.");
            }

            cell.Contents.Clear();
            cell.Contents.AddRange(cleaned);
            SortContents(cell);
            for (int i = 0; i < cell.Contents.Count; i++)
            {
                cell.Contents[i] = cell.Contents[i] with { TemperatureK = cell.TemperatureK };
            }
        }
    }

    private static void SortContents(ChemicalCell cell)
    {
        cell.Contents.Sort((a, b) => string.CompareOrdinal(a.SubstanceId, b.SubstanceId));
    }

    private static int FindIndex(ChemicalCell cell, string substanceId)
    {
        for (int i = 0; i < cell.Contents.Count; i++)
        {
            if (string.Equals(cell.Contents[i].SubstanceId, substanceId, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static double GetAmount(ChemicalCell cell, string substanceId)
    {
        int index = FindIndex(cell, substanceId);
        return index >= 0 ? cell.Contents[index].AmountMol : 0.0;
    }

    private static bool TryApplyRule(ChemicalCell cell, ReactionRule rule, double dtSub, out double releasedKJ)
    {
        releasedKJ = 0.0;
        ReactionConditions conditions = rule.Conditions;
        double temperature = cell.TemperatureK;
        if (conditions.MinTemperatureK > 0.0 && temperature < conditions.MinTemperatureK)
        {
            return false;
        }

        if (temperature > conditions.MaxTemperatureK)
        {
            return false;
        }

        double pressure = GetPressureKPa(cell);
        if (conditions.MinPressureKPa > 0.0 && pressure < conditions.MinPressureKPa)
        {
            return false;
        }

        if (conditions.MinRadiationSvPerHour > 0.0 && cell.RadiationLevelSvPerHour < conditions.MinRadiationSvPerHour)
        {
            return false;
        }

        if (conditions.RequiresLight && cell.LightLevel01 < LightThreshold)
        {
            return false;
        }

        if (conditions.CatalystId is not null && GetAmount(cell, conditions.CatalystId) <= ChemicalLimits.EpsilonMol)
        {
            return false;
        }

        double maxExtent = double.PositiveInfinity;
        for (int i = 0; i < rule.Reactants.Count; i++)
        {
            ReactionTerm term = rule.Reactants[i];
            double present = GetAmount(cell, term.SubstanceId);
            double possible = present / term.Coefficient;
            if (possible < maxExtent)
            {
                maxExtent = possible;
            }
        }

        if (!double.IsFinite(maxExtent) || maxExtent <= ChemicalLimits.EpsilonMol)
        {
            return false;
        }

        double rateFactor = ArrheniusFactor(conditions, temperature);
        double rate = conditions.BaseRatePerSecond * rateFactor;
        double fraction = 1.0 - Math.Exp(-rate * dtSub);
        if (!double.IsFinite(fraction) || fraction <= 0.0)
        {
            return false;
        }

        fraction = Math.Clamp(fraction, 0.0, 1.0);
        double extent = maxExtent * fraction;
        if (extent <= ChemicalLimits.EpsilonMol)
        {
            return false;
        }

        // Расход реагентов.
        for (int i = 0; i < rule.Reactants.Count; i++)
        {
            ReactionTerm term = rule.Reactants[i];
            double consumed = term.Coefficient * extent;
            int index = FindIndex(cell, term.SubstanceId);
            if (index < 0)
            {
                continue;
            }

            MaterialState material = cell.Contents[index];
            double remaining = material.AmountMol - consumed;
            if (remaining <= ChemicalLimits.EpsilonMol)
            {
                cell.Contents.RemoveAt(index);
            }
            else
            {
                cell.Contents[index] = material with { AmountMol = remaining };
            }
        }

        // Образование продуктов.
        for (int i = 0; i < rule.Products.Count; i++)
        {
            ReactionTerm term = rule.Products[i];
            double produced = term.Coefficient * extent;
            int index = FindIndex(cell, term.SubstanceId);
            if (index >= 0)
            {
                MaterialState existing = cell.Contents[index];
                cell.Contents[index] = existing with
                {
                    AmountMol = ChemicalLimits.ClampAmount(existing.AmountMol + produced),
                    TemperatureK = cell.TemperatureK,
                };
                continue;
            }

            if (cell.Contents.Count >= ChemicalLimits.MaxSpeciesPerCell)
            {
                throw new InvalidOperationException("Превышен лимит числа субстанций в ячейке при реакции.");
            }

            Substance product = SubstanceCatalog.Get(term.SubstanceId);
            cell.Contents.Add(new MaterialState(
                term.SubstanceId,
                ChemicalLimits.ClampAmount(produced),
                product.PhaseAt(cell.TemperatureK),
                cell.TemperatureK));
        }

        SortContents(cell);

        double heatJ = rule.HeatReleaseKJPerMol * extent * 1000.0;
        double capacity = GetHeatCapacityJPerK(cell);
        if (double.IsFinite(heatJ) && capacity > 0.0)
        {
            cell.TemperatureK = ChemicalLimits.ClampTemperature(cell.TemperatureK + (heatJ / capacity));
            releasedKJ = rule.HeatReleaseKJPerMol * extent;
        }

        SyncTemperatures(cell);
        return true;
    }

    private static double ArrheniusFactor(ReactionConditions conditions, double temperatureK)
    {
        double activationKJ = double.IsFinite(conditions.ActivationEnergyKJPerMol)
            ? Math.Max(0.0, conditions.ActivationEnergyKJPerMol)
            : 0.0;
        if (activationKJ <= 0.0)
        {
            return 1.0;
        }

        double t = Math.Max(1.0, temperatureK);
        double reference = conditions.MinTemperatureK > 0.0 ? conditions.MinTemperatureK : ChemicalLimits.StandardTemperatureK;
        const double gasConstantJ = 8.314462618;
        double exponent = -(activationKJ * 1000.0 / gasConstantJ) * ((1.0 / t) - (1.0 / reference));
        if (exponent > 50.0)
        {
            return MaxArrheniusFactor;
        }

        if (exponent < -50.0)
        {
            return 0.0;
        }

        double factor = Math.Exp(exponent);
        return double.IsFinite(factor) ? Math.Clamp(factor, 0.0, MaxArrheniusFactor) : 0.0;
    }

    private static int ApplyPhaseTransitions(ChemicalState state)
    {
        int count = 0;
        for (int c = 0; c < state.Cells.Count; c++)
        {
            ChemicalCell cell = state.Cells[c];
            for (int i = 0; i < cell.Contents.Count; i++)
            {
                MaterialState material = cell.Contents[i];
                if (!SubstanceCatalog.TryGet(material.SubstanceId, out Substance? substance) || substance is null)
                {
                    continue;
                }

                MaterialPhase target = TargetPhase(substance, cell.TemperatureK, material.Phase);
                if (target == material.Phase || target == MaterialPhase.Plasma)
                {
                    continue;
                }

                double capacity = GetHeatCapacityJPerK(cell);
                bool heating = PhaseRank(target) > PhaseRank(material.Phase);
                if (heating)
                {
                    double boundary = target == MaterialPhase.Gas ? substance.BoilingPointK : substance.MeltingPointK;
                    double latent = (target == MaterialPhase.Gas
                        ? substance.LatentHeatVaporizationKJPerMol
                        : substance.LatentHeatFusionKJPerMol) * 1000.0 * material.AmountMol;
                    if (capacity > 0.0 && double.IsFinite(latent) && latent > 0.0)
                    {
                        double dropped = cell.TemperatureK - (latent / capacity);
                        cell.TemperatureK = ChemicalLimits.ClampTemperature(Math.Max(boundary, dropped));
                    }
                }
                else
                {
                    double boundary = material.Phase == MaterialPhase.Gas ? substance.BoilingPointK : substance.MeltingPointK;
                    double latent = (material.Phase == MaterialPhase.Gas
                        ? substance.LatentHeatVaporizationKJPerMol
                        : substance.LatentHeatFusionKJPerMol) * 1000.0 * material.AmountMol;
                    if (capacity > 0.0 && double.IsFinite(latent) && latent > 0.0)
                    {
                        double raised = cell.TemperatureK + (latent / capacity);
                        cell.TemperatureK = ChemicalLimits.ClampTemperature(Math.Min(boundary, raised));
                    }
                }

                cell.Contents[i] = material with { Phase = target, TemperatureK = cell.TemperatureK };
                count++;
                SyncTemperatures(cell);
            }
        }

        return count;
    }

    private static MaterialPhase TargetPhase(Substance substance, double temperatureK, MaterialPhase current)
    {
        if (substance.IsSubliming)
        {
            if (temperatureK < substance.BoilingPointK)
            {
                return MaterialPhase.Solid;
            }

            if (temperatureK > substance.BoilingPointK)
            {
                return MaterialPhase.Gas;
            }

            return current;
        }

        if (temperatureK < substance.MeltingPointK)
        {
            return MaterialPhase.Solid;
        }

        if (temperatureK > substance.BoilingPointK)
        {
            return MaterialPhase.Gas;
        }

        if (temperatureK == substance.MeltingPointK)
        {
            return current == MaterialPhase.Solid || current == MaterialPhase.Liquid ? current : MaterialPhase.Liquid;
        }

        if (temperatureK == substance.BoilingPointK)
        {
            return current == MaterialPhase.Gas || current == MaterialPhase.Liquid ? current : MaterialPhase.Gas;
        }

        return MaterialPhase.Liquid;
    }

    private static int PhaseRank(MaterialPhase phase) => phase switch
    {
        MaterialPhase.Solid => 0,
        MaterialPhase.Liquid => 1,
        MaterialPhase.Gas => 2,
        _ => 3,
    };

    private static void ApplyHeatConduction(ChemicalState state, double dtSub, double conductance)
    {
        if (conductance <= 0.0 || state.Cells.Count <= 1)
        {
            return;
        }

        int count = state.Cells.Count;
        var deltaEnergy = new double[count];
        for (int y = 0; y < state.Height; y++)
        {
            for (int x = 0; x < state.Width; x++)
            {
                int a = (y * state.Width) + x;
                if (x + 1 < state.Width)
                {
                    Exchange(state, a, a + 1, dtSub, conductance, deltaEnergy);
                }

                if (y + 1 < state.Height)
                {
                    Exchange(state, a, a + state.Width, dtSub, conductance, deltaEnergy);
                }
            }
        }

        for (int i = 0; i < count; i++)
        {
            if (deltaEnergy[i] == 0.0)
            {
                continue;
            }

            ChemicalCell cell = state.Cells[i];
            double capacity = GetHeatCapacityJPerK(cell);
            if (capacity > 0.0)
            {
                cell.TemperatureK = ChemicalLimits.ClampTemperature(cell.TemperatureK + (deltaEnergy[i] / capacity));
            }
        }
    }

    private static void Exchange(
        ChemicalState state,
        int a,
        int b,
        double dtSub,
        double conductance,
        double[] deltaEnergy)
    {
        ChemicalCell aa = state.Cells[a];
        ChemicalCell bb = state.Cells[b];
        double ta = ChemicalLimits.ClampTemperature(aa.TemperatureK);
        double tb = ChemicalLimits.ClampTemperature(bb.TemperatureK);
        if (ta == tb)
        {
            return;
        }

        double capA = GetHeatCapacityJPerK(aa);
        double capB = GetHeatCapacityJPerK(bb);
        double coefficient = Math.Min(conductance * dtSub, 0.25 * Math.Min(capA, capB));
        double energy = coefficient * (ta - tb);
        deltaEnergy[a] -= energy;
        deltaEnergy[b] += energy;
    }

    private static void ApplyGasAdvection(ChemicalState state, double dtSub, double riseRate)
    {
        if (riseRate <= 0.0 || state.Height <= 1)
        {
            return;
        }

        double fraction = 1.0 - Math.Exp(-riseRate * dtSub);
        if (!double.IsFinite(fraction) || fraction <= 0.0)
        {
            return;
        }

        fraction = Math.Clamp(fraction, 0.0, 1.0);
        var transfers = new List<GasTransfer>();
        for (int y = state.Height - 1; y >= 1; y--)
        {
            for (int x = 0; x < state.Width; x++)
            {
                ChemicalCell cell = state.CellAt(x, y);
                for (int i = 0; i < cell.Contents.Count; i++)
                {
                    MaterialState material = cell.Contents[i];
                    if (material.Phase != MaterialPhase.Gas || material.AmountMol <= ChemicalLimits.EpsilonMol)
                    {
                        continue;
                    }

                    double moved = material.AmountMol * fraction;
                    if (moved > ChemicalLimits.EpsilonMol)
                    {
                        transfers.Add(new GasTransfer(x, y, material.SubstanceId, moved));
                    }
                }
            }
        }

        for (int i = 0; i < transfers.Count; i++)
        {
            GasTransfer transfer = transfers[i];
            ChemicalCell source = state.CellAt(transfer.X, transfer.Y);
            ChemicalCell target = state.CellAt(transfer.X, transfer.Y - 1);
            int sourceIndex = FindIndex(source, transfer.SubstanceId);
            if (sourceIndex < 0)
            {
                continue;
            }

            int targetIndex = FindIndex(target, transfer.SubstanceId);
            if (targetIndex < 0 && target.Contents.Count >= ChemicalLimits.MaxSpeciesPerCell)
            {
                continue;
            }

            MaterialState sourceMaterial = source.Contents[sourceIndex];
            double actual = Math.Min(sourceMaterial.AmountMol, transfer.AmountMol);
            if (actual <= ChemicalLimits.EpsilonMol)
            {
                continue;
            }

            double remaining = sourceMaterial.AmountMol - actual;
            if (remaining <= ChemicalLimits.EpsilonMol)
            {
                source.Contents.RemoveAt(sourceIndex);
            }
            else
            {
                source.Contents[sourceIndex] = sourceMaterial with { AmountMol = remaining };
            }

            if (targetIndex >= 0)
            {
                MaterialState targetMaterial = target.Contents[targetIndex];
                target.Contents[targetIndex] = targetMaterial with
                {
                    AmountMol = ChemicalLimits.ClampAmount(targetMaterial.AmountMol + actual),
                    TemperatureK = target.TemperatureK,
                };
            }
            else
            {
                Substance substance = SubstanceCatalog.Get(transfer.SubstanceId);
                MaterialPhase phase = substance.PhaseAt(target.TemperatureK);
                target.Contents.Add(new MaterialState(substance.Id, actual, phase, target.TemperatureK));
                SortContents(target);
            }
        }
    }

    private static void SyncTemperatures(ChemicalCell cell)
    {
        for (int i = 0; i < cell.Contents.Count; i++)
        {
            cell.Contents[i] = cell.Contents[i] with { TemperatureK = cell.TemperatureK };
        }
    }

    private static double MaxPressure(ChemicalState state)
    {
        double max = 0.0;
        for (int i = 0; i < state.Cells.Count; i++)
        {
            double pressure = GetPressureKPa(state.Cells[i]);
            if (pressure > max)
            {
                max = pressure;
            }
        }

        return max;
    }

    private static double MaxTemperature(ChemicalState state)
    {
        double max = 0.0;
        for (int i = 0; i < state.Cells.Count; i++)
        {
            double temperature = state.Cells[i].TemperatureK;
            if (double.IsFinite(temperature) && temperature > max)
            {
                max = temperature;
            }
        }

        return max;
    }

    private readonly record struct GasTransfer(int X, int Y, string SubstanceId, double AmountMol);
}
