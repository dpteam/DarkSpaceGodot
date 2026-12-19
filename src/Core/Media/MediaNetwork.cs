using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Media;

/// <summary>
/// Медиапрофиль фракции: какие каналы, соцсети и языки она считает своими.
/// </summary>
/// <remarks>
/// Профиль — статическое описание, а не состояние мира. По нему детерминированный генератор
/// строит набор изданий фракции; сами издания остаются производными от <c>(worldSeed, faction)</c>
/// и не попадают в снимок мира.
/// </remarks>
public sealed record FactionMediaProfile
{
    /// <summary>Фракция.</summary>
    public required FactionId Faction { get; init; }

    /// <summary>Название медиасети для Галнета и документов.</summary>
    public required string DisplayName { get; init; }

    /// <summary>Основной канал фракции (первым идёт в наборе).</summary>
    public required MediaOutletKind Flagship { get; init; }

    /// <summary>Каналы сети: издания, вещание, соцсеть, бюллетени.</summary>
    public required IReadOnlyList<MediaOutletKind> Channels { get; init; }

    /// <summary>Языки, принятые в сети.</summary>
    public required IReadOnlyList<MediaLanguage> Languages { get; init; }

    /// <summary>Короткий девиз медиасети.</summary>
    public required string Slogan { get; init; }

    /// <summary>Проверяет инварианты профиля.</summary>
    /// <exception cref="ArgumentException">Если каналы пусты, повторяются или не совпадают с флагманом.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если архетип или язык неизвестны.</exception>
    public void Validate()
    {
        if (!Enum.IsDefined(typeof(FactionId), Faction))
        {
            throw new ArgumentOutOfRangeException(nameof(Faction), Faction, "Неизвестная фракция медиасети.");
        }

        if (!Enum.IsDefined(typeof(MediaOutletKind), Flagship))
        {
            throw new ArgumentOutOfRangeException(nameof(Flagship), Flagship, "Неизвестный флагманский канал.");
        }

        if (Channels == null || Channels.Count == 0 || Channels.Count > MediaOutletCatalog.Count)
        {
            throw new ArgumentException("Медиасеть должна содержать от 1 до 16 каналов.", nameof(Channels));
        }

        var seen = new HashSet<MediaOutletKind>();
        for (int i = 0; i < Channels.Count; i++)
        {
            MediaOutletKind kind = Channels[i];
            if (!Enum.IsDefined(typeof(MediaOutletKind), kind) || !seen.Add(kind))
            {
                throw new ArgumentException("Каналы медиасети должны быть известны и уникальны.", nameof(Channels));
            }
        }

        if (!seen.Contains(Flagship))
        {
            throw new ArgumentException("Флагманский канал должен входить в медиасеть.", nameof(Flagship));
        }

        if (Languages == null || Languages.Count == 0)
        {
            throw new ArgumentException("Медиасеть должна содержать хотя бы один язык.", nameof(Languages));
        }

        for (int i = 0; i < Languages.Count; i++)
        {
            if (!Enum.IsDefined(typeof(MediaLanguage), Languages[i]))
            {
                throw new ArgumentOutOfRangeException(nameof(Languages), Languages[i], "Неизвестный язык медиасети.");
            }
        }
    }
}

/// <summary>
/// Каталог медиасетей шести фракций: издания, каналы, соцсети, языки и девизы.
/// </summary>
/// <remarks>
/// Каталог дополняет <see cref="MediaOutletCatalog"/>: архетипы описывают «как выглядит канал»,
/// а этот каталог — «какие каналы принадлежат фракции». Изменение состава сети меняет только
/// производные издания и не трогает golden-снимок мира.
/// </remarks>
public static class FactionMediaCatalog
{
    /// <summary>Все медиапрофили в порядке фракций.</summary>
    public static IReadOnlyList<FactionMediaProfile> All { get; } = BuildAll();

