using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Romance;

/// <summary>Настройки приватности игрока для кооперативной романтики.</summary>
public sealed class RomanceCoopSettings
{
    /// <summary>Кто может предлагать ухаживание/свидание.</summary>
    public RomancePrivacy InvitePrivacy { get; set; } = RomancePrivacy.Friends;

    /// <summary>Кто может предлагать обмен подарками.</summary>
    public RomancePrivacy GiftPrivacy { get; set; } = RomancePrivacy.Friends;

    /// <summary>Разрешены публичные проявления чувств.</summary>
    public bool AllowPublicAffection { get; set; }

    /// <summary>Разрешены парные титулы.</summary>
    public bool AllowPairTitles { get; set; } = true;

    /// <summary>Разрешено делиться записями дневника о паре.</summary>
    public bool ShareDiaryEntries { get; set; }

    /// <summary>Копия настроек.</summary>
    public RomanceCoopSettings Clone() => new()
    {
        InvitePrivacy = InvitePrivacy,
        GiftPrivacy = GiftPrivacy,
        AllowPublicAffection = AllowPublicAffection,
        AllowPairTitles = AllowPairTitles,
        ShareDiaryEntries = ShareDiaryEntries,
    };

    /// <summary>Нормализует настройки.</summary>
    public void Normalize()
    {
        if (!RomanceJson.IsDefined(InvitePrivacy))
        {
            InvitePrivacy = RomancePrivacy.Friends;
        }

        if (!RomanceJson.IsDefined(GiftPrivacy))
        {
            GiftPrivacy = RomancePrivacy.Friends;
        }
    }

    /// <summary>Проверяет, разрешена ли связь указанной степени.</summary>
    /// <param name="privacy">Уровень приватности.</param>
    /// <param name="tie">Степень связи.</param>
    public static bool Allows(RomancePrivacy privacy, RomanceSocialTie tie) => privacy switch
    {
        RomancePrivacy.Nobody => false,
        RomancePrivacy.Friends => tie is RomanceSocialTie.Friend or RomanceSocialTie.Crew,
        RomancePrivacy.Crew => tie == RomanceSocialTie.Crew,
        RomancePrivacy.Everyone => true,
        _ => false,
    };
}

/// <summary>Настройки и состояние отношений с конкретным игроком.</summary>
public sealed class RomancePeerSettings
{
    /// <summary>Идентификатор игрока.</summary>
    public ulong PeerId { get; set; }

    /// <summary>Имя игрока.</summary>
    public string PeerName { get; set; } = string.Empty;

    /// <summary>Степень связи.</summary>
    public RomanceSocialTie Tie { get; set; }

    /// <summary>Настройки приватности.</summary>
    public RomanceCoopSettings Settings { get; set; } = new();

    /// <summary>Игрок заблокирован.</summary>
    public bool IsBlocked { get; set; }

    /// <summary>Секунда последнего приглашения от владельца.</summary>
    public long LastInviteSecond { get; set; }

    /// <summary>Копия настроек.</summary>
    public RomancePeerSettings Clone() => new()
    {
        PeerId = PeerId,
        PeerName = PeerName,
        Tie = Tie,
        Settings = Settings.Clone(),
        IsBlocked = IsBlocked,
        LastInviteSecond = LastInviteSecond,
    };

    /// <summary>Нормализует настройки.</summary>
    public void Normalize()
    {
        if (!RomanceJson.IsDefined(Tie))
        {
            Tie = RomanceSocialTie.Stranger;
        }

        Settings ??= new RomanceCoopSettings();
        Settings.Normalize();
        PeerName = RomanceJson.NormalizeText(PeerName, 48);
        if (PeerName.Length == 0)
        {
            PeerName = "Игрок";
        }

        LastInviteSecond = Math.Max(0L, LastInviteSecond);
    }
}

/// <summary>Кооперативное романтическое приглашение.</summary>
public sealed class RomanceCoopInvite
{
    /// <summary>Идентификатор приглашения.</summary>
    public ulong InviteId { get; set; }

