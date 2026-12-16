using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Clans;

/// <summary>
/// Фасад операций кланового модуля Phase 0: создание, участники, роли, казна, цели,
/// улучшения, склад/базы, чат, сходки, войны, рейтинги и тик.
/// </summary>
/// <remarks>
/// <para>
/// Автономный детерминированный модуль без сети, UI, <c>WorldSimulation</c> и снимка.
/// Время задаётся игровыми тиками снаружи; случайность — только через <c>SeedHelper</c>/
/// <c>DeterministicRandom</c> для кодов приглашения. Все мутации валидируют права, лимиты и
/// запреты и возвращают <see cref="ClanResult"/> с русской причиной отказа.
/// </para>
/// <para>
/// Реестр <see cref="Registry"/> хранит кланы и войны; снимок состояния для сохранения —
/// <see cref="ClanSaveState"/> (JSON camelCase, версия схемы 1).
/// </para>
/// </remarks>
public sealed partial class ClanSystem
{
    private readonly ClanRegistry _registry;

    /// <summary>Создаёт систему кланов с нулевым мировым сидом.</summary>
    public ClanSystem()
        : this(0UL)
    {
    }

    /// <summary>Создаёт систему кланов с указанным мировым сидом.</summary>
    /// <param name="worldSeed">Мировой сид для производных кодов приглашений.</param>
    public ClanSystem(ulong worldSeed)
    {
        _registry = new ClanRegistry(worldSeed);
    }

    internal ClanSystem(ClanRegistry registry)
    {
        _registry = registry;
        CurrentTick = registry.LastTick;
    }

    /// <summary>Реестр кланов и войн (только чтение для внешнего кода).</summary>
    public ClanRegistry Registry => _registry;

    /// <summary>Мировой сид системы.</summary>
    public ulong WorldSeed => _registry.WorldSeed;

    /// <summary>Последний обработанный игровой тик.</summary>
    public long CurrentTick { get; private set; }

    /// <summary>Кланы в порядке возрастания идентификатора.</summary>
    public IReadOnlyList<ClanState> Clans => _registry.Clans;

    /// <summary>Войны в порядке возрастания идентификатора.</summary>
    public IReadOnlyList<ClanWar> Wars => _registry.Wars;

    /// <summary>Находит клан по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="clanId">Идентификатор клана.</param>
    public ClanState? FindClanById(long clanId) => _registry.FindById(clanId);

    /// <summary>Находит клан по тегу или возвращает <see langword="null"/>.</summary>
    /// <param name="tag">Тег клана.</param>
    public ClanState? FindClanByTag(string? tag) => _registry.FindByTag(tag);

    /// <summary>Находит клан, в котором состоит игрок, или возвращает <see langword="null"/>.</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    public ClanState? FindClanByPlayer(int playerId) => _registry.FindByPlayer(playerId);

    /// <summary>Находит клан по коду приглашения или возвращает <see langword="null"/>.</summary>
    /// <param name="code">Код приглашения.</param>
    public ClanState? FindClanByJoinCode(string? code) => _registry.FindByJoinCode(code);

    /// <summary>Возвращает войны указанного клана.</summary>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="includeFinished">Включать ли завершённые и отменённые войны.</param>
    public IReadOnlyList<ClanWar> GetWarsForClan(long clanId, bool includeFinished = true)
        => _registry.GetWarsForClan(clanId, includeFinished);

    /// <summary>Возвращает ожидающие приглашения для игрока по всем кланам.</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    public IReadOnlyList<ClanInviteListing> GetPendingInvitesForPlayer(int playerId)
    {
        var result = new List<ClanInviteListing>();
        if (playerId <= 0)
        {
            return result;
        }

        for (int i = 0; i < _registry.Clans.Count; i++)
        {
            ClanState clan = _registry.Clans[i];
            ClanInvite? invite = clan.FindInvite(playerId);
            if (invite is not null)
            {
                result.Add(new ClanInviteListing(clan.Id, clan.Tag, clan.Name, invite));
            }
        }

        return result;
    }

    /// <summary>Проверяет, есть ли у игрока указанное право в клане.</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    /// <param name="clanId">Идентификатор клана.</param>
    /// <param name="permission">Проверяемое право.</param>
    public bool HasPermission(int playerId, long clanId, ClanPermission permission)
    {
        ClanState? clan = _registry.FindById(clanId);
        return clan is not null && clan.HasPermission(playerId, permission);
    }

    private void TouchTick(long tick)
    {
        long normalized = ClanRules.ClampTick(tick);
        if (normalized > CurrentTick)
        {
            CurrentTick = normalized;
            _registry.LastTick = normalized;
        }
    }