    /// <summary>Возвращает профиль фракции.</summary>
    /// <param name="faction">Фракция.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если фракция неизвестна.</exception>
    public static FactionMediaProfile Find(FactionId faction)
    {
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i].Faction == faction)
            {
                return All[i];
            }
        }

        throw new ArgumentOutOfRangeException(nameof(faction), faction, "Для фракции не задан медиапрофиль.");
    }

    private static List<FactionMediaProfile> BuildAll()
    {
        var list = new List<FactionMediaProfile>(6)
        {
            new()
            {
                Faction = FactionId.OrderOfKeepers,
                DisplayName = "Архивный круг Ордена",
                Flagship = MediaOutletKind.NewsAgency,
                Channels = new[]
                {
                    MediaOutletKind.NewsAgency,
                    MediaOutletKind.ScienceJournal,
                    MediaOutletKind.StateBroadcaster,
                    MediaOutletKind.OppositionLeaflet,
                    MediaOutletKind.LocalBulletin,
                    MediaOutletKind.SocialNetwork,
                },
                Languages = new[] { MediaLanguage.KeeperCant, MediaLanguage.MachineBinary, MediaLanguage.Imperial },
                Slogan = "Протокол важнее слуха",
            },
            new()
            {
                Faction = FactionId.VoidSyndicate,
                DisplayName = "Серые каналы Синдиката",
                Flagship = MediaOutletKind.CorporateWire,
                Channels = new[]
                {
                    MediaOutletKind.CorporateWire,
                    MediaOutletKind.Tabloid,
                    MediaOutletKind.PirateRadio,
                    MediaOutletKind.DataBroker,
                    MediaOutletKind.SocialNetwork,
                    MediaOutletKind.TradeBulletin,
                },
                Languages = new[] { MediaLanguage.SyndicateCode, MediaLanguage.TradePidgin, MediaLanguage.MachineBinary },
                Slogan = "Каждая цена имеет источник",
            },
            new()
            {
                Faction = FactionId.EmpireOfDawn,
                DisplayName = "Имперское вещание Зари",
                Flagship = MediaOutletKind.StateBroadcaster,
                Channels = new[]
                {
                    MediaOutletKind.StateBroadcaster,
                    MediaOutletKind.NewsAgency,
                    MediaOutletKind.MilitaryCommunique,
                    MediaOutletKind.GossipColumn,
                    MediaOutletKind.SocialNetwork,
                    MediaOutletKind.LocalBulletin,
                },
                Languages = new[] { MediaLanguage.Imperial, MediaLanguage.MachineBinary, MediaLanguage.ArchitectLiturgical },
                Slogan = "Свет доходит до каждого дока",
            },
            new()
            {
                Faction = FactionId.GreatArchitectCult,
                DisplayName = "Хор Великого Архитектора",
                Flagship = MediaOutletKind.ReligiousChannel,
                Channels = new[]
                {
                    MediaOutletKind.ReligiousChannel,
                    MediaOutletKind.SatiricalReview,
                    MediaOutletKind.NewsAgency,
                    MediaOutletKind.SocialNetwork,
                    MediaOutletKind.LocalBulletin,
                    MediaOutletKind.OppositionLeaflet,
                },
                Languages = new[] { MediaLanguage.ArchitectLiturgical, MediaLanguage.AlienChoir, MediaLanguage.Imperial },
                Slogan = "Камень помнит всё",
            },
            new()
            {
                Faction = FactionId.FreeTradersGuild,
                DisplayName = "Караванная сеть Гильдии",
                Flagship = MediaOutletKind.TradeBulletin,
                Channels = new[]
                {
                    MediaOutletKind.TradeBulletin,
                    MediaOutletKind.NewsAgency,
                    MediaOutletKind.ScienceJournal,
                    MediaOutletKind.CorporateWire,
                    MediaOutletKind.SocialNetwork,
                    MediaOutletKind.FrontierChronicle,
                },
                Languages = new[] { MediaLanguage.TradePidgin, MediaLanguage.SyndicateCode, MediaLanguage.Imperial },
                Slogan = "Груз идёт — новость идёт",
            },
            new()
            {
                Faction = FactionId.RustRaiders,
                DisplayName = "Эфир Ржавых",
                Flagship = MediaOutletKind.PirateRadio,
                Channels = new[]
                {
                    MediaOutletKind.PirateRadio,
                    MediaOutletKind.Tabloid,
                    MediaOutletKind.OppositionLeaflet,
                    MediaOutletKind.FrontierChronicle,
                    MediaOutletKind.SocialNetwork,
                    MediaOutletKind.SatiricalReview,
                },
                Languages = new[] { MediaLanguage.ClanPidgin, MediaLanguage.SyndicateCode, MediaLanguage.AlienChoir },
                Slogan = "Без цензуры и без гарантий",
            },
        };

        for (int i = 0; i < list.Count; i++)
        {
            list[i].Validate();
        }

        return list;
    }
}

