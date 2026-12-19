using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Systems.MultiStar;

/// <summary>Трёхмерный вектор/точка в AU (без зависимости от Godot и System.Numerics).</summary>
/// <param name="X">Ось X, AU.</param>
/// <param name="Y">Ось Y, AU.</param>
/// <param name="Z">Ось Z (линия взгляда), AU.</param>
public readonly record struct MultiStarVec3(double X, double Y, double Z)
{
    /// <summary>Нулевой вектор.</summary>
    public static MultiStarVec3 Zero => new(0.0, 0.0, 0.0);

    /// <summary>Евклидова длина, AU.</summary>
    [JsonIgnore]
    public double Length => Math.Sqrt((X * X) + (Y * Y) + (Z * Z));

    /// <summary>Скалярное произведение.</summary>
    /// <param name="other">Второй вектор.</param>
    public double Dot(MultiStarVec3 other) => (X * other.X) + (Y * other.Y) + (Z * other.Z);

    /// <summary>Сложение векторов.</summary>
    public static MultiStarVec3 operator +(MultiStarVec3 a, MultiStarVec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

    /// <summary>Вычитание векторов.</summary>
    public static MultiStarVec3 operator -(MultiStarVec3 a, MultiStarVec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    /// <summary>Умножение на скаляр.</summary>
    public static MultiStarVec3 operator *(MultiStarVec3 a, double scalar) => new(a.X * scalar, a.Y * scalar, a.Z * scalar);

    /// <summary>Умножение на скаляр.</summary>
    public static MultiStarVec3 operator *(double scalar, MultiStarVec3 a) => new(a.X * scalar, a.Y * scalar, a.Z * scalar);
}

/// <summary>Светило кратной системы с массой, радиусом, температурой и светимостью.</summary>
public sealed class MultiStarStar
{
    /// <summary>Индекс звезды в системе (0 = A).</summary>
    public int Index { get; set; }

    /// <summary>Буквенный идентификатор (A, B, C, D, E).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Спектральный тип.</summary>
    public MultiStarSpectralType SpectralType { get; set; }

    /// <summary>Природа/стадия звезды.</summary>
    public MultiStarStarKind Kind { get; set; }

    /// <summary>Подкласс 0..9.</summary>
    public int Subclass { get; set; }

    /// <summary>Спектральная метка (G2V, K5III, DA, NS, BH).</summary>
    public string SpectralLabel { get; set; } = string.Empty;

    /// <summary>Масса, M☉.</summary>
    public double MassSolar { get; set; }

    /// <summary>Радиус, R☉.</summary>
    public double RadiusSolar { get; set; }

    /// <summary>Эффективная температура, К (0 у чёрной дыры).</summary>
    public double TemperatureK { get; set; }

    /// <summary>Светимость, L☉.</summary>
    public double LuminositySolar { get; set; }

    /// <summary>Цвет излучения packed RGB (0xRRGGBB).</summary>
    public uint ColorRgb { get; set; }

    /// <summary>Радиус в AU.</summary>
    [JsonIgnore]
    public double RadiusAu => RadiusSolar * MultiStarCatalog.SolarRadiusAu;

    /// <summary>Светит ли звезда в видимом диапазоне.</summary>
    [JsonIgnore]
    public bool IsLuminous => LuminositySolar > 0.0 && TemperatureK > 0.0;
}

/// <summary>
/// Узел иерархии: пара (первичная и вторичная подсистемы), обращающихся вокруг общего барицентра.
/// </summary>
/// <remarks>
/// Дети — либо звёзды (<see cref="PrimaryIsStar"/> / <see cref="SecondaryIsStar"/>), либо другие
/// орбитальные узлы. Элементы орбиты задают относительное движение барицентров детей;
/// <see cref="PrimaryMassSolar"/> и <see cref="SecondaryMassSolar"/> — суммарные массы поддеревьев.
/// </remarks>
public sealed class MultiStarOrbit
{
    /// <summary>Индекс узла в списке орбит.</summary>
    public int Index { get; set; }

    /// <summary>Читаемый идентификатор узла (например, AB, ABC).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Индекс родительского узла или −1 для корня.</summary>
    public int ParentOrbitIndex { get; set; } = -1;

    /// <summary>Первый ребёнок — звезда?</summary>
    public bool PrimaryIsStar { get; set; }

    /// <summary>Индекс первого ребёнка (звезды или орбиты).</summary>
    public int PrimaryIndex { get; set; }

    /// <summary>Второй ребёнок — звезда?</summary>
    public bool SecondaryIsStar { get; set; }

    /// <summary>Индекс второго ребёнка (звезды или орбиты).</summary>
    public int SecondaryIndex { get; set; }

    /// <summary>Суммарная масса первичной подсистемы, M☉.</summary>
    public double PrimaryMassSolar { get; set; }

    /// <summary>Суммарная масса вторичной подсистемы, M☉.</summary>
    public double SecondaryMassSolar { get; set; }

    /// <summary>Полная масса узла, M☉.</summary>
    public double TotalMassSolar { get; set; }

    /// <summary>Приведённая масса пары, M☉.</summary>
    public double ReducedMassSolar { get; set; }

    /// <summary>Большая полуось относительной орбиты (между барицентрами детей), AU.</summary>
    public double SemiMajorAxisAu { get; set; }

    /// <summary>Эксцентриситет 0 ≤ e &lt; 1.</summary>
    public double Eccentricity { get; set; }

    /// <summary>Орбитальный период по третьему закону Кеплера, лет.</summary>
    public double PeriodYears { get; set; }

    /// <summary>Средняя аномалия на эпоху t = 0, рад.</summary>
    public double MeanAnomalyEpochRadians { get; set; }

    /// <summary>Аргумент перицентра, рад.</summary>
    public double ArgumentOfPeriastronRadians { get; set; }

    /// <summary>Наклонение орбиты к картинной плоскости, рад (π/2 — ребром к наблюдателю).</summary>
    public double InclinationRadians { get; set; }

    /// <summary>Радиус орбиты барицентра первичной подсистемы вокруг общего барицентра, AU.</summary>
    public double PrimaryBarycenterRadiusAu { get; set; }

    /// <summary>Радиус орбиты барицентра вторичной подсистемы вокруг общего барицентра, AU.</summary>
    public double SecondaryBarycenterRadiusAu { get; set; }

    /// <summary>Может ли пара давать затмения при данных наклонении и радиусах.</summary>
    public bool IsEclipsingCandidate { get; set; }

    /// <summary>Контактная ли пара (перицентр близок к сумме радиусов).</summary>
    public bool IsContact { get; set; }

    /// <summary>Орбитальный период, с.</summary>
    [JsonIgnore]
    public double PeriodSeconds => PeriodYears * MultiStarCatalog.JulianYearSeconds;

    /// <summary>Среднее движение, рад/с.</summary>
    [JsonIgnore]
    public double MeanMotionRadiansPerSecond => PeriodSeconds > 0.0 ? (2.0 * Math.PI) / PeriodSeconds : 0.0;

    /// <summary>Расстояние в перицентре, AU.</summary>
    [JsonIgnore]
    public double PeriapsisAu => SemiMajorAxisAu * (1.0 - Eccentricity);

    /// <summary>Расстояние в апоцентре, AU.</summary>
    [JsonIgnore]
    public double ApoapsisAu => SemiMajorAxisAu * (1.0 + Eccentricity);
}

/// <summary>Планетная орбитальная зона: S-type вокруг звезды или P-type вокруг подсистемы.</summary>
public sealed class MultiStarPlanetZone
{
    /// <summary>Идентификатор зоны (S-A, P-AB).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Тип зоны (S-type/P-type).</summary>
    public PlanetOrbitZoneKind Kind { get; set; }

    /// <summary>Индекс звезды-хозяина для S-type; −1 для P-type.</summary>
    public int HostStarIndex { get; set; } = -1;

    /// <summary>Индекс орбитального узла для P-type; −1 для S-type.</summary>
    public int HostOrbitIndex { get; set; } = -1;

    /// <summary>Светимость, использованная для габитальной зоны, L☉.</summary>
    public double LuminositySolar { get; set; }

    /// <summary>Внутренняя граница устойчивой зоны, AU.</summary>
    public double StableInnerAu { get; set; }

    /// <summary>Внешняя граница устойчивой зоны, AU.</summary>
    public double StableOuterAu { get; set; }

    /// <summary>Внутренняя граница габитальной зоны, AU.</summary>
    public double HabitableZoneInnerAu { get; set; }

    /// <summary>Внешняя граница габитальной зоны, AU.</summary>
    public double HabitableZoneOuterAu { get; set; }

    /// <summary>Критический радиус устойчивости (Holman — Wiegert) для P-type или внешний предел S-type, AU.</summary>
    public double CriticalSemiMajorAxisAu { get; set; }

    /// <summary>Устойчива ли сама область зоны (внутренний предел меньше внешнего).</summary>
    public bool IsStable { get; set; }

    /// <summary>Габитальная зона хотя бы частично попадает в устойчивую область.</summary>
    public bool HabitableZonePartiallyStable { get; set; }

    /// <summary>Габитальная зона целиком лежит в устойчивой области.</summary>
    public bool HabitableZoneFullyStable { get; set; }

    /// <summary>Есть ли ненулевая габитальная зона.</summary>
    [JsonIgnore]
    public bool HasHabitableZone => HabitableZoneInnerAu > 0.0 && HabitableZoneOuterAu > HabitableZoneInnerAu;

    /// <summary>Ширина габитальной зоны, AU.</summary>
    [JsonIgnore]
    public double HabitableZoneWidthAu => HasHabitableZone ? HabitableZoneOuterAu - HabitableZoneInnerAu : 0.0;

    /// <summary>Человекочитаемая подпись зоны.</summary>
    [JsonIgnore]
    public string Label => Kind == PlanetOrbitZoneKind.SType
        ? "S-type " + Id.Replace("S-", string.Empty, StringComparison.Ordinal)
        : "P-type " + Id.Replace("P-", string.Empty, StringComparison.Ordinal);
}

/// <summary>Событие затмения/транзита в расписании.</summary>
public sealed class MultiStarEclipseEvent
{
    /// <summary>Индекс орбитального узла; −1 для транзита планеты.</summary>
    public int OrbitIndex { get; set; } = -1;

    /// <summary>Идентификатор узла; пусто для транзита.</summary>
    public string OrbitId { get; set; } = string.Empty;

    /// <summary>Тип события.</summary>
    public EclipseEventKind Kind { get; set; }

    /// <summary>Индекс звезды/планеты перед диском (−1 для планеты).</summary>
    public int FrontStarIndex { get; set; } = -1;

    /// <summary>Индекс затмеваемой звезды.</summary>
    public int BackStarIndex { get; set; } = -1;

    /// <summary>Начало события, с.</summary>
    public double StartSeconds { get; set; }

    /// <summary>Пик (соединение), с.</summary>
    public double PeakSeconds { get; set; }

    /// <summary>Конец события, с.</summary>
    public double EndSeconds { get; set; }

    /// <summary>Длительность, с.</summary>
    public double DurationSeconds { get; set; }

    /// <summary>Прицельный параметр (проекция расстояния между центрами на пике), AU.</summary>
    public double ImpactParameterAu { get; set; }

    /// <summary>Расстояние в соединении, AU.</summary>
    public double ConjunctionSeparationAu { get; set; }

    /// <summary>Доля суммарного потока пары, перекрытая на пике (0..1).</summary>
    public double DimmingFraction { get; set; }

    /// <summary>Полное ли затмение (диск передней звезды целиком внутри задней).</summary>
    public bool IsTotal { get; set; }

    /// <summary>Кольцеобразное ли затмение (задняя звезда меньше передней).</summary>
    public bool IsAnnular { get; set; }
}

/// <summary>Сгенерированная кратная звёздная система (2–5 светил).</summary>
public sealed class MultiStarSystem
{
    /// <summary>Детерминированный сид системы.</summary>
    public ulong Seed { get; set; }

    /// <summary>Индекс системы в мире.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Иерархическая конфигурация.</summary>
    public MultiStarHierarchyKind HierarchyKind { get; set; }

    /// <summary>Звёзды системы (A, B, C, ...).</summary>
    public List<MultiStarStar> Stars { get; set; } = new();

    /// <summary>Орбитальные узлы иерархии (создаются снизу вверх; корень имеет ParentOrbitIndex = −1).</summary>
    public List<MultiStarOrbit> Orbits { get; set; } = new();

    /// <summary>Планетные зоны S-type и P-type.</summary>
    public List<MultiStarPlanetZone> Zones { get; set; } = new();

    /// <summary>Число звёзд.</summary>
    [JsonIgnore]
    public int StarCount => Stars.Count;

    /// <summary>Полная масса системы, M☉.</summary>
    [JsonIgnore]
    public double TotalMassSolar
    {
        get
        {
            double sum = 0.0;
            for (int i = 0; i < Stars.Count; i++)
            {
                sum += Stars[i].MassSolar;
            }

            return sum;
        }
    }

    /// <summary>Полная светимость системы, L☉.</summary>
    [JsonIgnore]
    public double TotalLuminositySolar
    {
        get
        {
            double sum = 0.0;
            for (int i = 0; i < Stars.Count; i++)
            {
                sum += Stars[i].LuminositySolar;
            }

            return sum;
        }
    }

    /// <summary>Корневой орбитальный узел (или <see langword="null"/>).</summary>
    [JsonIgnore]
    public MultiStarOrbit? RootOrbit => Orbits.FirstOrDefault(o => o.ParentOrbitIndex < 0);

    /// <summary>Иерархическая запись системы, например ((AB)C) или ((AB)(CD)).</summary>
    [JsonIgnore]
    public string HierarchyNotation
    {
        get
        {
            MultiStarOrbit? root = RootOrbit;
            if (root is null)
            {
                return string.Concat(Stars.Select(s => string.IsNullOrEmpty(s.Id) ? "?" : s.Id));
            }

            return BuildNotation(root, 0);
        }
    }

    /// <summary>Находит звезду по идентификатору (A, B, ...).</summary>
    /// <param name="id">Идентификатор звезды.</param>
    public MultiStarStar? FindStar(string id)
        => Stars.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.Ordinal));

    /// <summary>Находит орбитальный узел по идентификатору.</summary>
    /// <param name="id">Идентификатор узла.</param>
    public MultiStarOrbit? FindOrbit(string id)
        => Orbits.FirstOrDefault(o => string.Equals(o.Id, id, StringComparison.Ordinal));

    /// <summary>Находит планетную зону по идентификатору.</summary>
    /// <param name="id">Идентификатор зоны.</param>
    public MultiStarPlanetZone? FindZone(string id)
        => Zones.FirstOrDefault(z => string.Equals(z.Id, id, StringComparison.Ordinal));

    private string BuildNotation(MultiStarOrbit orbit, int depth)
    {
        // Глубина ограничена 4 уровнями для 5 звёзд; защита от повреждённого дерева в JSON.
        if (depth > 16)
        {
            return "?";
        }

        string primary = orbit.PrimaryIsStar
            ? StarLetter(orbit.PrimaryIndex)
            : OrbitNotation(orbit.PrimaryIndex, depth + 1);
        string secondary = orbit.SecondaryIsStar
            ? StarLetter(orbit.SecondaryIndex)
            : OrbitNotation(orbit.SecondaryIndex, depth + 1);
        return "(" + primary + secondary + ")";
    }

    private string OrbitNotation(int orbitIndex, int depth)
    {
        if (orbitIndex < 0 || orbitIndex >= Orbits.Count)
        {
            return "?";
        }

        return BuildNotation(Orbits[orbitIndex], depth);
    }

    private string StarLetter(int starIndex)
    {
        if (starIndex < 0 || starIndex >= Stars.Count)
        {
            return "?";
        }

        string id = Stars[starIndex].Id;
        return string.IsNullOrEmpty(id) ? starIndex.ToString(CultureInfo.InvariantCulture) : id;
    }
}

