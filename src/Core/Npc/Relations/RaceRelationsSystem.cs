using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Npc.Relations;

/// <summary>
/// Детерминированная модель отношений рас: межрасовые союз/торговля/нейтралитет/прохлада/вражда
/// и отношения игрока с расами (уважение, авторитет, страх, доверие).
/// </summary>
/// <remarks>
/// <para>
/// Модуль автономен и не изменяет ядро <c>DarkSpace.Core.Factions</c>: связь с фракциями
/// ограничена необязательным полем <see cref="RaceSeat.LawFaction"/> и производными эффектами
/// (<see cref="RaceStandingEffects"/>), которые будущая интеграция использует как данные.
/// </para>
/// <para>
/// Базовые отношения рас выводятся из <c>(worldSeed, пара индексов)</c> stateless-хешем
/// <see cref="NpcSeeds"/>, поэтому повторное создание системы даёт ту же матрицу. Изменения
/// симметричны и клампятся; JSON round-trip нормализует дубликаты и битые значения.
/// </para>
/// </remarks>
public sealed class RaceRelationsSystem
{
    private readonly ulong _worldSeed;
    private readonly ulong _root;
    private readonly List<RaceSeat> _races = new();
    private readonly List<RaceRelationEntry> _relations = new();
    private readonly List<RaceStanding> _standings = new();

    /// <summary>Создаёт систему отношений рас с заданным мировым сидом.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public RaceRelationsSystem(ulong worldSeed)
    {
        _worldSeed = worldSeed;
        _root = NpcSeeds.Root(worldSeed, NpcSeeds.ContentVersion);
    }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed => _worldSeed;

    /// <summary>Корневой сид модуля NPC.</summary>
    public ulong SeedRoot => _root;

    /// <summary>Число известных рас.</summary>
    public int RaceCount => _races.Count;

    /// <summary>Копии известных рас в порядке индекса.</summary>
    public IReadOnlyList<RaceSeat> Races
    {
        get
        {
            var copy = new RaceSeat[_races.Count];
            for (int i = 0; i < _races.Count; i++)
            {
                copy[i] = _races[i].Clone();
            }

            return copy;
        }
    }

    /// <summary>Копии всех сохранённых межрасовых отношений.</summary>
    public IReadOnlyList<RaceRelationEntry> Relations
    {
        get
        {
            var copy = new RaceRelationEntry[_relations.Count];
            for (int i = 0; i < _relations.Count; i++)
            {
                copy[i] = _relations[i].Clone();
            }

            return copy;
        }
    }

    /// <summary>Регистрирует расу с указанным индексом (или возвращает существующую).</summary>
    /// <param name="index">Индекс расы 0…<see cref="RaceRelationRules.MaxRaces"/>−1.</param>
    /// <param name="name">Название; <see langword="null"/> — процедурное имя от сида.</param>
    /// <param name="lawFaction">Фракция-законодатель расы (необязательно).</param>
    /// <returns>Копия места расы.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне допустимого диапазона.</exception>
    public RaceSeat EnsureRace(int index, string? name = null, FactionId? lawFaction = null)
    {
        if (index < 0 || index >= RaceRelationRules.MaxRaces)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Индекс расы вне допустимого диапазона.");
        }

        RaceSeat? existing = FindSeat(index);
        if (existing is not null)
        {
            return existing.Clone();
        }

        string resolvedName = string.IsNullOrWhiteSpace(name)
            ? NpcNameGenerator.GenerateRaceName(_root, index)
            : name.Trim();
        var seat = new RaceSeat
        {
            Index = index,
            Name = resolvedName,
            LawFaction = lawFaction,
            Archetype = string.Empty,
        };
        seat.Normalize();
        _races.Add(seat);

