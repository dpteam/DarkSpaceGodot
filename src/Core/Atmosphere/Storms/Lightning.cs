using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Atmosphere.Storms;

/// <summary>
/// Один детерминированный разряд молнии: время, тип, точка удара, интенсивность, гром и порог опасности.
/// </summary>
/// <remarks>
/// Это данные представления: урон/снимок мира не меняются, <see cref="Danger01"/> — только пометка для
/// HUD/звука/будущего урона. <see cref="JitterSeed"/> позволяет представлению построить тот же рисунок
/// канала разряда (ломаная + ветви) без обращения к общему генератору случайных чисел.
/// </remarks>
public readonly record struct LightningStrike
{
    /// <summary>Порядковый номер удара в расписании (0 — первый удар грозы).</summary>
    public int Index { get; init; }

    /// <summary>Время удара от начала расписания, секунды модельного времени.</summary>
    public double TimeSeconds { get; init; }

    /// <summary>Тип разряда (в облако, в землю, полосовая вспышка).</summary>
    public LightningStrikeKind Kind { get; init; }

    /// <summary>Точка удара в метрах сцены (для разряда в землю Y = 0).</summary>
    public StormPoint3 Position { get; init; }

    /// <summary>Высота, на которой начинается канал (нижняя граница облачного слоя), метры сцены.</summary>
    public double CloudBaseMeters { get; init; }

    /// <summary>Расстояние от центра площадки до удара по горизонтали, метры.</summary>
    public double DistanceMeters { get; init; }

    /// <summary>Азимут удара относительно площадки, радианы (−π…π, 0 — вперёд по −Z).</summary>
    public double AzimuthRad { get; init; }

    /// <summary>Яркость разряда [0, 1] (влияет на вспышку, свечение облака и громкость).</summary>
    public double Intensity01 { get; init; }

    /// <summary>Число боковых ветвей канала (0…3).</summary>
    public int BranchCount { get; init; }

    /// <summary>Полная длина канала, метры (для геометрии разряда).</summary>
    public double BoltLengthMeters { get; init; }

    /// <summary>Задержка грома после вспышки, секунды (расстояние / скорость звука).</summary>
    public double ThunderDelaySeconds { get; init; }

    /// <summary>Порог опасности [0, 1]: 1 — удар рядом с площадкой, 0 — далеко или в облако.</summary>
    public double Danger01 { get; init; }

    /// <summary>Сид рисунка канала разряда (ломаная, ветви, мерцание).</summary>
    public ulong JitterSeed { get; init; }

    /// <summary>Дошёл ли разряд до земли (только такие удары опасны).</summary>
    public bool HitsGround => Kind == LightningStrikeKind.CloudToGround;

    /// <summary>Считается ли удар «рядом» для заданного радиуса опасности.</summary>
    /// <param name="dangerRadiusMeters">Радиус опасности из профиля, метры.</param>
    public bool IsNear(double dangerRadiusMeters)
        => HitsGround && DistanceMeters <= Math.Max(dangerRadiusMeters, 0.0);
}

/// <summary>
/// Детерминированное расписание разрядов: интервалы, типы и точки ударов выводятся из сида и профиля
/// грозы, поэтому одно и то же время всегда даёт те же удары.
/// </summary>
/// <remarks>
/// <para>
/// Схема: интервал между ударами i и i+1 берётся из отдельного <see cref="DeterministicRandom"/> с сидом
/// <c>Combine(seed, "storm-surface-lightning-interval", i)</c>, поэтому время удара — чистая функция
/// индекса (свёртка интервалов), а не состояние. Это даёт воспроизводимость при любом порядке запросов.
/// </para>
/// <para>
/// Частота ограничена сверху химией облаков (<see cref="StormModel"/>): на водных/аммиачных мирах гроза
/// частая, на кислотных/пылевых — редкая, в вакууме и в ясную погоду разрядов нет вовсе.
/// </para>
/// </remarks>
public static class LightningTimeline
{
    /// <summary>Минимальный интервал между ударами, секунды (защита от «километровой» частоты).</summary>
    public const double MinIntervalSeconds = 3.0;

    /// <summary>Максимальный интервал между ударами, секунды.</summary>
    public const double MaxIntervalSeconds = 240.0;