/// <summary>
/// Готовая медиасеть: все издания шести фракций, метки владельцев и поиск по каналам.
/// </summary>
/// <remarks>
/// Сеть неизменяема и воспроизводима по мировому сиду. Она не хранит подписок, ленты и
/// прочитанного: это делает <see cref="MediaState"/>, поэтому сеть можно строить заново при
/// каждой загрузке мира без миграций сейва.
/// </remarks>
public sealed class MediaNetwork
{
    private readonly MediaOutlet[] _outlets;

    /// <summary>Создаёт медиасеть из готовых изданий.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="outlets">Издания сети.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если среди изданий есть дубликаты.</exception>
    public MediaNetwork(ulong worldSeed, IReadOnlyList<MediaOutlet> outlets)
    {
        ArgumentNullException.ThrowIfNull(outlets);
        WorldSeed = worldSeed;
        _outlets = new MediaOutlet[outlets.Count];
        var seen = new HashSet<ulong>();
        for (int i = 0; i < outlets.Count; i++)
        {
            MediaOutlet outlet = outlets[i] ?? throw new ArgumentException("Издание сети равно null.", nameof(outlets));
            outlet.Validate();
            if (!seen.Add(outlet.Id))
            {
                throw new ArgumentOutOfRangeException(nameof(outlets), outlet.Id, "Идентификаторы изданий сети должны быть уникальны.");
            }

            _outlets[i] = outlet;
        }
    }

    /// <summary>Мировой сид, из которого построена сеть.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Издания сети в порядке фракций и каналов.</summary>
    public IReadOnlyList<MediaOutlet> Outlets => new ReadOnlyCollection<MediaOutlet>(_outlets);

    /// <summary>Число изданий сети.</summary>
    public int Count => _outlets.Length;

    /// <summary>Находит издание по идентификатору.</summary>
    /// <param name="outletId">Идентификатор.</param>
    public MediaOutlet? FindById(ulong outletId)
    {
        for (int i = 0; i < _outlets.Length; i++)
        {
            if (_outlets[i].Id == outletId)
            {
                return _outlets[i];
            }
        }

        return null;
    }

    /// <summary>Издания фракции в порядке идентификатора.</summary>
    /// <param name="faction">Фракция.</param>
    public MediaOutlet[] ForFaction(FactionId faction)
    {
        var result = new List<MediaOutlet>(FactionMediaCatalog.Find(faction).Channels.Count);
        for (int i = 0; i < _outlets.Length; i++)
        {
            if (_outlets[i].OwnerFaction == faction)
            {
                result.Add(_outlets[i]);
            }
        }

        result.Sort(static (left, right) => left.Id.CompareTo(right.Id));
        return result.ToArray();
    }

    /// <summary>Издания заданного архетипа в порядке идентификатора.</summary>
    /// <param name="kind">Архетип.</param>
    public MediaOutlet[] ForKind(MediaOutletKind kind)
    {
        var result = new List<MediaOutlet>(_outlets.Length);
        for (int i = 0; i < _outlets.Length; i++)
        {
            if (_outlets[i].Kind == kind)
            {
                result.Add(_outlets[i]);
            }
        }

        result.Sort(static (left, right) => left.Id.CompareTo(right.Id));
        return result.ToArray();
    }