    /// <summary>Отправитель.</summary>
    public ulong FromId { get; set; }

    /// <summary>Получатель.</summary>
    public ulong ToId { get; set; }

    /// <summary>Имя отправителя.</summary>
    public string FromName { get; set; } = string.Empty;

    /// <summary>Имя получателя.</summary>
    public string ToName { get; set; } = string.Empty;

    /// <summary>Вид приглашения.</summary>
    public RomanceInviteKind Kind { get; set; }

    /// <summary>Состояние.</summary>
    public RomanceInviteState State { get; set; }

    /// <summary>Секунда создания.</summary>
    public long CreatedSecond { get; set; }

    /// <summary>Секунда истечения.</summary>
    public long ExpiresSecond { get; set; }

    /// <summary>Короткое сообщение (без откровенного).</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Сид приглашения.</summary>
    public ulong Seed { get; set; }

    /// <summary>Копия приглашения.</summary>
    public RomanceCoopInvite Clone() => new()
    {
        InviteId = InviteId,
        FromId = FromId,
        ToId = ToId,
        FromName = FromName,
        ToName = ToName,
        Kind = Kind,
        State = State,
        CreatedSecond = CreatedSecond,
        ExpiresSecond = ExpiresSecond,
        Message = Message,
        Seed = Seed,
    };

    /// <summary>Нормализует приглашение.</summary>
    public void Normalize()
    {
        if (!RomanceJson.IsDefined(Kind))
        {
            Kind = RomanceInviteKind.Courtship;
        }

        if (!RomanceJson.IsDefined(State))
        {
            State = RomanceInviteState.Pending;
        }

        FromName = RomanceJson.NormalizeText(FromName, 48);
        ToName = RomanceJson.NormalizeText(ToName, 48);
        Message = RomanceJson.NormalizeText(Message, 200);
        CreatedSecond = Math.Max(0L, CreatedSecond);
        ExpiresSecond = Math.Max(CreatedSecond + 60L, ExpiresSecond);
    }

    /// <summary>Проверяет, истекло ли приглашение.</summary>
    /// <param name="second">Текущая игровая секунда.</param>
    public bool IsExpired(long second) => second >= ExpiresSecond;
}

/// <summary>Пара игроков и парный титул.</summary>
public sealed class RomancePair
{
    /// <summary>Идентификатор пары.</summary>
    public ulong PairId { get; set; }

    /// <summary>Первый игрок.</summary>
    public ulong PlayerA { get; set; }

    /// <summary>Второй игрок.</summary>
    public ulong PlayerB { get; set; }

    /// <summary>Имя первого игрока.</summary>
    public string NameA { get; set; } = string.Empty;

    /// <summary>Имя второго игрока.</summary>
    public string NameB { get; set; } = string.Empty;

    /// <summary>Парный титул.</summary>
    public string PairedTitle { get; set; } = string.Empty;

    /// <summary>Секунда образования пары.</summary>
    public long FormedSecond { get; set; }

    /// <summary>Секунда разрыва.</summary>
    public long BrokenSecond { get; set; }

    /// <summary>Пара активна.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Число общих подарков.</summary>
    public int SharedGiftCount { get; set; }

    /// <summary>Общие достижения (до 8).</summary>
    public List<string> SharedAchievements { get; set; } = new();

    /// <summary>Копия пары.</summary>
    public RomancePair Clone()
    {
        var copy = new RomancePair
        {
            PairId = PairId,
            PlayerA = PlayerA,
            PlayerB = PlayerB,
            NameA = NameA,
            NameB = NameB,
            PairedTitle = PairedTitle,
            FormedSecond = FormedSecond,
            BrokenSecond = BrokenSecond,
            IsActive = IsActive,
            SharedGiftCount = SharedGiftCount,
        };
        copy.SharedAchievements.AddRange(SharedAchievements);
        return copy;
    }