    /// <summary>Скорость звука в атмосфере, м/с (задержка грома).</summary>
    public const double SoundSpeedMps = 343.0;

    /// <summary>Ограничение числа шагов свёртки в одном запросе (защита от длинных окон).</summary>
    public const int MaxFoldSteps = 8192;

    /// <summary>Средний интервал между ударами, секунды (0 — разрядов нет).</summary>
    /// <param name="profile">Профиль грозы.</param>
    public static double MeanIntervalSeconds(in StormProfile profile)
        => profile.HasLightning ? 60.0 / Math.Max(profile.StrikeRatePerMinute, 0.01f) : 0.0;

    /// <summary>
    /// Сид расписания разрядов участка: то же расписание используют облака/молнии и модель опасностей.
    /// </summary>
    /// <param name="visualSeed">Сид представления участка (планета + площадка).</param>
    /// <param name="profile">Профиль грозы (тип и покрытие входят в сид).</param>
    public static ulong ScheduleSeed(ulong visualSeed, in StormProfile profile)
    {
        ulong seed = SeedHelper.Combine(visualSeed, "storm-surface", (ulong)profile.Kind);
        return SeedHelper.Combine(seed, (ulong)(int)(profile.Coverage01 * 100.0f));
    }

    /// <summary>Интервал перед ударом с номером <paramref name="index"/>, секунды.</summary>
    /// <param name="seed">Сид представления планеты.</param>
    /// <param name="profile">Профиль грозы.</param>
    /// <param name="index">Номер удара (≥ 0).</param>
    public static double IntervalSeconds(ulong seed, in StormProfile profile, int index)
    {
        int i = Math.Max(index, 0);
        double mean = MeanIntervalSeconds(profile);
        if (mean <= 0.0)
        {
            return MaxIntervalSeconds;
        }

        double min = Math.Min(MaxIntervalSeconds, Math.Max(MinIntervalSeconds, mean * 0.32));
        double max = Math.Min(MaxIntervalSeconds, Math.Max(min + 0.5, mean * 2.1));
        var rng = new DeterministicRandom(SeedHelper.Combine(seed, "storm-surface-lightning-interval", (ulong)i));
        double unit = rng.NextDouble();
        return min + ((max - min) * Math.Pow(unit, 1.35));
    }

    /// <summary>Время удара с номером <paramref name="index"/> от начала расписания, секунды.</summary>
    /// <param name="seed">Сид представления планеты.</param>
    /// <param name="profile">Профиль грозы.</param>
    /// <param name="index">Номер удара (≥ 0).</param>
    public static double TimeSeconds(ulong seed, in StormProfile profile, int index)
    {
        int count = Math.Min(Math.Max(index, 0) + 1, MaxFoldSteps);
        double time = 0.0;
        for (int i = 0; i < count; i++)
        {
            time += IntervalSeconds(seed, profile, i);
        }

        return time;
    }

    /// <summary>Удар с заданным номером (чистая функция сида/профиля/индекса).</summary>
    /// <param name="seed">Сид представления планеты.</param>
    /// <param name="profile">Профиль грозы.</param>
    /// <param name="index">Номер удара (≥ 0; отрицательные приводятся к 0).</param>
    public static LightningStrike StrikeAt(ulong seed, in StormProfile profile, int index)
        => Create(seed, profile, Math.Max(index, 0), TimeSeconds(seed, profile, index));

    /// <summary>Все удары в окне [<paramref name="fromSeconds"/>; <paramref name="toSeconds"/>].</summary>
    /// <param name="seed">Сид представления планеты.</param>
    /// <param name="profile">Профиль грозы.</param>
    /// <param name="fromSeconds">Начало окна, секунды.</param>
    /// <param name="toSeconds">Конец окна, секунды.</param>
    /// <param name="maxStrikes">Максимум ударов в ответе (остальные отбрасываются).</param>
    public static IReadOnlyList<LightningStrike> Between(
        ulong seed,
        in StormProfile profile,
        double fromSeconds,
        double toSeconds,
        int maxStrikes = 8)
    {
        var result = new List<LightningStrike>();
        if (!profile.HasLightning)
        {
            return result;
        }

        double from = Sanitize(fromSeconds);
        double to = Sanitize(toSeconds);
        int limit = Math.Clamp(maxStrikes, 1, 32);
        if (to <= from)
        {
            return result;
        }

        double time = 0.0;
        for (int i = 0; i < MaxFoldSteps; i++)
        {
            time += IntervalSeconds(seed, profile, i);
            if (time < from)
            {
                continue;
            }

            if (time > to)
            {
                break;
            }

            result.Add(Create(seed, profile, i, time));
            if (result.Count >= limit)
            {
                break;
            }
        }

        return result;
    }

