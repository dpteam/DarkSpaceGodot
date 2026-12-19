using System;
using System.Globalization;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Media;

/// <summary>
/// Розыскной бюллетень: кто в розыске, за что, где, сколько платят и до какого срока.
/// </summary>
/// <remarks>
/// Бюллетень — презентационное ядро новости и заготовки миссии. Он не меняет юридический статус
/// игрока и не создаёт контракт сам: <see cref="ToSignal"/> отдаёт событие в СМИ, а
/// <see cref="MediaIntegration"/> превращает новость в наводку на миссию.
/// </remarks>
public sealed record MediaWantedBulletin
{
    /// <summary>Идентификатор бюллетеня и события СМИ.</summary>
    public required ulong NoticeId { get; init; }

    /// <summary>Имя разыскиваемого или название цели.</summary>
    public required string ActorName { get; init; }

    /// <summary>Фракция-заказчик розыска.</summary>
    public required FactionId IssuerFaction { get; init; }

    /// <summary>Название фракции-заказчика.</summary>
    public required string IssuerName { get; init; }

    /// <summary>Короткая формулировка преступления.</summary>
    public required string CrimeLabel { get; init; }

    /// <summary>Точный адрес последнего известного места.</summary>
    public required CosmicEventAddress Address { get; init; }

    /// <summary>Полная строка координат с датой и идентификатором.</summary>
    public required string CoordinatesFull { get; init; }

    /// <summary>Короткая строка координат.</summary>
    public required string CoordinatesShort { get; init; }

    /// <summary>Награда в кредитах.</summary>
    public required long RewardCredits { get; init; }

    /// <summary>Опасность 0..5.</summary>
    public required int DangerLevel { get; init; }

    /// <summary>Важность 0..1000.</summary>
    public required int Importance { get; init; }

    /// <summary>Игровая секунда выпуска.</summary>
    public required long IssuedSecond { get; init; }

    /// <summary>Игровая секунда истечения.</summary>
    public required long ExpireSecond { get; init; }

    /// <summary>Детерминированный идентификатор миссии-наводки.</summary>
    public required ulong MissionId { get; init; }

    /// <summary>Проверяет инварианты бюллетеня.</summary>
    /// <exception cref="ArgumentException">Если строки пусты или слишком длинны.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если числа вне диапазона.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ActorName) || ActorName.Length > 96)
        {
            throw new ArgumentException("Имя цели розыска обязательно и не должно превышать 96 символов.", nameof(ActorName));
        }

        if (string.IsNullOrWhiteSpace(CrimeLabel) || CrimeLabel.Length > 96)
        {
            throw new ArgumentException("Формулировка преступления обязательна и не должна превышать 96 символов.", nameof(CrimeLabel));
        }

        if (!Enum.IsDefined(typeof(FactionId), IssuerFaction))
        {
            throw new ArgumentOutOfRangeException(nameof(IssuerFaction), IssuerFaction, "Неизвестная фракция-заказчик.");
        }

        if (DangerLevel is < 0 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(DangerLevel), DangerLevel, "Опасность должна быть 0..5.");
        }

        if (Importance is < 0 or > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(Importance), Importance, "Важность должна быть 0..1000.");
        }

        if (RewardCredits < MediaWantedBuilder.MinRewardCredits || RewardCredits > MediaWantedBuilder.MaxRewardCredits)
        {
            throw new ArgumentOutOfRangeException(nameof(RewardCredits), RewardCredits, "Награда вне допустимого диапазона.");
        }

        if (IssuedSecond < 0L || ExpireSecond < IssuedSecond)
        {
            throw new ArgumentOutOfRangeException(nameof(IssuedSecond), IssuedSecond, "Время бюллетеня задано некорректно.");
        }
    }

    /// <summary>Превращает бюллетень в событие СМИ о розыске.</summary>
    public MediaEventSignal ToSignal()
    {
        Validate();
        string detail = Trim(
            $"Награда: {RewardCredits.ToString(CultureInfo.InvariantCulture)} кр. · {CrimeLabel} · {CoordinatesShort}",
            MediaEventSignal.MaxDetailLength);
        return MediaEventSignal.Create(
            MediaEventKind.PlayerWanted,
            Trim("Розыск: " + ActorName, MediaEventSignal.MaxSubjectLength),
            Address,
            IssuedSecond,
            NoticeId,
            Importance,
            DangerLevel,
            detail,
            ActorName,
            IssuerFaction);
    }

    private static string Trim(string text, int maxLength)
        => text.Length <= maxLength ? text : maxLength <= 1 ? text[..maxLength] : text[..(maxLength - 1)] + "…";
}

/// <summary>
/// Детерминированный конструктор розыскных бюллетеней с координатами, наградой и миссией.
/// </summary>
/// <remarks>
/// Все числа выводятся из мирового сида, адреса и игровой секунды. Конструктор не вызывает
/// систему правосудия и не меняет розыск: он готовит событие для <see cref="MediaState.Publish"/>
/// и наводку для контрактов.
/// </remarks>
public static class MediaWantedBuilder
{
    /// <summary>Минимальная награда, кредиты.</summary>
    public const long MinRewardCredits = 500L;