    /// <summary>Нормализует пару.</summary>
    public void Normalize()
    {
        NameA = RomanceJson.NormalizeText(NameA, 48);
        NameB = RomanceJson.NormalizeText(NameB, 48);
        PairedTitle = RomanceJson.NormalizeText(PairedTitle, 64);
        FormedSecond = Math.Max(0L, FormedSecond);
        BrokenSecond = Math.Max(0L, BrokenSecond);
        SharedGiftCount = RomanceJson.Clamp(SharedGiftCount, 0, 1000000);
        SharedAchievements ??= new List<string>();
        var accepted = new List<string>(SharedAchievements.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < SharedAchievements.Count && accepted.Count < 8; i++)
        {
            string text = RomanceJson.NormalizeText(SharedAchievements[i], 48);
            if (text.Length > 0 && seen.Add(text))
            {
                accepted.Add(text);
            }
        }

        SharedAchievements = accepted;
        if (!IsActive)
        {
            IsActive = false;
        }
    }

    /// <summary>Проверяет, входит ли игрок в пару.</summary>
    /// <param name="playerId">Игрок.</param>
    public bool Contains(ulong playerId) => PlayerA == playerId || PlayerB == playerId;
}

/// <summary>Локальное состояние кооперативной романтики (данные для сервера).</summary>
public sealed class RomanceCoopState
{
    /// <summary>Максимум известных игроков.</summary>
    public const int MaxPeers = 256;

    /// <summary>Максимум приглашений.</summary>
    public const int MaxInvites = 128;

    /// <summary>Максимум пар.</summary>
    public const int MaxPairs = 64;

    /// <summary>Максимум ожидающих приглашений от одного игрока.</summary>
    public const int MaxPendingPerSender = 3;

    /// <summary>Кулдаун между приглашениями одному игроку.</summary>
    public const int InviteCooldownSeconds = 120;

    /// <summary>Срок жизни приглашения.</summary>
    public const int InviteLifetimeSeconds = 900;

    /// <summary>Владелец состояния.</summary>
    public ulong OwnerId { get; set; }

    /// <summary>Имя владельца состояния.</summary>
    public string OwnerName { get; set; } = "Игрок";

    /// <summary>Игровое время состояния.</summary>
    public long CurrentSecond { get; set; }

    /// <summary>Известные игроки.</summary>
    public List<RomancePeerSettings> Peers { get; set; } = new();

    /// <summary>Приглашения.</summary>
    public List<RomanceCoopInvite> Invites { get; set; } = new();

    /// <summary>Пары.</summary>
    public List<RomancePair> Pairs { get; set; } = new();

    /// <summary>Копия состояния.</summary>
    public RomanceCoopState Clone()
    {
        var copy = new RomanceCoopState
        {
            OwnerId = OwnerId,
            OwnerName = OwnerName,
            CurrentSecond = CurrentSecond,
        };
        for (int i = 0; i < Peers.Count; i++)
        {
            copy.Peers.Add(Peers[i].Clone());
        }

        for (int i = 0; i < Invites.Count; i++)
        {
            copy.Invites.Add(Invites[i].Clone());
        }

        for (int i = 0; i < Pairs.Count; i++)
        {
            copy.Pairs.Add(Pairs[i].Clone());
        }

        return copy;
    }

