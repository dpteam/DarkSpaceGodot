using System;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Media;

/// <summary>
/// Событие, пригодное для публикации: космическое явление, война, контракт, розыск,
/// смена правителя, бунт, катастрофа или открытие.
/// </summary>
/// <remarks>
/// Сигнал — вход генератора статей. Он не хранится в снимке мира и не заменяет
/// <see cref="CosmicEventInstance"/>: это презентационное представление события с важностью,
/// темой и необязательным актором.
/// </remarks>
public sealed record MediaEventSignal
{
    /// <summary>Максимальная длина темы/названия, символы.</summary>
    public const int MaxSubjectLength = 160;

    /// <summary>Максимальная длина подробностей, символы.</summary>
    public const int MaxDetailLength = 512;

    /// <summary>Идентификатор события (стабильный в пределах мира).</summary>
    public required ulong EventId { get; init; }

    /// <summary>Тип события.</summary>
    public required MediaEventKind Kind { get; init; }

    /// <summary>Краткая тема: что именно произошло.</summary>
    public required string Subject { get; init; }

    /// <summary>Точный адрес события.</summary>
    public required CosmicEventAddress Address { get; init; }

    /// <summary>Игровая секунда события.</summary>
    public required long EventSecond { get; init; }

    /// <summary>Важность 0..1000.</summary>
    public required int Importance { get; init; }

    /// <summary>Опасность 0..5.</summary>
    public required int DangerLevel { get; init; }

    /// <summary>Подробности для тела статьи (необязательно).</summary>
    public string Detail { get; init; } = string.Empty;

    /// <summary>Имя актора: правителя, фракции, преступника или капитана (необязательно).</summary>
    public string ActorName { get; init; } = string.Empty;

    /// <summary>Фракция актора (необязательно).</summary>
    public FactionId? ActorFaction { get; init; }

    /// <summary>Секунда устаревания события (0 — вычисляется изданием).</summary>
    public long ExpireSecond { get; init; }

    /// <summary>Короткий код сканера/источника (необязательно).</summary>
    public string ScannerCode { get; init; } = string.Empty;

    /// <summary>Семейство шаблонов.</summary>
    public MediaEventFamily Family => MediaEventSignalMap.FamilyOf(Kind);

    /// <summary>Тема для фильтров ленты.</summary>
    public MediaTopic Topic => MediaEventSignalMap.TopicOf(Kind);

    /// <summary>Проверяет инварианты сигнала.</summary>
    /// <exception cref="ArgumentException">Если строки пусты или слишком длинны.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если числа вне диапазона.</exception>
    public void Validate()
    {
        ArgumentNullException.ThrowIfNull(Address);
        if (!Enum.IsDefined(typeof(MediaEventKind), Kind))
        {
            throw new ArgumentOutOfRangeException(nameof(Kind), Kind, "Неизвестный тип события.");
        }

        if (string.IsNullOrWhiteSpace(Subject) || Subject.Length > MaxSubjectLength)
        {
            throw new ArgumentException("Тема события обязательна и не должна превышать 160 символов.", nameof(Subject));
        }

        if (Detail is null || Detail.Length > MaxDetailLength)
        {
            throw new ArgumentException("Подробности события не должны превышать 512 символов.", nameof(Detail));
        }

        if (ActorName is null || ActorName.Length > 96)
        {
            throw new ArgumentException("Имя актора не должно превышать 96 символов.", nameof(ActorName));
        }

        if (ScannerCode is null || ScannerCode.Length > 16)
        {
            throw new ArgumentException("Код сканера не должен превышать 16 символов.", nameof(ScannerCode));
        }

        if (EventSecond < 0 || ExpireSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(EventSecond), EventSecond, "Время события не может быть отрицательным.");
        }