    /// <summary>Ближайший удар после заданного времени в пределах горизонта (или <see langword="null"/>).</summary>
    /// <param name="seed">Сид представления планеты.</param>
    /// <param name="profile">Профиль грозы.</param>
    /// <param name="afterSeconds">Время, после которого ищем удар, секунды.</param>
    /// <param name="horizonSeconds">Горизонт поиска, секунды.</param>
    public static LightningStrike? Next(ulong seed, in StormProfile profile, double afterSeconds, double horizonSeconds = 600.0)
    {
        double from = Sanitize(afterSeconds);
        double to = from + Math.Clamp(Sanitize(horizonSeconds), 0.0, 3600.0);
        IReadOnlyList<LightningStrike> window = Between(seed, profile, from, to, 1);
        return window.Count > 0 ? window[0] : null;
    }

    private static LightningStrike Create(ulong seed, in StormProfile profile, int index, double time)
    {
        var rng = new DeterministicRandom(SeedHelper.Combine(seed, "storm-surface-lightning-strike", (ulong)index));
        double kindUnit = rng.NextDouble();
        LightningStrikeKind kind = kindUnit < profile.GroundStrikeChance01
            ? LightningStrikeKind.CloudToGround
            : kindUnit < profile.GroundStrikeChance01 + 0.22
                ? LightningStrikeKind.Sheet
                : LightningStrikeKind.CloudToCloud;

        // Близкие удары вероятнее дальних (u^1.7 прижимает радиус к площадке), но дальние тоже есть.
        double radiusUnit = rng.NextDouble();
        double extent = Math.Max(profile.ExtentMeters, 200.0f);
        double radius = extent * (0.04 + (0.96 * Math.Pow(radiusUnit, 1.7)));
        double angle = rng.NextDouble() * Math.PI * 2.0;
        double x = Math.Sin(angle) * radius;
        double z = -Math.Cos(angle) * radius;
        double intensity = Math.Clamp(
            0.45 + (0.40 * rng.NextDouble()) + (0.30 * ((double)profile.Lightning01 - 0.5)),
            0.25,
            1.0);
        int branches = kind == LightningStrikeKind.Sheet ? 0 : (int)Math.Floor(rng.NextDouble() * 4.0);
        double cloudBase = Math.Max(profile.CloudBaseMeters, 120.0f);
        double boltLength = cloudBase * (1.0 + (0.35 * rng.NextDouble()));
        double distance = Math.Sqrt((x * x) + (z * z));
        double danger = kind == LightningStrikeKind.CloudToGround
            ? Math.Clamp(1.0 - (distance / Math.Max(profile.DangerRadiusMeters, 1.0f)), 0.0, 1.0)
            : 0.0;

        return new LightningStrike
        {
            Index = index,
            TimeSeconds = time,
            Kind = kind,
            Position = new StormPoint3(x, kind == LightningStrikeKind.CloudToGround ? 0.0 : cloudBase * 0.75, z),
            CloudBaseMeters = cloudBase,
            DistanceMeters = distance,
            AzimuthRad = NormalizeAngle(Math.Atan2(x, -z)),
            Intensity01 = intensity,
            BranchCount = branches,
            BoltLengthMeters = boltLength,
            ThunderDelaySeconds = distance / SoundSpeedMps,
            Danger01 = danger,
            JitterSeed = rng.NextUInt64(),
        };
    }

    private static double NormalizeAngle(double radians)
    {
        double twoPi = Math.PI * 2.0;
        double value = radians % twoPi;
        if (value > Math.PI)
        {
            value -= twoPi;
        }
        else if (value < -Math.PI)
        {
            value += twoPi;
        }

        return value;
    }

    private static double Sanitize(double seconds) => double.IsFinite(seconds) ? Math.Max(seconds, 0.0) : 0.0;
}

