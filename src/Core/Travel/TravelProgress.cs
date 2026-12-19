using System;
using System.Globalization;
using System.IO;
using DarkSpace.Core.UniverseMap;
using Newtonsoft.Json;

namespace DarkSpace.Core.Travel;

/// <summary>Отчёт нормализации прогресса путешествий.</summary>
/// <param name="SchemaClamped">Версия схемы была прижата к поддерживаемой.</param>
/// <param name="SeedReplaced">Мировой сид заменён ожидаемым.</param>
/// <param name="TechClamped">Текущая технология прижата к изученной.</param>
/// <param name="FieldsSanitized">Числа/счётчики были очищены или прижаты.</param>
public readonly record struct TravelProgressReport(
    bool SchemaClamped,
    bool SeedReplaced,
    bool TechClamped,
    bool FieldsSanitized);

/// <summary>
/// Прогресс путешествий пилота: изученная технология, топливо и накопленные показатели,
/// по которым открываются «частичный обман скорости света» и «Взлом физики».
/// </summary>
/// <remarks>
/// <para>
/// Это чистое presentation/профильное состояние: оно не входит в <c>SimulationSnapshot</c>,
/// не меняет golden-снимок и не используется симуляцией напрямую. Топливо в профиле — снимок
/// на момент сохранения; источником истины в полёте остаётся симуляция.
/// </para>
/// <para>
/// Детерминизм: никаких системных часов и генераторов случайных чисел. Все пороги —
/// именованные константы <see cref="TravelProgression"/>; JSON — camelCase, инвариантная культура.
/// </para>
/// </remarks>
public sealed record TravelProgress
{
    /// <summary>Текущая версия схемы JSON.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное учитываемое топливо профиля, условные единицы.</summary>
    public const double MaxFuel = 1_000_000_000_000.0;

    /// <summary>Мировой сид, к которому относится прогресс.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Текущая (выбранная) технология путешествий.</summary>
    public JumpTech Tech { get; init; } = JumpTech.Standard;

    /// <summary>Топливо в баке на момент сохранения, условные единицы.</summary>
    public double Fuel { get; init; }

    /// <summary>Сколько прыжков успешно завершено.</summary>
    public int CompletedJumps { get; init; }

    /// <summary>Сколько различных звёздных систем посещено (стартовая считается).</summary>
    public int SystemsVisited { get; init; } = 1;

    /// <summary>Суммарная пройденная дистанция, св. лет.</summary>
    public double DistanceLy { get; init; }

    /// <summary>Очки исследований (артефакты, руины, аномалии) для позднего анлока.</summary>
    public int ResearchPoints { get; init; }

    /// <summary>Версия схемы JSON.</summary>
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    /// <summary>Создаёт стартовый прогресс для нового мира.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="fuel">Стартовое топливо (может быть <see cref="double.NaN"/> — тогда 0).</param>
    /// <returns>Нормализованный стартовый прогресс.</returns>
    public static TravelProgress Create(ulong worldSeed, double fuel = 0.0)
        => new TravelProgress { WorldSeed = worldSeed, Fuel = fuel }.Normalized(worldSeed, out _);

    /// <summary>Изученная (максимально доступная) технология по текущим показателям.</summary>
    public JumpTech UnlockedTech => TravelProgression.UnlockedTech(this);

    /// <summary>Характеристики корабля для текущей выбранной технологии.</summary>
    public TravelCapability Capability => TravelCapabilityCatalog.For(Tech).Normalized();

    /// <summary>Синхронизирует счётчики с исследованием мира, не понижая уже накопленное.</summary>
    /// <param name="systemsVisited">Наблюдаемое число посещённых систем.</param>
    /// <param name="researchPoints">Наблюдаемые очки исследований.</param>
    /// <returns>Прогресс с поднятыми (но не опущенными) счётчиками.</returns>
    public TravelProgress SyncExploration(int systemsVisited, int researchPoints)
    {
        int systems = Math.Max(SystemsVisited, Math.Max(0, systemsVisited));
        int research = Math.Max(ResearchPoints, Math.Max(0, researchPoints));
        if (systems == SystemsVisited && research == ResearchPoints)
        {
            return this;
        }

        var next = this with { SystemsVisited = systems, ResearchPoints = research };
        JumpTech unlocked = TravelProgression.UnlockedTech(next);
        return (int)unlocked > (int)next.Tech ? next with { Tech = unlocked } : next;
    }

    /// <summary>Записывает завершённый прыжок и автоматически выбирает открывшуюся технологию.</summary>
    /// <param name="jumps">Число выполненных прыжков (≥ 1).</param>
    /// <param name="distanceLy">Пройденная дистанция, св. лет.</param>
    /// <param name="newSystems">Сколько новых систем открыто этим прыжком.</param>
    /// <param name="researchPoints">Сколько очков исследований получено.</param>
    /// <returns>Обновлённый прогресс.</returns>
    public TravelProgress RecordJump(int jumps, double distanceLy, int newSystems = 0, int researchPoints = 0)
    {
        int safeJumps = Math.Max(1, jumps);
        double safeDistance = double.IsFinite(distanceLy) && distanceLy > 0.0 ? distanceLy : 0.0;
        var next = this with
        {
            CompletedJumps = SafeAdd(CompletedJumps, safeJumps),
            SystemsVisited = SafeAdd(SystemsVisited, Math.Max(0, newSystems)),
            DistanceLy = Math.Min(MaxFuel, DistanceLy + safeDistance),
            ResearchPoints = SafeAdd(ResearchPoints, Math.Max(0, researchPoints)),
        };
        JumpTech unlocked = TravelProgression.UnlockedTech(next);
        return (int)unlocked > (int)next.Tech ? next with { Tech = unlocked } : next;
    }