    /// <summary>Нормализует состояние, убирая дубликаты и битые записи.</summary>
    public void Normalize()
    {
        CurrentSecond = Math.Max(0L, CurrentSecond);
        OwnerName = RomanceJson.NormalizeText(OwnerName, 48);
        if (OwnerName.Length == 0)
        {
            OwnerName = "Игрок";
        }

        Peers ??= new List<RomancePeerSettings>();
        var peers = new List<RomancePeerSettings>(Peers.Count);
        var seenPeers = new HashSet<ulong>();
        for (int i = 0; i < Peers.Count && peers.Count < MaxPeers; i++)
        {
            RomancePeerSettings? peer = Peers[i];
            if (peer is null || peer.PeerId == 0UL || !seenPeers.Add(peer.PeerId))
            {
                continue;
            }

            peer.Normalize();
            peers.Add(peer);
        }

        Peers = peers;

        Invites ??= new List<RomanceCoopInvite>();
        var invites = new List<RomanceCoopInvite>(Invites.Count);
        var seenInvites = new HashSet<ulong>();
        for (int i = 0; i < Invites.Count && invites.Count < MaxInvites; i++)
        {
            RomanceCoopInvite? invite = Invites[i];
            if (invite is null || invite.InviteId == 0UL || !seenInvites.Add(invite.InviteId))
            {
                continue;
            }

            invite.Normalize();
            if (invite.State == RomanceInviteState.Pending && invite.IsExpired(CurrentSecond))
            {
                invite.State = RomanceInviteState.Expired;
            }

            invites.Add(invite);
        }

        Invites = invites;

        Pairs ??= new List<RomancePair>();
        var pairs = new List<RomancePair>(Pairs.Count);
        var seenPairs = new HashSet<ulong>();
        for (int i = 0; i < Pairs.Count && pairs.Count < MaxPairs; i++)
        {
            RomancePair? pair = Pairs[i];
            if (pair is null || pair.PairId == 0UL || !seenPairs.Add(pair.PairId) || !pair.IsActive)
            {
                continue;
            }

            pair.Normalize();
            pairs.Add(pair);
        }

        Pairs = pairs;
    }

