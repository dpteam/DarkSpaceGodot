using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.Clans;

/// <summary>
/// Реестр кланов и войн: детерминированные индексы по id, тегу, игроку и коду приглашения.
/// </summary>
/// <remarks>
/// Реестр хранит нормализованные модели и предоставляет только чтение наружу. Мутации
/// выполняются через <see cref="ClanSystem"/>; индексы пересчитываются обходом списков
/// (без хеш-кодов строк и случайных значений), чтобы результат не зависел от рантайма.
/// </remarks>
public sealed class ClanRegistry
{
    private readonly List<ClanState> _clans;
    private readonly List<ClanWar> _wars;
    private readonly ReadOnlyCollection<ClanState> _clansView;
    private readonly ReadOnlyCollection<ClanWar> _warsView;

    /// <summary>Создаёт пустой реестр с указанным мировым сидом.</summary>
    /// <param name="worldSeed">Мировой сид для производных кодов приглашений.</param>
    public ClanRegistry(ulong worldSeed = 0UL)
        : this(worldSeed, 0L, 1L, 1L, new List<ClanState>(), new List<ClanWar>())
    {
    }

    internal ClanRegistry(
        ulong worldSeed,
        long lastTick,
        long nextClanId,
        long nextWarId,
        List<ClanState> clans,
        List<ClanWar> wars)
    {
        WorldSeed = worldSeed;
        LastTick = Math.Max(0L, lastTick);
        NextClanId = Math.Max(1L, nextClanId);
        NextWarId = Math.Max(1L, nextWarId);
        _clans = clans ?? new List<ClanState>();
        _wars = wars ?? new List<ClanWar>();
        _clansView = _clans.AsReadOnly();
        _warsView = _wars.AsReadOnly();
    }

    /// <summary>Мировой сид, используемый для детерминированных производных значений.</summary>
    public ulong WorldSeed { get; internal set; }

    /// <summary>Последний обработанный игровой тик.</summary>
    public long LastTick { get; internal set; }

    /// <summary>Следующий идентификатор клана.</summary>
    public long NextClanId { get; internal set; }

    /// <summary>Следующий идентификатор войны.</summary>
    public long NextWarId { get; internal set; }

    /// <summary>Кланы в порядке возрастания идентификатора.</summary>
    public IReadOnlyList<ClanState> Clans => _clansView;

    /// <summary>Все войны (активные и завершённые) в порядке возрастания идентификатора.</summary>
    public IReadOnlyList<ClanWar> Wars => _warsView;

    /// <summary>Число кланов в реестре.</summary>
    public int ClanCount => _clans.Count;

    /// <summary>Находит клан по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="clanId">Идентификатор клана.</param>
    public ClanState? FindById(long clanId)
    {
        for (int i = 0; i < _clans.Count; i++)
        {
            if (_clans[i].Id == clanId)
            {
                return _clans[i];
            }
        }

        return null;
    }

    /// <summary>Находит клан по тегу (нормализуя регистр) или возвращает <see langword="null"/>.</summary>
    /// <param name="tag">Тег клана.</param>
    public ClanState? FindByTag(string? tag)
    {
        if (!ClanTagRules.TryNormalize(tag, out string normalized))
        {
            return null;
        }

        for (int i = 0; i < _clans.Count; i++)
        {
            if (string.Equals(_clans[i].Tag, normalized, StringComparison.Ordinal))
            {
                return _clans[i];
            }
        }

        return null;
    }

    /// <summary>Проверяет, занят ли тег другим кланом.</summary>
    /// <param name="tag">Проверяемый тег.</param>
    /// <param name="ignoreClanId">Идентификатор клана, который следует игнорировать (0 — никого).</param>
    public bool IsTagTaken(string? tag, long ignoreClanId = 0L)
    {
        if (!ClanTagRules.TryNormalize(tag, out string normalized))
        {
            return false;
        }

        for (int i = 0; i < _clans.Count; i++)
        {
            if (_clans[i].Id != ignoreClanId
                && string.Equals(_clans[i].Tag, normalized, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Находит клан, в котором состоит игрок, или возвращает <see langword="null"/>.</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    public ClanState? FindByPlayer(int playerId)
    {
        if (playerId <= 0)
        {
            return null;
        }

        for (int i = 0; i < _clans.Count; i++)
        {
            if (_clans[i].FindMember(playerId) is not null)
            {
                return _clans[i];
            }
        }

        return null;
    }

    /// <summary>Находит клан по коду приглашения или возвращает <see langword="null"/>.</summary>
    /// <param name="code">Код приглашения (регистр не важен).</param>
    public ClanState? FindByJoinCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        string normalized = code.Trim().ToUpperInvariant();
        for (int i = 0; i < _clans.Count; i++)
        {
            if (string.Equals(_clans[i].JoinCode, normalized, StringComparison.Ordinal))
            {
                return _clans[i];
            }
        }

        return null;
    }

    /// <summary>Проверяет, занят ли код приглашения другим кланом.</summary>
    /// <param name="code">Проверяемый код.</param>
    /// <param name="ignoreClanId">Идентификатор клана, который следует игнорировать (0 — никого).</param>
    public bool IsJoinCodeTaken(string? code, long ignoreClanId = 0L)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        string normalized = code.Trim().ToUpperInvariant();
        for (int i = 0; i < _clans.Count; i++)
        {
            if (_clans[i].Id != ignoreClanId
                && string.Equals(_clans[i].JoinCode, normalized, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Находит войну по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="warId">Идентификатор войны.</param>
    public ClanWar? FindWar(long warId)
    {
        for (int i = 0; i < _wars.Count; i++)
        {
            if (_wars[i].Id == warId)
            {
                return _wars[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает войны указанного клана (в порядке идентификатора).</summary>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="includeFinished">Включать ли завершённые и отменённые войны.</param>
    public IReadOnlyList<ClanWar> GetWarsForClan(long clanId, bool includeFinished = true)
    {
        var result = new List<ClanWar>();
        for (int i = 0; i < _wars.Count; i++)
        {
            ClanWar war = _wars[i];
            if (war.AttackerClanId != clanId && war.DefenderClanId != clanId)
            {
                continue;
            }

            if (!includeFinished && war.Status != ClanWarStatus.Active)
            {
                continue;
            }

            result.Add(war);
        }

        return result;
    }

    internal void AddClan(ClanState clan)
    {
        _clans.Add(clan);
        if (clan.Id >= NextClanId)
        {
            NextClanId = clan.Id < long.MaxValue ? clan.Id + 1L : long.MaxValue;
        }
    }

    internal bool RemoveClan(long clanId)
    {
        for (int i = 0; i < _clans.Count; i++)
        {
            if (_clans[i].Id == clanId)
            {
                _clans.RemoveAt(i);
                return true;
            }
        }

        return false;
    }

    internal void AddWar(ClanWar war)
    {
        _wars.Add(war);
        if (war.Id >= NextWarId)
        {
            NextWarId = war.Id < long.MaxValue ? war.Id + 1L : long.MaxValue;
        }
    }
}