    /// <summary>Устанавливает топливо профиля с прижатием к допустимому диапазону.</summary>
    /// <param name="fuel">Новое топливо; <see cref="double.NaN"/> — ноль.</param>
    /// <returns>Копия прогресса с безопасным топливом.</returns>
    public TravelProgress WithFuel(double fuel)
        => this with { Fuel = ClampFuel(fuel) };

    /// <summary>
    /// Возвращает нормализованную копию: версия схемы, сид, технология и числа прижаты
    /// к безопасным значениям. Технология не может быть выше изученной по показателям.
    /// </summary>
    /// <param name="worldSeed">Ожидаемый мировой сид.</param>
    /// <param name="report">Отчёт нормализации.</param>
    /// <returns>Безопасная копия прогресса.</returns>
    public TravelProgress Normalized(ulong worldSeed, out TravelProgressReport report)
    {
        bool schemaClamped = false;
        bool seedReplaced = false;
        bool techClamped = false;
        bool fieldsSanitized = false;

        int schema = SchemaVersion;
        if (schema < 1 || schema > CurrentSchemaVersion)
        {
            schema = CurrentSchemaVersion;
            schemaClamped = true;
        }

        ulong seed = WorldSeed;
        if (worldSeed != 0UL && seed != worldSeed)
        {
            seed = worldSeed;
            seedReplaced = true;
        }

        JumpTech tech = Enum.IsDefined(typeof(JumpTech), Tech) ? Tech : JumpTech.Standard;
        if (tech != Tech)
        {
            fieldsSanitized = true;
        }

        int jumps = ClampCount(CompletedJumps);
        int systems = ClampCount(SystemsVisited);
        int research = ClampCount(ResearchPoints);
        if (jumps != CompletedJumps || systems != SystemsVisited || research != ResearchPoints)
        {
            fieldsSanitized = true;
        }

        double fuel = ClampFuel(Fuel);
        if (!fuel.Equals(Fuel))
        {
            fieldsSanitized = true;
        }

        double distance = DistanceLy;
        if (!double.IsFinite(distance) || distance < 0.0)
        {
            distance = 0.0;
            fieldsSanitized = true;
        }

        var candidate = new TravelProgress
        {
            WorldSeed = seed,
            Tech = tech,
            Fuel = fuel,
            CompletedJumps = jumps,
            SystemsVisited = systems,
            DistanceLy = distance,
            ResearchPoints = research,
            SchemaVersion = schema,
        };

        JumpTech unlocked = TravelProgression.UnlockedTech(candidate);
        if ((int)candidate.Tech > (int)unlocked)
        {
            candidate = candidate with { Tech = unlocked };
            techClamped = true;
        }

        report = new TravelProgressReport(schemaClamped, seedReplaced, techClamped, fieldsSanitized);
        return candidate;
    }

    /// <summary>Сериализует прогресс в JSON (camelCase, инвариантная культура).</summary>
    /// <returns>Детерминированная JSON-строка.</returns>
    public string ToJson()
        => JsonConvert.SerializeObject(Normalized(WorldSeed, out _), TravelJson.Settings);

    /// <summary>Десериализует прогресс из JSON и нормализует его.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <returns>Нормализованный прогресс.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы новее поддерживаемой.</exception>
    public static TravelProgress FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустые данные прогресса путешествий.");
        }

        TravelProgress? parsed;
        try
        {
            parsed = JsonConvert.DeserializeObject<TravelProgress>(json, TravelJson.Settings);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Данные прогресса путешествий повреждены.", ex);
        }

        if (parsed is null)
        {
            throw new InvalidDataException("Данные прогресса путешествий не содержат объекта.");
        }

        if (parsed.SchemaVersion > CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                "Версия схемы прогресса путешествий " + parsed.SchemaVersion.ToString(CultureInfo.InvariantCulture)
                + " новее поддерживаемой " + CurrentSchemaVersion.ToString(CultureInfo.InvariantCulture) + ".");
        }

        return parsed.Normalized(parsed.WorldSeed, out _);
    }

    /// <summary>Пробует десериализовать прогресс без исключений.</summary>
    /// <param name="json">JSON или <see langword="null"/>.</param>
    /// <param name="progress">Результат или <see langword="null"/>.</param>
    /// <param name="error">Текст ошибки или пустая строка.</param>
    /// <returns><see langword="true"/>, если прогресс прочитан.</returns>
    public static bool TryFromJson(string? json, out TravelProgress? progress, out string error)
    {
        progress = null;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            progress = FromJson(json);
            return true;
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException)
        {
            error = ex.Message;
            return false;
        }
    }

    private static int SafeAdd(int value, int delta)
    {
        long sum = (long)value + delta;
        return sum >= int.MaxValue ? int.MaxValue : (int)Math.Max(0L, sum);
    }

    private static int ClampCount(int value) => Math.Max(0, value);

    private static double ClampFuel(double value)
    {
        if (double.IsNaN(value) || value < 0.0)
        {
            return 0.0;
        }

        return value > MaxFuel ? MaxFuel : value;
    }
}