/// <summary>Конфигурация генерации/сохранения кратной системы (JSON schema 1).</summary>
public sealed class MultiStarConfig
{
    /// <summary>Текущая версия схемы.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Версия схемы (должна быть 1).</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Индекс системы (≥ 0).</summary>
    public int SystemIndex { get; set; }

    /// <summary>Принудительное число звёзд 2..5 (null — детерминированный выбор генератором).</summary>
    public int? ForcedStarCount { get; set; }

    /// <summary>Принудительная конфигурация иерархии (null — выбор генератором).</summary>
    public MultiStarHierarchyKind? ForcedHierarchy { get; set; }

    /// <summary>
    /// Принудительный спектральный тип главной звезды A (null — детерминированный выбор генератором).
    /// </summary>
    /// <remarks>
    /// Нужен интеграции с уже сгенерированной вселенной: видимая главная звезда должна совпадать
    /// с golden-классом <c>StarSystemData.Star</c>, поэтому интеграция задаёт её тип явно, а не
    /// перекатывает кубик заново. На системы без принуждения не влияет (тесты golden не меняются).
    /// </remarks>
    public MultiStarSpectralType? ForcedPrimarySpectralType { get; set; }

    /// <summary>Создаёт конфигурацию с проверенными значениями по умолчанию.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    public static MultiStarConfig Create(ulong worldSeed, int systemIndex)
        => new() { WorldSeed = worldSeed, SystemIndex = systemIndex };