    /// <summary>Флагманское издание фракции или <see langword="null"/>.</summary>
    /// <param name="faction">Фракция.</param>
    public MediaOutlet? FlagshipOf(FactionId faction)
    {
        FactionMediaProfile profile = FactionMediaCatalog.Find(faction);
        MediaOutlet[] factionOutlets = ForFaction(faction);
        for (int i = 0; i < factionOutlets.Length; i++)
        {
            if (factionOutlets[i].Kind == profile.Flagship)
            {
                return factionOutlets[i];
            }
        }

        return factionOutlets.Length > 0 ? factionOutlets[0] : null;
    }
}

/// <summary>
/// Детерминированный генератор медиасетей фракций: по мировому сиду создаёт каналы, соцсети и
/// издания для каждой фракции.
/// </summary>
/// <remarks>
/// Генератор использует публичный <see cref="MediaOutletGenerator"/> и не меняет его формул:
/// названия, языки, репутация и регионы остаются теми же, что у одиночных изданий. Меняется
/// только состав набора — какие архетипы и в каком порядке получает фракция. Поэтому golden
/// мира, снимок симуляции и расписание событий не затрагиваются.
/// </remarks>
public sealed class MediaNetworkGenerator
{
    private const ulong NetworkSalt = 0x4E45_5457_4F52_4BUL;

    private readonly MediaOutletGenerator _outletGenerator;

    /// <summary>Создаёт генератор сетей.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public MediaNetworkGenerator(ulong worldSeed)
    {
        WorldSeed = worldSeed;
        RootSeed = MediaSeeds.Root(worldSeed);
        _outletGenerator = new MediaOutletGenerator(worldSeed);
    }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Корневой сид домена СМИ.</summary>
    public ulong RootSeed { get; }

    /// <summary>Строит полную сеть всех фракций каталога.</summary>
    public MediaNetwork Build()
    {
        return Build(FactionMediaCatalog.All);
    }

    /// <summary>Строит сеть по заданным профилям.</summary>
    /// <param name="profiles">Профили фракций.</param>
    /// <exception cref="ArgumentNullException">Если список профилей равен <see langword="null"/>.</exception>
    public MediaNetwork Build(IReadOnlyList<FactionMediaProfile> profiles)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        var outlets = new List<MediaOutlet>(profiles.Count * MediaOutletCatalog.Count);
        for (int i = 0; i < profiles.Count; i++)
        {
            FactionMediaProfile profile = profiles[i];
            profile.Validate();
            IReadOnlyList<MediaOutlet> generated = GenerateFaction(profile);
            for (int j = 0; j < generated.Count; j++)
            {
                outlets.Add(generated[j]);
            }
        }

        return new MediaNetwork(WorldSeed, outlets);
    }

    /// <summary>Генерирует каналы одной фракции в порядке профиля.</summary>
    /// <param name="profile">Профиль фракции.</param>
    /// <exception cref="ArgumentNullException">Если профиль равен <see langword="null"/>.</exception>
    public IReadOnlyList<MediaOutlet> GenerateFaction(FactionMediaProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        profile.Validate();
        ulong ownerSeed = MediaSeeds.Mix(
            RootSeed
            ^ NetworkSalt
            ^ ((ulong)(uint)(int)profile.Faction * 0x9E37_79B9_7F4A_7C15UL));
        var outlets = new MediaOutlet[profile.Channels.Count];
        for (int i = 0; i < outlets.Length; i++)
        {
            MediaOutlet generated = _outletGenerator.Generate(ownerSeed, i, profile.Faction, profile.Channels[i]);
            // Язык сети задаёт профиль фракции: иначе издание могло бы выпасть из своей медиасети.
            ulong languageHash = MediaSeeds.For(
                RootSeed,
                MediaSeedPurpose.OutletLanguage,
                MediaSeeds.PackOwner(ownerSeed, i),
                1L,
                i);
            MediaLanguage language = profile.Languages[MediaSeeds.Range(languageHash, 0, profile.Languages.Count)];
            outlets[i] = generated with { Language = language };
            outlets[i].Validate();
        }

        return outlets;
    }
}