        if (Importance is < 0 or > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(Importance), Importance, "Важность должна быть 0..1000.");
        }

        if (DangerLevel is < 0 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(DangerLevel), DangerLevel, "Опасность должна быть 0..5.");
        }

        if (ActorFaction.HasValue && !Enum.IsDefined(typeof(FactionId), ActorFaction.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(ActorFaction), ActorFaction, "Неизвестная фракция актора.");
        }
    }

    /// <summary>Строит сигнал из космического события.</summary>
    /// <param name="instance">Экземпляр события.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    public static MediaEventSignal FromCosmic(CosmicEventInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        return new MediaEventSignal
        {
            EventId = instance.Id,
            Kind = MediaEventSignalMap.ToMediaKind(instance.Kind),
            Subject = instance.Title,
            Address = instance.Address,
            EventSecond = instance.StartSecond,
            Importance = MediaEventSignalMap.ImportanceOf(instance),
            DangerLevel = instance.DangerLevel,
            Detail = instance.JournalText,
            ExpireSecond = instance.EndSecond,
            ScannerCode = instance.ScannerCode,
        };
    }

    /// <summary>Строит сигнал из записи журнала космических событий.</summary>
    /// <param name="entry">Запись журнала.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="entry"/> равен <see langword="null"/>.</exception>
    public static MediaEventSignal FromLog(CosmicEventLogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        CosmicEventDefinition? definition = CosmicEventCatalog.ById(entry.TypeId);
        MediaEventKind kind = definition == null
            ? MediaEventKind.Generic
            : MediaEventSignalMap.ToMediaKind(definition.Kind);
        int importance = Math.Clamp(300 + (entry.DangerLevel * 70), 0, 1000);
        return new MediaEventSignal
        {
            EventId = entry.EventId,
            Kind = kind,
            Subject = entry.Title,
            Address = entry.Address,
            EventSecond = entry.StartSecond,
            Importance = importance,
            DangerLevel = entry.DangerLevel,
            Detail = entry.Text,
            ExpireSecond = entry.ObservedSecond,
        };
    }

    /// <summary>Создаёт произвольный сигнал для войн, контрактов, розыска и других событий.</summary>
    /// <param name="kind">Тип события.</param>
    /// <param name="subject">Краткая тема.</param>
    /// <param name="address">Адрес.</param>
    /// <param name="eventSecond">Игровая секунда.</param>
    /// <param name="eventId">Идентификатор события (0 — допустим для локального использования).</param>
    /// <param name="importance">Важность 0..1000.</param>
    /// <param name="dangerLevel">Опасность 0..5.</param>
    /// <param name="detail">Подробности.</param>
    /// <param name="actorName">Имя актора.</param>
    /// <param name="actorFaction">Фракция актора.</param>
    public static MediaEventSignal Create(
        MediaEventKind kind,
        string subject,
        CosmicEventAddress address,
        long eventSecond,
        ulong eventId = 0UL,
        int importance = 500,
        int dangerLevel = 2,
        string detail = "",
        string actorName = "",
        FactionId? actorFaction = null)
    {
        var signal = new MediaEventSignal
        {
            EventId = eventId,
            Kind = kind,
            Subject = subject,
            Address = address,
            EventSecond = eventSecond,
            Importance = importance,
            DangerLevel = dangerLevel,
            Detail = detail ?? string.Empty,
            ActorName = actorName ?? string.Empty,
            ActorFaction = actorFaction,
        };
        signal.Validate();
        return signal;
    }
}

/// <summary>Сопоставление космических событий с типами, семействами и темами СМИ.</summary>
public static class MediaEventSignalMap
{
    /// <summary>Переводит тип космического события в тип новости.</summary>
    /// <param name="kind">Тип космического события.</param>
    public static MediaEventKind ToMediaKind(CosmicEventKind kind) => kind switch
    {
        CosmicEventKind.BlackHoleMerger => MediaEventKind.BlackHoleMerger,
        CosmicEventKind.Supernova => MediaEventKind.Supernova,
        CosmicEventKind.Hypernova => MediaEventKind.Hypernova,
        CosmicEventKind.GammaRayBurst => MediaEventKind.GammaRayBurst,
        CosmicEventKind.StarCollision => MediaEventKind.StarCollision,
        CosmicEventKind.PlanetCollision => MediaEventKind.PlanetCollision,
        CosmicEventKind.AsteroidImpact => MediaEventKind.AsteroidImpact,
        CosmicEventKind.PlanetCapture => MediaEventKind.PlanetCapture,
        CosmicEventKind.StarBirth => MediaEventKind.StarBirth,
        CosmicEventKind.StarDeath => MediaEventKind.StarDeath,
        CosmicEventKind.PulsarGlitch => MediaEventKind.PulsarGlitch,
        CosmicEventKind.MagneticStorm => MediaEventKind.MagneticStorm,
        CosmicEventKind.RoguePlanet => MediaEventKind.RoguePlanet,
        CosmicEventKind.WanderingComet => MediaEventKind.WanderingComet,
        CosmicEventKind.StationDestroyed => MediaEventKind.StationDestroyed,
        CosmicEventKind.SettlementDestroyed => MediaEventKind.SettlementDestroyed,
        CosmicEventKind.Revolt => MediaEventKind.Revolt,
        CosmicEventKind.Epidemic => MediaEventKind.Epidemic,
        CosmicEventKind.Blockade => MediaEventKind.Blockade,
        CosmicEventKind.SolarFlare => MediaEventKind.SolarFlare,
        CosmicEventKind.RadiationStorm => MediaEventKind.RadiationStorm,
        CosmicEventKind.GravityAnomaly => MediaEventKind.GravityAnomaly,
        CosmicEventKind.GravitationalLens => MediaEventKind.GravitationalLens,
        CosmicEventKind.Wormhole => MediaEventKind.Wormhole,
        CosmicEventKind.SpaceRift => MediaEventKind.SpaceRift,
        CosmicEventKind.SignalSilence => MediaEventKind.SignalSilence,
        CosmicEventKind.Disappearance => MediaEventKind.Disappearance,
        _ => MediaEventKind.Generic,
    };