    /// <summary>Проверяет конфигурацию и бросает исключение при некорректных значениях.</summary>
    /// <exception cref="InvalidOperationException">Если версия схемы не поддерживается.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс отрицателен или число звёзд вне 2..5.</exception>
    /// <exception cref="ArgumentException">Если конфигурация не соответствует числу звёзд.</exception>
    public void Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidOperationException(
                $"Неподдерживаемая версия схемы MultiStar: {SchemaVersion} (ожидается {CurrentSchemaVersion}).");
        }

        if (SystemIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(SystemIndex), SystemIndex, "Индекс системы не может быть отрицательным.");
        }

        if (ForcedStarCount is { } count && (count < MultiStarGenerator.MinStars || count > MultiStarGenerator.MaxStars))
        {
            throw new ArgumentOutOfRangeException(
                nameof(ForcedStarCount),
                count,
                $"Число звёзд должно быть в диапазоне {MultiStarGenerator.MinStars}..{MultiStarGenerator.MaxStars}.");
        }

        if (ForcedHierarchy is { } hierarchy)
        {
            if (!Enum.IsDefined(typeof(MultiStarHierarchyKind), hierarchy))
            {
                throw new ArgumentException($"Неизвестная конфигурация иерархии: {hierarchy}.", nameof(ForcedHierarchy));
            }

            int required = MultiStarGenerator.StarCountFor(hierarchy);
            if (ForcedStarCount is { } forced && forced != required)
            {
                throw new ArgumentException(
                    $"Конфигурация {hierarchy} требует {required} звёзд, а задано {forced}.",
                    nameof(ForcedStarCount));
            }
        }

        if (ForcedPrimarySpectralType is { } spectral && !Enum.IsDefined(typeof(MultiStarSpectralType), spectral))
        {
            throw new ArgumentException(
                $"Неизвестный спектральный тип главной звезды: {spectral}.",
                nameof(ForcedPrimarySpectralType));
        }
    }
}