    /// <summary>Максимальная награда, кредиты.</summary>
    public const long MaxRewardCredits = 5_000_000L;

    /// <summary>Срок бюллетеня по умолчанию, игровые секунды (7 суток).</summary>
    public const long DefaultDurationSeconds = 604_800L;

    /// <summary>Создаёт розыскной бюллетень.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="actorName">Имя цели.</param>
    /// <param name="crimeLabel">Формулировка преступления.</param>
    /// <param name="address">Адрес последнего известного места.</param>
    /// <param name="issuedSecond">Игровая секунда выпуска.</param>
    /// <param name="issuer">Фракция-заказчик.</param>
    /// <param name="observer">Наблюдатель для дистанции или <see langword="null"/>.</param>
    /// <param name="dangerLevel">Опасность 0..5.</param>
    /// <param name="rewardCredits">Награда или 0 — рассчитать по сиду.</param>
    /// <param name="durationSeconds">Срок действия, секунды.</param>
    /// <exception cref="ArgumentNullException">Если адрес равен <see langword="null"/>.</exception>
    public static MediaWantedBulletin Create(
        ulong worldSeed,
        string actorName,
        string crimeLabel,
        CosmicEventAddress address,
        long issuedSecond,
        FactionId issuer,
        CosmicEventAddress? observer = null,
        int dangerLevel = 3,
        long rewardCredits = 0L,
        long durationSeconds = DefaultDurationSeconds)
    {
        ArgumentNullException.ThrowIfNull(address);
        string actor = (actorName ?? string.Empty).Trim();
        if (actor.Length == 0)
        {
            actor = "неизвестный";
        }

        string crime = (crimeLabel ?? string.Empty).Trim();
        if (crime.Length == 0)
        {
            crime = "нарушение эфирного протокола";
        }

        long issued = Math.Max(0L, issuedSecond);
        long duration = Math.Max(MediaCorrectionGenerator.MinFollowUpSeconds, durationSeconds);
        long expire = SaturatingAdd(issued, duration);
        ulong root = MediaSeeds.Root(worldSeed);
        ulong key = MediaSeeds.Mix(
            MediaSeeds.PackAddress(address)
            ^ MediaSeeds.Mix((ulong)(uint)(int)issuer + 0x9E37_79B9_7F4A_7C15UL)
            ^ MediaSeeds.Mix(SeedText(actor)));
        ulong noticeId = MediaSeeds.For(root, MediaSeedPurpose.WantedNotice, key, issued, 0);
        if (noticeId == 0UL)
        {
            noticeId = 1UL;
        }

        long reward = rewardCredits > 0L
            ? Math.Clamp(rewardCredits, MinRewardCredits, MaxRewardCredits)
            : EstimateReward(worldSeed, noticeId, dangerLevel);
        int importance = Math.Clamp(320 + (Math.Clamp(dangerLevel, 0, 5) * 110), 0, 1000);
        ulong missionId = MediaSeeds.For(root, MediaSeedPurpose.MissionLead, noticeId, issued, 1);
        if (missionId == 0UL)
        {
            missionId = 1UL;
        }

        var bulletin = new MediaWantedBulletin
        {
            NoticeId = noticeId,
            ActorName = actor.Length <= 96 ? actor : actor[..96],
            IssuerFaction = issuer,
            IssuerName = MediaText.FactionLabel(issuer),
            CrimeLabel = crime.Length <= 96 ? crime : crime[..96],
            Address = address,
            CoordinatesFull = MediaAddressFormatter.FormatFull(address, observer ?? address, issued),
            CoordinatesShort = MediaAddressFormatter.FormatShort(address, observer ?? address, issued),
            RewardCredits = reward,
            DangerLevel = Math.Clamp(dangerLevel, 0, 5),
            Importance = importance,
            IssuedSecond = issued,
            ExpireSecond = expire,
            MissionId = missionId,
        };
        bulletin.Validate();
        return bulletin;
    }

    /// <summary>Рассчитывает награду по сиду и опасности.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="noticeKey">Ключ бюллетеня.</param>
    /// <param name="dangerLevel">Опасность 0..5.</param>
    public static long EstimateReward(ulong worldSeed, ulong noticeKey, int dangerLevel)
    {
        ulong hash = MediaSeeds.For(
            MediaSeeds.Root(worldSeed),
            MediaSeedPurpose.WantedReward,
            noticeKey,
            Math.Clamp(dangerLevel, 0, 5),
            0);
        long baseReward = 500L + (Math.Clamp(dangerLevel, 0, 5) * 1_500L) + (long)(hash % 2_500UL);
        return Math.Clamp(baseReward, MinRewardCredits, MaxRewardCredits);
    }

    private static ulong SeedText(string text)
    {
        // Текст цели входит в сид через детерминированный SeedHelper, а не через строковый хеш.
        return DarkSpace.Core.Utils.SeedHelper.FromString(text);
    }

    private static long SaturatingAdd(long left, long right)
    {
        if (right > 0L && left > long.MaxValue - right)
        {
            return long.MaxValue;
        }

        return left + right;
    }
}