    /// <summary>Возвращает настройки игрока или <see langword="null"/>.</summary>
    /// <param name="peerId">Игрок.</param>
    public RomancePeerSettings? FindPeer(ulong peerId)
    {
        for (int i = 0; i < Peers.Count; i++)
        {
            if (Peers[i].PeerId == peerId)
            {
                return Peers[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает настройки игрока, создавая их при отсутствии.</summary>
    /// <param name="peerId">Игрок.</param>
    /// <param name="peerName">Имя игрока.</param>
    /// <param name="tie">Степень связи.</param>
    public RomancePeerSettings GetOrCreatePeer(ulong peerId, string peerName, RomanceSocialTie tie)
    {
        RomancePeerSettings? existing = FindPeer(peerId);
        if (existing is not null)
        {
            return existing;
        }

        if (Peers.Count >= MaxPeers)
        {
            Peers.RemoveAt(0);
        }

        var peer = new RomancePeerSettings
        {
            PeerId = peerId,
            PeerName = peerName,
            Tie = tie,
        };
        peer.Normalize();
        Peers.Add(peer);
        return peer;
    }

    /// <summary>Возвращает приглашение или <see langword="null"/>.</summary>
    /// <param name="inviteId">Идентификатор.</param>
    public RomanceCoopInvite? FindInvite(ulong inviteId)
    {
        for (int i = 0; i < Invites.Count; i++)
        {
            if (Invites[i].InviteId == inviteId)
            {
                return Invites[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает пару или <see langword="null"/>.</summary>
    /// <param name="pairId">Идентификатор.</param>
    public RomancePair? FindPair(ulong pairId)
    {
        for (int i = 0; i < Pairs.Count; i++)
        {
            if (Pairs[i].PairId == pairId && Pairs[i].IsActive)
            {
                return Pairs[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает активную пару с игроком или <see langword="null"/>.</summary>
    /// <param name="peerId">Игрок.</param>
    public RomancePair? FindActivePairWith(ulong peerId)
    {
        for (int i = 0; i < Pairs.Count; i++)
        {
            if (Pairs[i].IsActive && Pairs[i].Contains(peerId))
            {
                return Pairs[i];
            }
        }

        return null;
    }

    /// <summary>Считает ожидающие приглашения от владельца состояния.</summary>
    public int CountPending()
    {
        int count = 0;
        for (int i = 0; i < Invites.Count; i++)
        {
            if (Invites[i].State == RomanceInviteState.Pending && Invites[i].FromId == OwnerId)
            {
                count++;
            }
        }

        return count;
    }
}

/// <summary>Причина отказа в кооперативном действии.</summary>
public enum RomanceCoopDenial
{
    /// <summary>Отказа нет.</summary>
    None = 0,

    /// <summary>Нельзя предлагать самому себе.</summary>
    Self = 1,

    /// <summary>Приватность не разрешает.</summary>
    Privacy = 2,

    /// <summary>Игрок заблокирован.</summary>
    Blocked = 3,

    /// <summary>Слишком много ожидающих приглашений.</summary>
    PendingLimit = 4,

    /// <summary>Кулдаун между приглашениями.</summary>
    Cooldown = 5,

    /// <summary>Пара уже существует.</summary>
    AlreadyPaired = 6,

    /// <summary>Действие выполняет не получатель.</summary>
    NotRecipient = 7,

    /// <summary>Приглашение не ожидает ответа.</summary>
    NotPending = 8,

    /// <summary>Приглашение истекло.</summary>
    Expired = 9,

    /// <summary>Некорректные данные.</summary>
    Invalid = 10,
}

/// <summary>Результат кооперативного действия.</summary>
public sealed class RomanceCoopResult
{
    /// <summary>Успех.</summary>
    public bool Success { get; set; }

    /// <summary>Причина отказа.</summary>
    public RomanceCoopDenial Denial { get; set; }

    /// <summary>Приглашение, если создано/изменено.</summary>
    public RomanceCoopInvite? Invite { get; set; }

    /// <summary>Пара, если создана/изменена.</summary>
    public RomancePair? Pair { get; set; }

    /// <summary>Текст для UI/чата.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Создаёт успешный результат.</summary>
    /// <param name="text">Текст.</param>
    public static RomanceCoopResult Ok(string text) => new() { Success = true, Text = text };

    /// <summary>Создаёт отказ.</summary>
    /// <param name="denial">Причина.</param>
    /// <param name="text">Текст.</param>
    public static RomanceCoopResult Fail(RomanceCoopDenial denial, string text)
        => new() { Success = false, Denial = denial, Text = text };
}

/// <summary>Генератор парных титулов.</summary>
public static class RomancePairTitles
{
    private static readonly string[] Adjectives =
    {
        "Тихая", "Далёкая", "Ясная", "Смелая", "Верная", "Ночная", "Стальная", "Светлая",
    };

    private static readonly string[] Nouns =
    {
        "звезда", "орбита", "гавань", "искра", "комета", "вахта", "тропа", "галактика",
    };

    /// <summary>Создаёт детерминированный парный титул.</summary>
    /// <param name="seed">Сид пары.</param>
    /// <param name="nameA">Имя первого игрока.</param>
    /// <param name="nameB">Имя второго игрока.</param>
    public static string Create(ulong seed, string nameA, string nameB)
    {
        ulong mixed = SeedHelper.Combine(
            seed,
            SeedHelper.FromString(nameA ?? string.Empty),
            SeedHelper.FromString(nameB ?? string.Empty));
        int adjective = RomanceSeeds.Range(mixed, 0, Adjectives.Length);
        int noun = RomanceSeeds.Range(RomanceSeeds.Mix(mixed), 0, Nouns.Length);
        return $"{Adjectives[adjective]} {Nouns[noun]}";
    }
}

/// <summary>Сервис кооперативных романтических приглашений.</summary>
/// <remarks>
/// Только взаимное согласие: приглашение создаёт отправитель, принимает или отклоняет
/// исключительно получатель. Отказ не несёт штрафов и не создаёт обязательств.
/// </remarks>
public static class RomanceCoopService
{
    /// <summary>Создаёт приглашение от владельца состояния другому игроку.</summary>
    /// <param name="state">Состояние отправителя.</param>
    /// <param name="toId">Получатель.</param>
    /// <param name="toName">Имя получателя.</param>
    /// <param name="kind">Вид приглашения.</param>
    /// <param name="recipient">Настройки получателя.</param>
    /// <param name="recipientBlocked">Получатель заблокировал отправителя.</param>
    /// <param name="tie">Степень связи.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <returns>Результат с приглашением или причиной отказа.</returns>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public static RomanceCoopResult Invite(
        RomanceCoopState state,
        ulong toId,
        string toName,
        RomanceInviteKind kind,
        RomanceCoopSettings recipient,
        bool recipientBlocked,
        RomanceSocialTie tie,
        long second)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(recipient);
        state.Normalize();
        recipient.Normalize();
        long safeSecond = Math.Max(0L, second);
        if (toId == 0UL || toId == state.OwnerId)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.Self, "нельзя предложить это самому себе");
        }

        if (recipientBlocked)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.Blocked, "получатель ограничил общение");
        }

        RomancePrivacy privacy = kind == RomanceInviteKind.Gift ? recipient.GiftPrivacy : recipient.InvitePrivacy;
        if (!RomanceCoopSettings.Allows(privacy, tie))
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.Privacy, "настройки приватности не разрешают предложение");
        }

        if (kind == RomanceInviteKind.PairTitle && !recipient.AllowPairTitles)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.Privacy, "получатель не хочет парных титулов");
        }

        if (state.FindActivePairWith(toId) is not null)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.AlreadyPaired, "вы уже в паре");
        }

        RomancePeerSettings peer = state.GetOrCreatePeer(toId, toName, tie);
        if (safeSecond - peer.LastInviteSecond < RomanceCoopState.InviteCooldownSeconds)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.Cooldown, "слишком часто");
        }

        if (state.CountPending() >= RomanceCoopState.MaxPendingPerSender)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.PendingLimit, "слишком много ожидающих приглашений");
        }

        for (int i = 0; i < state.Invites.Count; i++)
        {
            RomanceCoopInvite existing = state.Invites[i];
            if (existing.State == RomanceInviteState.Pending
                && existing.FromId == state.OwnerId
                && existing.ToId == toId
                && existing.Kind == kind)
            {
                return RomanceCoopResult.Fail(RomanceCoopDenial.PendingLimit, "приглашение уже отправлено");
            }
        }

        if (state.Invites.Count >= RomanceCoopState.MaxInvites)
        {
            state.Invites.RemoveAt(0);
        }

        ulong seed = RomanceSeeds.For(
            SeedHelper.Combine(state.OwnerId, toId, SeedHelper.FromString("romance-coop")),
            RomanceSeedPurpose.CoopInvite,
            (ulong)(uint)kind,
            safeSecond,
            state.Invites.Count);
        var invite = new RomanceCoopInvite
        {
            InviteId = seed == 0UL ? 1UL : seed,
            FromId = state.OwnerId,
            ToId = toId,
            FromName = state.OwnerName,
            ToName = toName,
            Kind = kind,
            State = RomanceInviteState.Pending,
            CreatedSecond = safeSecond,
            ExpiresSecond = safeSecond + RomanceCoopState.InviteLifetimeSeconds,
            Message = MessageFor(kind),
            Seed = seed,
        };
        invite.Normalize();
        state.Invites.Add(invite);
        state.CurrentSecond = Math.Max(state.CurrentSecond, safeSecond);
        peer.LastInviteSecond = safeSecond;
        return new RomanceCoopResult
        {
            Success = true,
            Invite = invite,
            Text = "приглашение отправлено",
        };
    }

    /// <summary>Принимает приглашение; вызывать может только получатель.</summary>
    /// <param name="state">Состояние получателя.</param>
    /// <param name="inviteId">Идентификатор приглашения.</param>
    /// <param name="actorId">Кто выполняет действие.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <returns>Результат с созданной парой (для парных видов).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static RomanceCoopResult Accept(RomanceCoopState state, ulong inviteId, ulong actorId, long second)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Normalize();
        RomanceCoopInvite? invite = state.FindInvite(inviteId);
        if (invite is null)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.Invalid, "приглашение не найдено");
        }

        if (invite.ToId != actorId)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.NotRecipient, "решает только получатель");
        }

        if (invite.State == RomanceInviteState.Expired)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.Expired, "приглашение истекло");
        }

        if (invite.State != RomanceInviteState.Pending)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.NotPending, "приглашение уже обработано");
        }

        long safeSecond = Math.Max(0L, second);
        if (invite.IsExpired(safeSecond))
        {
            invite.State = RomanceInviteState.Expired;
            return RomanceCoopResult.Fail(RomanceCoopDenial.Expired, "приглашение истекло");
        }

        invite.State = RomanceInviteState.Accepted;
        state.CurrentSecond = Math.Max(state.CurrentSecond, safeSecond);
        RomancePair? pair = null;
        if (invite.Kind is RomanceInviteKind.Courtship or RomanceInviteKind.Date or RomanceInviteKind.PairTitle)
        {
            pair = CreatePair(state, invite, safeSecond);
            state.Pairs.Add(pair);
        }

        return new RomanceCoopResult
        {
            Success = true,
            Invite = invite,
            Pair = pair,
            Text = "приглашение принято",
        };
    }

    /// <summary>Отклоняет приглашение без последствий.</summary>
    /// <param name="state">Состояние получателя.</param>
    /// <param name="inviteId">Идентификатор приглашения.</param>
    /// <param name="actorId">Кто выполняет действие.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <param name="block">Дополнительно заблокировать отправителя.</param>
    /// <returns>Результат.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static RomanceCoopResult Decline(
        RomanceCoopState state,
        ulong inviteId,
        ulong actorId,
        long second,
        bool block = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Normalize();
        RomanceCoopInvite? invite = state.FindInvite(inviteId);
        if (invite is null)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.Invalid, "приглашение не найдено");
        }

        if (invite.ToId != actorId)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.NotRecipient, "решает только получатель");
        }

        if (invite.State == RomanceInviteState.Expired)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.Expired, "приглашение истекло");
        }

        if (invite.State != RomanceInviteState.Pending)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.NotPending, "приглашение уже обработано");
        }

        invite.State = block ? RomanceInviteState.Blocked : RomanceInviteState.Declined;
        if (block)
        {
            Block(state, invite.FromId, invite.FromName);
        }

        state.CurrentSecond = Math.Max(state.CurrentSecond, Math.Max(0L, second));
        return new RomanceCoopResult
        {
            Success = true,
            Invite = invite,
            Text = block ? "приглашение отклонено, игрок заблокирован" : "приглашение отклонено",
        };
    }

    /// <summary>Отменяет своё приглашение.</summary>
    /// <param name="state">Состояние отправителя.</param>
    /// <param name="inviteId">Идентификатор.</param>
    /// <param name="actorId">Кто выполняет действие.</param>
    /// <returns>Результат.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static RomanceCoopResult Cancel(RomanceCoopState state, ulong inviteId, ulong actorId)
    {
        ArgumentNullException.ThrowIfNull(state);
        RomanceCoopInvite? invite = state.FindInvite(inviteId);
        if (invite is null)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.Invalid, "приглашение не найдено");
        }

        if (invite.FromId != actorId)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.Invalid, "отменить может только отправитель");
        }

        if (invite.State != RomanceInviteState.Pending)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.NotPending, "приглашение уже обработано");
        }

        invite.State = RomanceInviteState.Cancelled;
        return new RomanceCoopResult { Success = true, Invite = invite, Text = "приглашение отменено" };
    }

    /// <summary>Блокирует игрока: его приглашения больше не принимаются.</summary>
    /// <param name="state">Состояние владельца.</param>
    /// <param name="peerId">Игрок.</param>
    /// <param name="peerName">Имя игрока.</param>
    /// <returns>Настройки игрока.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static RomancePeerSettings Block(RomanceCoopState state, ulong peerId, string peerName)
    {
        ArgumentNullException.ThrowIfNull(state);
        RomancePeerSettings peer = state.GetOrCreatePeer(peerId, peerName, RomanceSocialTie.Stranger);
        peer.IsBlocked = true;
        for (int i = 0; i < state.Invites.Count; i++)
        {
            RomanceCoopInvite invite = state.Invites[i];
            if (invite.State == RomanceInviteState.Pending && invite.FromId == peerId)
            {
                invite.State = RomanceInviteState.Blocked;
            }
        }

        return peer;
    }

    /// <summary>Снимает блокировку.</summary>
    /// <param name="state">Состояние владельца.</param>
    /// <param name="peerId">Игрок.</param>
    /// <returns>Истина, если игрок был найден.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static bool Unblock(RomanceCoopState state, ulong peerId)
    {
        ArgumentNullException.ThrowIfNull(state);
        RomancePeerSettings? peer = state.FindPeer(peerId);
        if (peer is null)
        {
            return false;
        }

        peer.IsBlocked = false;
        return true;
    }

    /// <summary>Разрывает пару по инициативе одного из участников.</summary>
    /// <param name="state">Состояние.</param>
    /// <param name="pairId">Идентификатор пары.</param>
    /// <param name="actorId">Кто разрывает.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <returns>Результат.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static RomanceCoopResult Breakup(RomanceCoopState state, ulong pairId, ulong actorId, long second)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Normalize();
        RomancePair? pair = state.FindPair(pairId);
        if (pair is null)
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.Invalid, "пара не найдена");
        }

        if (!pair.Contains(actorId))
        {
            return RomanceCoopResult.Fail(RomanceCoopDenial.Invalid, "разорвать может только участник");
        }

        pair.IsActive = false;
        pair.BrokenSecond = Math.Max(0L, second);
        state.CurrentSecond = Math.Max(state.CurrentSecond, pair.BrokenSecond);
        return new RomanceCoopResult { Success = true, Pair = pair, Text = "пара распалась" };
    }

    /// <summary>Добавляет общий подарок паре.</summary>
    /// <param name="pair">Пара.</param>
    /// <param name="itemId">Идентификатор предмета.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="pair"/> равен <see langword="null"/>.</exception>
    public static void AddSharedGift(RomancePair pair, string itemId)
    {
        ArgumentNullException.ThrowIfNull(pair);
        pair.SharedGiftCount = Math.Min(1000000, pair.SharedGiftCount + 1);
        if (!string.IsNullOrWhiteSpace(itemId))
        {
            pair.Normalize();
        }
    }

    /// <summary>Добавляет общее достижение паре.</summary>
    /// <param name="pair">Пара.</param>
    /// <param name="achievement">Название достижения.</param>
    /// <returns>Истина, если достижение добавлено.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="pair"/> равен <see langword="null"/>.</exception>
    public static bool AddSharedAchievement(RomancePair pair, string achievement)
    {
        ArgumentNullException.ThrowIfNull(pair);
        string text = RomanceJson.NormalizeText(achievement, 48);
        if (text.Length == 0 || pair.SharedAchievements.Contains(text, StringComparer.Ordinal))
        {
            return false;
        }

        if (pair.SharedAchievements.Count >= 8)
        {
            pair.SharedAchievements.RemoveAt(0);
        }

        pair.SharedAchievements.Add(text);
        return true;
    }

    /// <summary>Создаёт DTO-снимок кооперативного состояния для сервера.</summary>
    /// <param name="state">Состояние.</param>
    /// <returns>Копия данных без протокола.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static RomanceCoopState Snapshot(RomanceCoopState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        RomanceCoopState copy = state.Clone();
        copy.Normalize();
        return copy;
    }

    private static RomancePair CreatePair(RomanceCoopState state, RomanceCoopInvite invite, long second)
    {
        ulong seed = SeedHelper.Combine(invite.Seed, state.OwnerId, invite.FromId);
        string title = RomancePairTitles.Create(seed, invite.FromName, invite.ToName);
        var pair = new RomancePair
        {
            PairId = seed == 0UL ? 1UL : seed,
            PlayerA = invite.FromId,
            PlayerB = invite.ToId,
            NameA = invite.FromName,
            NameB = invite.ToName,
            PairedTitle = title,
            FormedSecond = second,
            IsActive = true,
        };
        pair.Normalize();
        return pair;
    }

    private static string MessageFor(RomanceInviteKind kind) => kind switch
    {
        RomanceInviteKind.Courtship => "предлагаю узнать друг друга ближе",
        RomanceInviteKind.Gift => "хочу сделать тебе подарок",
        RomanceInviteKind.Date => "приглашаю на свидание",
        RomanceInviteKind.PairTitle => "хочу предложить общий титул",
        RomanceInviteKind.Breakup => "давай поговорим о нас",
        _ => "предложение",
    };
}