/// <summary>Состояние UI/сохранения кратной системы (JSON schema 1).</summary>
public sealed class MultiStarState
{
    /// <summary>Текущая версия схемы.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальный индекс вкладки панели.</summary>
    public const int MaxTabIndex = 4;

    /// <summary>Версия схемы состояния (должна быть 1).</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Сохранённая/текущая система (может быть null до генерации).</summary>
    public MultiStarSystem? System { get; set; }

    /// <summary>Выбранная звезда (0..StarCount−1).</summary>
    public int SelectedStarIndex { get; set; }

    /// <summary>Выбранная вкладка 0..4.</summary>
    public int SelectedTab { get; set; }

    /// <summary>Выбранная планетная зона (−1 — нет).</summary>
    public int SelectedZoneIndex { get; set; } = -1;

    /// <summary>Модельное время превью/расписания, с (≥ 0).</summary>
    public double SimTimeSeconds { get; set; }

    /// <summary>Посещённые/просмотренные звёзды (индексы).</summary>
    public List<int> VisitedStarIndices { get; set; } = new();

    /// <summary>Были ли значения зажаты при нормализации.</summary>
    public bool Clamped { get; set; }

    /// <summary>Нормализует поля состояния, выставляя <see cref="Clamped"/> при любом изменении.</summary>
    public void Normalize()
    {
        bool changed = false;

        if (SchemaVersion != CurrentSchemaVersion)
        {
            SchemaVersion = CurrentSchemaVersion;
            changed = true;
        }

        if (SystemIndex < 0)
        {
            SystemIndex = 0;
            changed = true;
        }

        int starCount = System?.Stars.Count ?? 0;
        if (starCount <= 0)
        {
            if (SelectedStarIndex != 0)
            {
                SelectedStarIndex = 0;
                changed = true;
            }
        }
        else if (SelectedStarIndex < 0 || SelectedStarIndex >= starCount)
        {
            SelectedStarIndex = Math.Clamp(SelectedStarIndex, 0, starCount - 1);
            changed = true;
        }

        int maxTab = MaxTabIndex;
        if (SelectedTab < 0 || SelectedTab > maxTab)
        {
            SelectedTab = Math.Clamp(SelectedTab, 0, maxTab);
            changed = true;
        }

        int zoneCount = System?.Zones.Count ?? 0;
        if (zoneCount <= 0)
        {
            if (SelectedZoneIndex != -1)
            {
                SelectedZoneIndex = -1;
                changed = true;
            }
        }
        else if (SelectedZoneIndex < -1 || SelectedZoneIndex >= zoneCount)
        {
            SelectedZoneIndex = Math.Clamp(SelectedZoneIndex, -1, zoneCount - 1);
            changed = true;
        }

        if (!double.IsFinite(SimTimeSeconds) || SimTimeSeconds < 0.0)
        {
            SimTimeSeconds = 0.0;
            changed = true;
        }

        if (VisitedStarIndices is null)
        {
            VisitedStarIndices = new List<int>();
            changed = true;
        }
        else
        {
            var cleaned = new List<int>();
            for (int i = 0; i < VisitedStarIndices.Count; i++)
            {
                int index = VisitedStarIndices[i];
                if (index >= 0 && index < starCount && !cleaned.Contains(index))
                {
                    cleaned.Add(index);
                }
                else
                {
                    changed = true;
                }
            }

            cleaned.Sort();
            if (!cleaned.SequenceEqual(VisitedStarIndices))
            {
                VisitedStarIndices = cleaned;
                changed = true;
            }
        }

        if (changed)
        {
            Clamped = true;
        }
    }