        ulong hash = NpcSeeds.For(_root, NpcSeedPurpose.RaceStanding, unchecked((ulong)(uint)index), 0L, 0);
        var standing = new RaceStanding
        {
            RaceIndex = index,
            Respect = NpcSeeds.Range(hash, -120, 121),
            Authority = 0,
            Fear = 0,
            Trust = NpcSeeds.Range(NpcSeeds.Mix(hash), -80, 81),
        };
        standing.Normalize();
        _standings.Add(standing);
        return seat.Clone();
    }

    /// <summary>Возвращает место расы или <see langword="null"/>.</summary>
    /// <param name="index">Индекс расы.</param>
    public RaceSeat? FindRace(int index) => FindSeat(index)?.Clone();

    /// <summary>Возвращает симметричное отношение двух рас (при отсутствии — выводит базовое от сида).</summary>
    /// <param name="first">Первая раса.</param>
    /// <param name="second">Вторая раса.</param>
    /// <returns>Копия записи отношений.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс расы вне диапазона.</exception>
    public RaceRelationEntry GetRelation(int first, int second)
    {
        ValidateIndex(first, nameof(first));
        ValidateIndex(second, nameof(second));
        if (first == second)
        {
            EnsureRace(first);
            return new RaceRelationEntry
            {
                FirstIndex = first,
                SecondIndex = second,
                Score = 1000,
                Fear = 0,
                TradePact = true,
            };
        }

        EnsureRace(first);
        EnsureRace(second);
        return GetOrCreateRelation(first, second).Clone();
    }

    /// <summary>Возвращает сводную ступень отношений двух рас.</summary>
    /// <param name="first">Первая раса.</param>
    /// <param name="second">Вторая раса.</param>
    public RaceRelationKind GetStance(int first, int second) => GetRelation(first, second).Kind;

    /// <summary>Задаёт отношение двух разных рас (симметрично, с клэмпами).</summary>
    /// <param name="first">Первая раса.</param>
    /// <param name="second">Вторая раса (должна отличаться).</param>
    /// <param name="score">Счёт −1000…+1000.</param>
    /// <param name="fear">Страх 0…1000; <see langword="null"/> — сохранить прежний.</param>
    /// <param name="tradePact">Торговый пакт; <see langword="null"/> — вывести из счёта.</param>
    /// <exception cref="ArgumentException">Если индексы совпадают.</exception>
    public void SetRelation(int first, int second, int score, int? fear = null, bool? tradePact = null)
    {
        ValidateIndex(first, nameof(first));
        ValidateIndex(second, nameof(second));
        if (first == second)
        {
            throw new ArgumentException("Нельзя изменить отношение расы к самой себе.", nameof(second));
        }

        EnsureRace(first);
        EnsureRace(second);
        RaceRelationEntry entry = GetOrCreateRelation(first, second);
        entry.Score = Math.Clamp(score, -1000, 1000);
        if (fear.HasValue)
        {
            entry.Fear = Math.Clamp(fear.Value, 0, 1000);
        }

        entry.TradePact = tradePact ?? entry.Score >= NpcPoliticsModel.TradeScoreThreshold;
        entry.Normalize();
    }

    /// <summary>Возвращает отношение игрока с расой (при отсутствии раса создаётся процедурно).</summary>
    /// <param name="raceIndex">Индекс расы.</param>
    public RaceStanding GetStanding(int raceIndex)
    {
        ValidateIndex(raceIndex, nameof(raceIndex));
        EnsureRace(raceIndex);
        return FindStanding(raceIndex)!.Clone();
    }

    /// <summary>Изменяет отношение игрока с расой на дельты (с клэмпами).</summary>
    /// <param name="raceIndex">Индекс расы.</param>
    /// <param name="respect">Дельта уважения.</param>
    /// <param name="authority">Дельта авторитета.</param>
    /// <param name="fear">Дельта страха.</param>
    /// <param name="trust">Дельта доверия.</param>
    /// <returns>Копия нового отношения.</returns>
    public RaceStanding ApplyStanding(int raceIndex, int respect = 0, int authority = 0, int fear = 0, int trust = 0)
    {
        ValidateIndex(raceIndex, nameof(raceIndex));
        EnsureRace(raceIndex);
        RaceStanding standing = FindStanding(raceIndex)!;
        standing.Respect = ClampAdd(standing.Respect, respect, -1000, 1000);
        standing.Authority = ClampAdd(standing.Authority, authority, -1000, 1000);
        standing.Fear = ClampAdd(standing.Fear, fear, 0, 1000);
        standing.Trust = ClampAdd(standing.Trust, trust, -1000, 1000);
        standing.Normalize();
        return standing.Clone();
    }

    /// <summary>Задаёт отношение игрока с расой явно (с клэмпами).</summary>
    /// <param name="raceIndex">Индекс расы.</param>
    /// <param name="respect">Уважение.</param>
    /// <param name="authority">Авторитет.</param>
    /// <param name="fear">Страх.</param>
    /// <param name="trust">Доверие.</param>
    /// <returns>Копия нового отношения.</returns>
    public RaceStanding SetStanding(int raceIndex, int respect, int authority, int fear, int trust)
    {
        ValidateIndex(raceIndex, nameof(raceIndex));
        EnsureRace(raceIndex);
        RaceStanding standing = FindStanding(raceIndex)!;
        standing.Respect = respect;
        standing.Authority = authority;
        standing.Fear = fear;
        standing.Trust = trust;
        standing.Normalize();
        return standing.Clone();
    }

    /// <summary>Возвращает производные эффекты отношения расы к игроку (цены, доступ, розыск, диалоги).</summary>
    /// <param name="raceIndex">Индекс расы.</param>
    public RaceStandingEffects GetEffects(int raceIndex)
        => RaceRelationRules.BuildEffects(GetStanding(raceIndex));

    /// <summary>Снимает независимый снимок матрицы отношений и отношений игрока.</summary>
    public RaceRelationsSnapshot CaptureSnapshot()
    {
        var races = new RaceSeat[_races.Count];
        for (int i = 0; i < _races.Count; i++)
        {
            races[i] = _races[i].Clone();
        }

        var relations = new RaceRelationEntry[_relations.Count];
        for (int i = 0; i < _relations.Count; i++)
        {
            relations[i] = _relations[i].Clone();
        }

        var standings = new RaceStanding[_standings.Count];
        var effects = new RaceStandingEffects[_standings.Count];
        for (int i = 0; i < _standings.Count; i++)
        {
            standings[i] = _standings[i].Clone();
            effects[i] = RaceRelationRules.BuildEffects(_standings[i]);
        }

        return new RaceRelationsSnapshot(_worldSeed, races, relations, standings, effects);
    }

    /// <summary>Создаёт сохраняемый DTO текущего состояния.</summary>
    public RaceRelationsSaveState CaptureSave()
    {
        var state = new RaceRelationsSaveState
        {
            SchemaVersion = RaceRelationsSaveState.CurrentSchemaVersion,
            WorldSeed = _worldSeed,
        };

        for (int i = 0; i < _races.Count; i++)
        {
            state.Seats.Add(_races[i].Clone());
        }

        for (int i = 0; i < _relations.Count; i++)
        {
            state.Relations.Add(_relations[i].Clone());
        }

        for (int i = 0; i < _standings.Count; i++)
        {
            state.Standings.Add(_standings[i].Clone());
        }

        state.Normalize();
        return state;
    }

    /// <summary>Сериализует состояние в JSON (camelCase, инвариантная культура).</summary>
    public string ToJson() => RaceRelationsSaveState.ToJson(CaptureSave());

    /// <summary>Восстанавливает систему из DTO сохранения с нормализацией.</summary>
    /// <param name="state">Состояние матрицы отношений.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если версия схемы несовместима.</exception>
    public static RaceRelationsSystem Restore(RaceRelationsSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.SchemaVersion != RaceRelationsSaveState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"Несовместимая версия схемы отношений рас: {state.SchemaVersion}."));
        }

        RaceRelationsSaveState normalized = state.Clone();
        var system = new RaceRelationsSystem(normalized.WorldSeed);
        for (int i = 0; i < normalized.Seats.Count; i++)
        {
            system._races.Add(normalized.Seats[i].Clone());
        }

        for (int i = 0; i < normalized.Relations.Count; i++)
        {
            system._relations.Add(normalized.Relations[i].Clone());
        }

        for (int i = 0; i < normalized.Standings.Count; i++)
        {
            system._standings.Add(normalized.Standings[i].Clone());
        }

        return system;
    }

    /// <summary>Разбирает JSON и восстанавливает систему отношений рас.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="InvalidDataException">Если JSON повреждён или версия несовместима.</exception>
    public static RaceRelationsSystem ReadJson(string json)
        => Restore(RaceRelationsSaveState.FromJson(json));

    /// <summary>Пытается разобрать JSON и восстановить систему без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="system">Восстановленная система или <see langword="null"/> при ошибке.</param>
    public static bool TryReadJson(string? json, out RaceRelationsSystem? system)
    {
        system = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            system = ReadJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private RaceSeat? FindSeat(int index)
    {
        for (int i = 0; i < _races.Count; i++)
        {
            if (_races[i].Index == index)
            {
                return _races[i];
            }
        }

        return null;
    }

    private RaceStanding? FindStanding(int raceIndex)
    {
        for (int i = 0; i < _standings.Count; i++)
        {
            if (_standings[i].RaceIndex == raceIndex)
            {
                return _standings[i];
            }
        }

        return null;
    }

    private RaceRelationEntry GetOrCreateRelation(int first, int second)
    {
        int low = Math.Min(first, second);
        int high = Math.Max(first, second);
        for (int i = 0; i < _relations.Count; i++)
        {
            if (_relations[i].FirstIndex == low && _relations[i].SecondIndex == high)
            {
                return _relations[i];
            }
        }

        ulong hash = NpcSeeds.For(
            _root,
            NpcSeedPurpose.RaceRelation,
            NpcSeeds.PackRacePair(low, high),
            0L,
            0);
        int score = NpcSeeds.Range(hash, -700, 701);
        int fear = score < -400 ? NpcSeeds.Range(NpcSeeds.Mix(hash), 100, 700) : 0;
        var entry = new RaceRelationEntry
        {
            FirstIndex = low,
            SecondIndex = high,
            Score = score,
            Fear = fear,
            TradePact = score >= NpcPoliticsModel.TradeScoreThreshold,
        };
        entry.Normalize();
        _relations.Add(entry);
        return entry;
    }

    private static int ClampAdd(int value, int delta, int min, int max)
    {
        long sum = (long)value + delta;
        return (int)Math.Clamp(sum, min, max);
    }

    private static void ValidateIndex(int index, string parameterName)
    {
        if (index < 0 || index >= RaceRelationRules.MaxRaces)
        {
            throw new ArgumentOutOfRangeException(parameterName, index, "Индекс расы вне допустимого диапазона.");
        }
    }
}