    private ClanResult? CheckPermission(
        long clanId,
        int actorId,
        ClanPermission permission,
        out ClanState clan,
        out ClanMember actor)
    {
        ClanState? found = _registry.FindById(clanId);
        if (found is null)
        {
            clan = null!;
            actor = null!;
            return ClanResult.Fail(ClanErrorCode.UnknownClan, "Клан не найден.");
        }

        ClanMember? member = found.FindMember(actorId);
        if (member is null)
        {
            clan = found;
            actor = null!;
            return ClanResult.Fail(ClanErrorCode.NotMember, "Игрок не состоит в этом клане.");
        }

        if (!ClanRoleRules.HasPermission(member.Role, permission))
        {
            clan = found;
            actor = member;
            return ClanResult.Fail(
                ClanErrorCode.PermissionDenied,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Роль «{ClanRoleRules.GetTitle(member.Role)}» не имеет права на это действие."));
        }

        clan = found;
        actor = member;
        return null;
    }

    private ClanResult? CheckMember(long clanId, int playerId, out ClanState clan, out ClanMember member)
    {
        ClanState? found = _registry.FindById(clanId);
        if (found is null)
        {
            clan = null!;
            member = null!;
            return ClanResult.Fail(ClanErrorCode.UnknownClan, "Клан не найден.");
        }

        ClanMember? foundMember = found.FindMember(playerId);
        if (foundMember is null)
        {
            clan = found;
            member = null!;
            return ClanResult.Fail(ClanErrorCode.NotMember, "Игрок не состоит в этом клане.");
        }

        clan = found;
        member = foundMember;
        return null;
    }

    private bool TryNormalizePlayerName(string? input, out string normalized)
        => ClanRules.TryNormalizeText(input, 1, ClanRules.MaxDisplayNameLength, out normalized);

    private string NormalizePlayerNameOrFallback(string? input, int playerId)
    {
        if (TryNormalizePlayerName(input, out string normalized))
        {
            return normalized;
        }

        return string.Create(CultureInfo.InvariantCulture, $"Игрок {playerId}");
    }

    private bool TryNormalizeClanName(string? input, out string normalized)
        => ClanRules.TryNormalizeText(input, ClanRules.MinNameLength, ClanRules.MaxNameLength, out normalized);

    private static bool TryNormalizeDescription(string? input, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(input))
        {
            return true;
        }

        string trimmed = input.Trim();
        if (trimmed.Length > ClanRules.MaxDescriptionLength)
        {
            return false;
        }

        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            if (char.IsControl(c) && c != '\n' && c != '\r' && c != '\t')
            {
                return false;
            }
        }

        normalized = trimmed;
        return true;
    }

    private static bool TryNormalizeNote(string? input, int maxLength, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(input))
        {
            return true;
        }

        string trimmed = input.Trim();
        if (trimmed.Length > maxLength)
        {
            return false;
        }

        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            if (char.IsControl(c) && c != '\n' && c != '\r' && c != '\t')
            {
                return false;
            }
        }

        normalized = trimmed;
        return true;
    }

    private string GenerateUniqueJoinCode(ClanState clan)
    {
        int attempt = 0;
        while (true)
        {
            string code = ClanJoinCodes.Generate(_registry.WorldSeed, clan.Id, clan.JoinCodeRotation, attempt);
            if (!_registry.IsJoinCodeTaken(code, clan.Id))
            {
                return code;
            }

            attempt++;
        }
    }

    /// <summary>
    /// Начисляет клану очки с учётом бонуса «Летопись славы» и насыщением к лимиту.
    /// </summary>
    /// <param name="clan">Клан.</param>
    /// <param name="basePoints">Базовые очки до бонуса.</param>
    internal static void AddClanPoints(ClanState clan, long basePoints)
    {
        if (basePoints <= 0L || clan.Points >= ClanRules.MaxClanPoints)
        {
            return;
        }

        long bonusPercent = (long)Math.Floor(clan.ClanPointsBonusPercent + 1e-9);
        long boosted = basePoints;
        if (bonusPercent > 0L)
        {
            // Делим до умножения, чтобы не переполнять long на больших наградах.
            long extra = (basePoints / 100L) * bonusPercent + ((basePoints % 100L) * bonusPercent) / 100L;
            boosted = ClanRules.SafeAdd(basePoints, extra);
        }

        clan.Points = Math.Min(ClanRules.MaxClanPoints, ClanRules.SafeAdd(clan.Points, boosted));
    }

    internal static ClanTreasuryEntry AddJournal(
        ClanState clan,
        long tick,
        int actorPlayerId,
        ClanTransactionKind kind,
        long creditsDelta,
        int itemId,
        long resourceDelta,
        string note)
    {
        var entry = new ClanTreasuryEntry
        {
            EntryId = clan.Treasury.NextEntryId,
            Tick = ClanRules.ClampTick(tick),
            ActorPlayerId = Math.Max(0, actorPlayerId),
            Kind = kind,
            CreditsDelta = creditsDelta,
            ItemId = itemId < -1 ? -1 : itemId,
            ResourceDelta = resourceDelta,
            Note = ClanRules.Truncate(note, ClanRules.MaxNoteLength),
        };

        clan.Treasury.NextEntryId = ClanRules.SafeAdd(clan.Treasury.NextEntryId, 1L);
        if (clan.Treasury.NextEntryId < 1L)
        {
            clan.Treasury.NextEntryId = 1L;
        }

        clan.Treasury.Journal.Add(entry);
        if (clan.Treasury.Journal.Count > ClanRules.MaxTreasuryJournalEntries)
        {
            clan.Treasury.Journal.RemoveAt(0);
        }

        return entry;
    }
}