    /// <summary>Привязывает систему, сбрасывает выбор и нормализует состояние.</summary>
    /// <param name="system">Сгенерированная система.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public void SetSystem(MultiStarSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        System = system;
        SystemIndex = system.SystemIndex;
        SelectedStarIndex = 0;
        SelectedZoneIndex = -1;
        VisitedStarIndices = new List<int> { 0 };
        Normalize();
    }

    /// <summary>Отмечает звезду просмотренной (с нормализацией диапазона).</summary>
    /// <param name="starIndex">Индекс звезды.</param>
    public void MarkVisited(int starIndex)
    {
        if (System is null || starIndex < 0 || starIndex >= System.Stars.Count)
        {
            return;
        }

        if (!VisitedStarIndices.Contains(starIndex))
        {
            VisitedStarIndices.Add(starIndex);
            VisitedStarIndices.Sort();
        }
    }
}

/// <summary>Предупреждение валидации устойчивости кратной системы.</summary>
public sealed class MultiStarStabilityWarning
{
    /// <summary>Код предупреждения.</summary>
    public MultiStarStabilityCode Code { get; set; }

    /// <summary>Важность.</summary>
    public MultiStarStabilitySeverity Severity { get; set; }

    /// <summary>Область (идентификатор орбиты/звезды/зоны).</summary>
    public string Scope { get; set; } = string.Empty;

