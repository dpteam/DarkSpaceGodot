using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Unique;

/// <summary>Строка «подпись — значение» на панели механики.</summary>
public sealed class UniquePanelStat
{
    /// <summary>Подпись.</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>Значение (уже отформатировано в инвариантной культуре).</summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>Акцент строки.</summary>
    public bool Highlight { get; set; }
}

/// <summary>Точка ломаной/графика в нормированных координатах [0; 1] × [0; 1].</summary>
public readonly record struct UniquePanelPoint(double X, double Y);

/// <summary>
/// Самодостаточная модель отрисовки панели необычной механики: только данные, без движковых типов
/// и без ссылок на состояние мира. Панель <c>UniqueMechanicsPanel</c> лишь рисует эту модель.
/// </summary>
/// <remarks>
/// Все поля нормализуются <see cref="Clamped"/>: доли зажимаются в [0; 1], точки — в [0; 1]×[0; 1],
/// сетка обрезается/дополняется до <see cref="GridWidth"/>×<see cref="GridHeight"/>, серия — до
/// <see cref="MaxSeriesPoints"/> значений в [0; 1]. Модель детерминирована: одинаковый прогон даёт
/// одинаковую модель.
/// </remarks>
public sealed class UniquePanelModel
{
    /// <summary>Максимальное число точек ломаной.</summary>
    public const int MaxPathPoints = 64;

    /// <summary>Максимальное число точек графика-серии.</summary>
    public const int MaxSeriesPoints = 64;

    /// <summary>Максимальное число строк статистики.</summary>
    public const int MaxStats = 8;

    /// <summary>Максимальный размер сетки по ширине.</summary>
    public const int MaxGridWidth = 24;

    /// <summary>Максимальный размер сетки по высоте.</summary>
    public const int MaxGridHeight = 18;

    /// <summary>Максимальное число примечаний.</summary>
    public const int MaxNotes = 4;

    /// <summary>Вид механики.</summary>
    public UniqueMechanicKind Kind { get; set; }

    /// <summary>Тип иллюстрации.</summary>
    public UniquePanelVisual Visual { get; set; }

    /// <summary>Тон панели.</summary>
    public UniquePanelTone Tone { get; set; }

    /// <summary>Заголовок панели.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Подзаголовок/состояние.</summary>
    public string Subtitle { get; set; } = string.Empty;

    /// <summary>Строки статистики.</summary>
    public List<UniquePanelStat> Stats { get; set; } = new();

    /// <summary>Примечания (риски, последствия, подсказки).</summary>
    public List<string> Notes { get; set; } = new();

    /// <summary>Доля основной шкалы [0; 1].</summary>
    public double GaugeFraction { get; set; }

    /// <summary>Подпись основной шкалы.</summary>
    public string GaugeLabel { get; set; } = string.Empty;

    /// <summary>Ломаная траектории/descriptive линии в нормированных координатах.</summary>
    public List<UniquePanelPoint> Path { get; set; } = new();

    /// <summary>Положение тела/фокуса орбиты на панели [0; 1] × [0; 1] (для слингшота).</summary>
    public UniquePanelPoint Focus { get; set; } = new(0.5, 0.5);

    /// <summary>Ширина эхо-сетки (0 — сетки нет).</summary>
    public int GridWidth { get; set; }

    /// <summary>Высота эхо-сетки (0 — сетки нет).</summary>
    public int GridHeight { get; set; }

    /// <summary>Ячейки сетки: 0 — порода, 1 — полость, 2 — металл, 3 — пустота/шум.</summary>
    public byte[] GridCells { get; set; } = Array.Empty<byte>();

    /// <summary>Раскрыта ли ячейка пингом.</summary>
    public bool[] GridRevealed { get; set; } = Array.Empty<bool>();

    /// <summary>Нормированная серия цены [0; 1] для графика.</summary>
    public double[] Series { get; set; } = Array.Empty<double>();

    /// <summary>Положение стартовой цены на графике [0; 1].</summary>
    public double SeriesMid { get; set; } = 0.5;

    /// <summary>Нижняя подсказка панели (клавиши/действие).</summary>
    public string Footer { get; set; } = string.Empty;