/// <summary>
/// Курсор расписания разрядов: отдаёт удары, попавшие в прошедший интервал модельного времени.
/// </summary>
/// <remarks>
/// Живёт в представлении (сцена поверхности), но полностью детерминирован: при одинаковой
/// последовательности <see cref="Advance"/> из одного и того же сида получаются те же удары.
/// Большие скачки времени (пауза, загрузка) обрезаются до <c>maxWindowSeconds</c>, чтобы не выдать
/// пачку ударов сразу.
/// </remarks>
public sealed class StormSchedule
{
    private readonly ulong _seed;
    private readonly StormProfile _profile;
    private int _nextIndex;
    private double _nextTime;
    private double _lastTime;
    private int _strikeCount;

    /// <summary>Создаёт расписание для профиля и сида, начиная с нулевого времени.</summary>
    /// <param name="seed">Сид представления планеты.</param>
    /// <param name="profile">Профиль грозы (может быть <see cref="StormProfile.None"/>).</param>
    public StormSchedule(ulong seed, in StormProfile profile)
    {
        _seed = seed;
        _profile = profile;
        Reset(0.0);
    }

    /// <summary>Сид представления планеты.</summary>
    public ulong Seed => _seed;

    /// <summary>Профиль грозы расписания.</summary>
    public StormProfile Profile => _profile;

    /// <summary>Последнее обработанное модельное время, секунды.</summary>
    public double LastTimeSeconds => _lastTime;

    /// <summary>Сколько ударов уже выдано.</summary>
    public int StrikeCount => _strikeCount;

    /// <summary>Время следующего удара (или <see cref="double.PositiveInfinity"/>, если разрядов нет).</summary>
    public double NextStrikeTimeSeconds => _nextTime;

    /// <summary>Перезапускает курсор с заданного времени (новая смена/новая площадка).</summary>
    /// <param name="timeSeconds">Время старта, секунды.</param>
    public void Reset(double timeSeconds)
    {
        double start = double.IsFinite(timeSeconds) ? Math.Max(timeSeconds, 0.0) : 0.0;
        _lastTime = start;
        _strikeCount = 0;
        _nextIndex = 0;
        _nextTime = 0.0;
        if (!_profile.HasLightning)
        {
            _nextTime = double.PositiveInfinity;
            return;
        }

        // Свёртка до первого удара, который ещё не прошёл: детерминированно и без состояния.
        double time = 0.0;
        for (int i = 0; i < LightningTimeline.MaxFoldSteps; i++)
        {
            time += LightningTimeline.IntervalSeconds(_seed, _profile, i);
            if (time >= start)
            {
                _nextIndex = i;
                _nextTime = time;
                return;
            }
        }

        _nextIndex = LightningTimeline.MaxFoldSteps;
        _nextTime = double.PositiveInfinity;
    }

    /// <summary>
    /// Продвигает курсор до <paramref name="timeSeconds"/> и возвращает удары прошедшего интервала.
    /// </summary>
    /// <param name="timeSeconds">Текущее модельное время, секунды.</param>
    /// <param name="maxWindowSeconds">Максимальная длина обрабатываемого интервала (паузы обрезаются).</param>
    /// <param name="maxStrikes">Максимум ударов за вызов.</param>
    public IReadOnlyList<LightningStrike> Advance(
        double timeSeconds,
        double maxWindowSeconds = 4.0,
        int maxStrikes = 3)
    {
        var result = new List<LightningStrike>();
        if (!_profile.HasLightning)
        {
            return result;
        }

        double time = double.IsFinite(timeSeconds) ? timeSeconds : _lastTime;
        if (time < _lastTime)
        {
            // Время пошло назад (новая смена/сброс площадки): начинаем заново с текущего момента.
            Reset(time);
            return result;
        }

        double window = Math.Clamp(double.IsFinite(maxWindowSeconds) ? maxWindowSeconds : 4.0, 0.0, 60.0);
        if (time - _lastTime > window)
        {
            Reset(time - window);
        }

        _lastTime = time;
        int limit = Math.Clamp(maxStrikes, 1, 8);
        while (_nextTime <= time && result.Count < limit)
        {
            result.Add(LightningTimeline.StrikeAt(_seed, _profile, _nextIndex));
            _strikeCount++;
            _nextIndex++;
            _nextTime += LightningTimeline.IntervalSeconds(_seed, _profile, _nextIndex);
        }

        return result;
    }
}