    /// <summary>Человекочитаемое описание.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Измеренное значение.</summary>
    public double Measured { get; set; }

    /// <summary>Пороговое значение.</summary>
    public double Limit { get; set; }
}

/// <summary>Отчёт валидации устойчивости кратной системы.</summary>
public sealed class MultiStarStabilityReport
{
    /// <summary>Список предупреждений (детерминированно отсортирован).</summary>
    public List<MultiStarStabilityWarning> Warnings { get; set; } = new();

    /// <summary>Динамически устойчива ли система (нет Warning/Error).</summary>
    [JsonIgnore]
    public bool IsStable => !Warnings.Any(w => w.Severity != MultiStarStabilitySeverity.Info);

    /// <summary>Есть ли предупреждения уровня Warning или Error.</summary>
    [JsonIgnore]
    public bool HasWarnings => Warnings.Any(w => w.Severity == MultiStarStabilitySeverity.Warning);

    /// <summary>Есть ли ошибки.</summary>
    [JsonIgnore]
    public bool HasErrors => Warnings.Any(w => w.Severity == MultiStarStabilitySeverity.Error);

    /// <summary>Число информационных сообщений.</summary>
    [JsonIgnore]
    public int InfoCount => Warnings.Count(w => w.Severity == MultiStarStabilitySeverity.Info);

    /// <summary>Число предупреждений.</summary>
    [JsonIgnore]
    public int WarningCount => Warnings.Count(w => w.Severity == MultiStarStabilitySeverity.Warning);

    /// <summary>Число ошибок.</summary>
    [JsonIgnore]
    public int ErrorCount => Warnings.Count(w => w.Severity == MultiStarStabilitySeverity.Error);