    /// <summary>Возвращает семейство шаблонов для типа события.</summary>
    /// <param name="kind">Тип новости.</param>
    public static MediaEventFamily FamilyOf(MediaEventKind kind) => kind switch
    {
        MediaEventKind.BlackHoleMerger => MediaEventFamily.BlackHole,
        MediaEventKind.Supernova
            or MediaEventKind.Hypernova
            or MediaEventKind.GammaRayBurst
            or MediaEventKind.StarCollision
            or MediaEventKind.StarBirth
            or MediaEventKind.StarDeath
            or MediaEventKind.PulsarGlitch
            or MediaEventKind.MagneticStorm
            or MediaEventKind.SolarFlare
            or MediaEventKind.RadiationStorm => MediaEventFamily.Stellar,
        MediaEventKind.PlanetCollision
            or MediaEventKind.AsteroidImpact
            or MediaEventKind.PlanetCapture
            or MediaEventKind.RoguePlanet
            or MediaEventKind.WanderingComet => MediaEventFamily.Collision,
        MediaEventKind.StationDestroyed
            or MediaEventKind.SettlementDestroyed
            or MediaEventKind.Epidemic
            or MediaEventKind.Blockade => MediaEventFamily.Civilization,
        MediaEventKind.Revolt
            or MediaEventKind.War
            or MediaEventKind.RulerChange
            or MediaEventKind.Riot => MediaEventFamily.Social,
        MediaEventKind.PlayerWanted or MediaEventKind.Contract => MediaEventFamily.Crime,
        MediaEventKind.GravityAnomaly
            or MediaEventKind.GravitationalLens
            or MediaEventKind.Wormhole
            or MediaEventKind.SpaceRift
            or MediaEventKind.Discovery => MediaEventFamily.Science,
        MediaEventKind.SignalSilence or MediaEventKind.Disappearance => MediaEventFamily.Silence,
        MediaEventKind.Disaster => MediaEventFamily.Disaster,
        _ => MediaEventFamily.Generic,
    };

    /// <summary>Возвращает тему публикации для фильтров.</summary>
    /// <param name="kind">Тип новости.</param>
    public static MediaTopic TopicOf(MediaEventKind kind) => kind switch
    {
        MediaEventKind.StationDestroyed
            or MediaEventKind.SettlementDestroyed
            or MediaEventKind.Epidemic
            or MediaEventKind.Blockade
            or MediaEventKind.Disaster => MediaTopic.Disaster,
        MediaEventKind.Revolt or MediaEventKind.RulerChange or MediaEventKind.Riot => MediaTopic.Politics,
        MediaEventKind.War => MediaTopic.War,
        MediaEventKind.PlayerWanted => MediaTopic.Crime,
        MediaEventKind.Contract => MediaTopic.Economy,
        MediaEventKind.StarBirth
            or MediaEventKind.GravityAnomaly
            or MediaEventKind.GravitationalLens
            or MediaEventKind.Wormhole
            or MediaEventKind.SpaceRift
            or MediaEventKind.Discovery => MediaTopic.Science,
        MediaEventKind.SignalSilence or MediaEventKind.Disappearance => MediaTopic.Cosmic,
        MediaEventKind.Generic => MediaTopic.Culture,
        _ => MediaTopic.Cosmic,
    };

    /// <summary>Вычисляет важность космического события 0..1000.</summary>
    /// <param name="instance">Экземпляр события.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    public static int ImportanceOf(CosmicEventInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        int rarity = instance.Rarity switch
        {
            CosmicEventRarity.Common => 120,
            CosmicEventRarity.Uncommon => 260,
            CosmicEventRarity.Rare => 440,
            CosmicEventRarity.Epic => 680,
            _ => 850,
        };
        int scale = instance.Scale switch
        {
            CosmicEventScale.Body => 0,
            CosmicEventScale.System => 25,
            CosmicEventScale.Sector => 55,
            CosmicEventScale.Galaxy => 90,
            _ => 120,
        };
        double energy = double.IsFinite(instance.EnergyMagnitude) ? instance.EnergyMagnitude : 0.0;
        int value = rarity + scale + (instance.DangerLevel * 22) + (int)Math.Round(energy * 80.0, MidpointRounding.AwayFromZero);
        return Math.Clamp(value, 0, 1000);
    }
}