    /// <summary>Возвращает нормализованную копию модели.</summary>
    public UniquePanelModel Clamped()
    {
        var copy = new UniquePanelModel
        {
            Kind = UniqueMechanicsCatalog.Normalize(Kind),
            Visual = Enum.IsDefined(Visual) ? Visual : UniquePanelVisual.None,
            Tone = Enum.IsDefined(Tone) ? Tone : UniquePanelTone.Neutral,
            Title = UniqueFormat.Truncate(Title, 64),
            Subtitle = UniqueFormat.Truncate(Subtitle, 96),
            GaugeFraction = UniqueFormat.Fraction(GaugeFraction),
            GaugeLabel = UniqueFormat.Truncate(GaugeLabel, 48),
            GridWidth = Math.Clamp(GridWidth, 0, MaxGridWidth),
            GridHeight = Math.Clamp(GridHeight, 0, MaxGridHeight),
            SeriesMid = UniqueFormat.Fraction(SeriesMid),
            Focus = ClampPoint(Focus),
            Footer = UniqueFormat.Truncate(Footer, 120),
        };

        if (Stats is not null)
        {
            foreach (UniquePanelStat? stat in Stats)
            {
                if (stat is null || copy.Stats.Count >= MaxStats)
                {
                    continue;
                }

                copy.Stats.Add(new UniquePanelStat
                {
                    Label = UniqueFormat.Truncate(stat.Label, 32),
                    Value = UniqueFormat.Truncate(stat.Value, 40),
                    Highlight = stat.Highlight,
                });
            }
        }

        if (Notes is not null)
        {
            foreach (string? note in Notes)
            {
                if (copy.Notes.Count >= MaxNotes)
                {
                    break;
                }

                string text = UniqueFormat.Truncate(note, 96);
                if (text.Length > 0)
                {
                    copy.Notes.Add(text);
                }
            }
        }

        if (Path is not null)
        {
            foreach (UniquePanelPoint point in Path)
            {
                if (copy.Path.Count >= MaxPathPoints)
                {
                    break;
                }

                copy.Path.Add(ClampPoint(point));
            }
        }

        int gridLength = copy.GridWidth * copy.GridHeight;
        if (gridLength > 0)
        {
            copy.GridCells = new byte[gridLength];
            copy.GridRevealed = new bool[gridLength];
            for (int i = 0; i < gridLength; i++)
            {
                byte cell = GridCells is not null && i < GridCells.Length ? GridCells[i] : (byte)0;
                copy.GridCells[i] = cell > 3 ? (byte)0 : cell;
                copy.GridRevealed[i] = GridRevealed is not null && i < GridRevealed.Length && GridRevealed[i];
            }
        }
        else
        {
            copy.GridWidth = 0;
            copy.GridHeight = 0;
            copy.GridCells = Array.Empty<byte>();
            copy.GridRevealed = Array.Empty<bool>();
        }

        if (Series is not null && Series.Length > 0)
        {
            int length = Math.Min(Series.Length, MaxSeriesPoints);
            copy.Series = new double[length];
            for (int i = 0; i < length; i++)
            {
                double value = Series[i];
                copy.Series[i] = double.IsNaN(value) || double.IsInfinity(value) ? 0.5 : UniqueFormat.Fraction(value);
            }
        }
        else
        {
            copy.Series = Array.Empty<double>();
        }

        return copy;
    }

    /// <summary>
    /// Строит компактную нормированную серию [0; 1] из произвольных значений для графика цены.
    /// Одинаковые значения дают горизонталь на 0.5; NaN/бесконечности игнорируются.
    /// </summary>
    /// <param name="values">Значения ряда.</param>
    public static double[] NormalizeSeries(IReadOnlyList<double>? values)
    {
        if (values is null || values.Count == 0)
        {
            return Array.Empty<double>();
        }

        double min = double.PositiveInfinity;
        double max = double.NegativeInfinity;
        int count = 0;
        int limit = Math.Min(values.Count, MaxSeriesPoints);
        for (int i = 0; i < limit; i++)
        {
            double value = values[i];
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                continue;
            }

            min = Math.Min(min, value);
            max = Math.Max(max, value);
            count++;
        }

        if (count == 0)
        {
            return Array.Empty<double>();
        }

        double range = max - min;
        var series = new double[limit];
        for (int i = 0; i < limit; i++)
        {
            double value = values[i];
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                series[i] = 0.5;
            }
            else if (range <= 1e-12)
            {
                series[i] = 0.5;
            }
            else
            {
                series[i] = Math.Clamp((value - min) / range, 0.0, 1.0);
            }
        }

        return series;
    }

    /// <summary>Нормирует значение ряда в [0; 1] относительно минимума и максимума всего ряда.</summary>
    /// <param name="values">Значения ряда.</param>
    /// <param name="index">Индекс значения.</param>
    public static double NormalizeValue(IReadOnlyList<double>? values, int index)
    {
        if (values is null || values.Count == 0)
        {
            return 0.5;
        }

        double min = double.PositiveInfinity;
        double max = double.NegativeInfinity;
        for (int i = 0; i < values.Count; i++)
        {
            double value = values[i];
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                continue;
            }

            min = Math.Min(min, value);
            max = Math.Max(max, value);
        }

        if (double.IsInfinity(min) || double.IsInfinity(max) || (max - min) <= 1e-12)
        {
            return 0.5;
        }

        int safeIndex = Math.Clamp(index, 0, values.Count - 1);
        double raw = values[safeIndex];
        if (double.IsNaN(raw) || double.IsInfinity(raw))
        {
            return 0.5;
        }

        return Math.Clamp((raw - min) / (max - min), 0.0, 1.0);
    }

    private static UniquePanelPoint ClampPoint(UniquePanelPoint point)
    {
        double x = double.IsNaN(point.X) || double.IsInfinity(point.X) ? 0.0 : Math.Clamp(point.X, 0.0, 1.0);
        double y = double.IsNaN(point.Y) || double.IsInfinity(point.Y) ? 0.0 : Math.Clamp(point.Y, 0.0, 1.0);
        return new UniquePanelPoint(x, y);
    }
}