    /// <summary>Есть ли предупреждение с указанным кодом.</summary>
    /// <param name="code">Код предупреждения.</param>
    public bool Has(MultiStarStabilityCode code) => Warnings.Any(w => w.Code == code);

    /// <summary>Предупреждения для указанной области.</summary>
    /// <param name="scope">Идентификатор орбиты/звезды/зоны.</param>
    public IReadOnlyList<MultiStarStabilityWarning> ForScope(string scope)
        => Warnings.Where(w => string.Equals(w.Scope, scope, StringComparison.Ordinal)).ToList();
}

/// <summary>Дескриптор освещения от одной звезды в точке наблюдения/планеты.</summary>
public sealed class MultiStarLightDescriptor
{
    /// <summary>Индекс звезды.</summary>
    public int StarIndex { get; set; }

    /// <summary>Идентификатор звезды.</summary>
    public string StarId { get; set; } = string.Empty;

    /// <summary>Спектральная метка.</summary>
    public string SpectralLabel { get; set; } = string.Empty;

    /// <summary>Расстояние от цели до звезды, AU.</summary>
    public double DistanceAu { get; set; }

    /// <summary>Относительный поток (в долях солнечной постоянной на 1 AU): L / d².</summary>
    public double RelativeFlux { get; set; }

    /// <summary>Светимость звезды, L☉.</summary>
    public double LuminositySolar { get; set; }

    /// <summary>Множитель видимости 0..1 с учётом мгновенных затмений (1 — не затмена).</summary>
    public double EclipseFactor { get; set; } = 1.0;

    /// <summary>Компонента вектора «цель → звезда» по X, AU.</summary>
    public double DirectionX { get; set; }

    /// <summary>Компонента вектора «цель → звезда» по Y, AU.</summary>
    public double DirectionY { get; set; }

    /// <summary>Компонента вектора «цель → звезда» по Z (к наблюдателю), AU.</summary>
    public double DirectionZ { get; set; }

    /// <summary>Цвет излучения packed RGB (0xRRGGBB).</summary>
    public uint ColorRgb { get; set; }

    /// <summary>Является ли источник доминирующим по потоку.</summary>
    public bool IsDominant { get; set; }
}

/// <summary>Сводка многосветового освещения в точке.</summary>
public sealed class MultiStarLightingSummary
{
    /// <summary>Целевая точка, AU.</summary>
    public MultiStarVec3 TargetAu { get; set; }

    /// <summary>Модельное время, с.</summary>
    public double TimeSeconds { get; set; }

    /// <summary>Дескрипторы светящих звёзд.</summary>
    public List<MultiStarLightDescriptor> Descriptors { get; set; } = new();

    /// <summary>Суммарный относительный поток.</summary>
    public double TotalRelativeFlux { get; set; }

    /// <summary>Индекс доминирующей звезды (−1 — нет света).</summary>
    public int DominantStarIndex { get; set; } = -1;

    /// <summary>Взвешенный по потоку цвет, packed RGB.</summary>
    public uint WeightedColorRgb { get; set; }
}

/// <summary>Строка PS1-сводки с цветом палитры.</summary>
public sealed class MultiStarSummaryLine
{
    /// <summary>Текст строки.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Цвет палитры.</summary>
    public MultiStarPaletteColor Color { get; set; } = MultiStarPaletteColor.LightGray;
}

/// <summary>PS1-совместимая сводка кратной системы для панели/подсказок.</summary>
public sealed class MultiStarDisplaySummary
{
    /// <summary>Заголовок.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Подзаголовок (конфигурация, число звёзд).</summary>
    public string Subtitle { get; set; } = string.Empty;

    /// <summary>Иерархическая запись.</summary>
    public string HierarchyNotation { get; set; } = string.Empty;

    /// <summary>Число звёзд.</summary>
    public int StarCount { get; set; }

    /// <summary>Строки сводки.</summary>
    public List<MultiStarSummaryLine> Lines { get; set; } = new();

    /// <summary>Текст о ближайшем затмении.</summary>
    public string NextEclipseText { get; set; } = string.Empty;

    /// <summary>Текст о габитальных зонах.</summary>
    public string HabitableZoneText { get; set; } = string.Empty;

    /// <summary>Текст об устойчивости.</summary>
    public string StabilityText { get; set; } = string.Empty;

    /// <summary>Основной цвет сводки (палитра).</summary>
    public MultiStarPaletteColor AccentColor { get; set; } = MultiStarPaletteColor.Cyan;
}
