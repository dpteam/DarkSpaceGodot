using System;
using System.Collections.Generic;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Media;

/// <summary>
/// Детерминированный генератор инопланетных изданий из мирового сида и ключа владельца
/// (расы, фракции, религии или города).
/// </summary>
/// <remarks>
/// Один и тот же набор <c>(worldSeed, ownerSeed, index, faction)</c> всегда даёт одно и то же
/// издание: название, логотип, девиз, язык, стиль, репутацию, частоту и регион. Генератор не
/// хранит состояния и не обращается к системным часам, ГПСЧ или культуре.
/// </remarks>
public sealed class MediaOutletGenerator
{
    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Корневой сид домена СМИ.</summary>
    public ulong RootSeed { get; }

    /// <summary>Создаёт генератор изданий.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public MediaOutletGenerator(ulong worldSeed)
    {
        WorldSeed = worldSeed;
        RootSeed = MediaSeeds.Root(worldSeed);
    }

    /// <summary>Генерирует издание владельца.</summary>
    /// <param name="ownerSeed">Сид расы, фракции, религии или города.</param>
    /// <param name="index">Номер издания у владельца (≥ 0).</param>
    /// <param name="faction">Фракция-владелец.</param>
    /// <param name="forcedKind">Принудительный архетип или <see langword="null"/> для выбора по сиду.</param>
    /// <param name="region">Регион-якорь или <see langword="null"/> для детерминированно выведенного.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс отрицателен или архетип/фракция неизвестны.</exception>
    public MediaOutlet Generate(
        ulong ownerSeed,
        int index,
        FactionId faction,
        MediaOutletKind? forcedKind = null,
        CosmicEventAddress? region = null)
    {
        if (index < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Номер издания не может быть отрицательным.");
        }

        if (!Enum.IsDefined(typeof(FactionId), faction))
        {
            throw new ArgumentOutOfRangeException(nameof(faction), faction, "Неизвестная фракция-владелец.");
        }

        MediaOutletKind kind = forcedKind ?? PickKind(ownerSeed, index);
        if (!Enum.IsDefined(typeof(MediaOutletKind), kind))
        {
            throw new ArgumentOutOfRangeException(nameof(forcedKind), kind, "Неизвестный архетип издания.");
        }

        MediaOutletDefinition definition = MediaOutletCatalog.Find(kind)
            ?? throw new ArgumentOutOfRangeException(nameof(forcedKind), kind, "Архетип отсутствует в каталоге.");

        ulong ownerKey = MediaSeeds.PackOwner(ownerSeed, index);
        ulong id = MediaSeeds.For(RootSeed, MediaSeedPurpose.OutletId, ownerKey, 0L, index);
        ulong nameHash = MediaSeeds.For(RootSeed, MediaSeedPurpose.OutletName, ownerKey, 0L, index);
        ulong patternHash = MediaSeeds.For(RootSeed, MediaSeedPurpose.OutletName, ownerKey, 1L, index);
        ulong logoHash = MediaSeeds.For(RootSeed, MediaSeedPurpose.OutletLogo, ownerKey, 0L, index);
        ulong mottoHash = MediaSeeds.For(RootSeed, MediaSeedPurpose.OutletMotto, ownerKey, 0L, index);
        ulong languageHash = MediaSeeds.For(RootSeed, MediaSeedPurpose.OutletLanguage, ownerKey, 0L, index);
        ulong statsHash = MediaSeeds.For(RootSeed, MediaSeedPurpose.OutletStats, ownerKey, 0L, index);
        ulong cadenceHash = MediaSeeds.For(RootSeed, MediaSeedPurpose.OutletCadence, ownerKey, 0L, index);
        ulong regionHash = MediaSeeds.For(RootSeed, MediaSeedPurpose.OutletRegion, ownerKey, 0L, index);

        string word = definition.NameWords[MediaSeeds.Range(nameHash, 0, definition.NameWords.Count)];
        string pattern = definition.NamePatterns[MediaSeeds.Range(patternHash, 0, definition.NamePatterns.Count)];
        string name = pattern.Replace("{0}", word, StringComparison.Ordinal);
        string logo = BuildLogo(definition.LogoPrefix, word, logoHash);
        string motto = definition.Mottos[MediaSeeds.Range(mottoHash, 0, definition.Mottos.Count)];
        MediaLanguage language = PickLanguage(faction, languageHash);
        long interval = MediaSeeds.RangeLong(
            cadenceHash,
            definition.MinIntervalSeconds,
            definition.MaxIntervalSeconds + 1L);
        int minimumImportance = MediaSeeds.Range(cadenceHash >> 17, definition.MinImportance, definition.MaxImportance + 1);

        var outlet = new MediaOutlet
        {
            Id = id,
            Kind = kind,
            Name = name,
            Logo = logo,
            Motto = motto,
            OwnerFaction = faction,
            OwnerName = MediaText.FactionLabel(faction),
            Language = language,
            Bias = definition.DefaultBias,
            Tone = definition.DefaultTone,
            Audience = definition.Audience,
            Reach = definition.Reach,
            VerificationPolicy = definition.VerificationPolicy,
            Region = region ?? DeriveRegion(regionHash),
            Reputation = MediaSeeds.Range(statsHash, definition.MinReputation, definition.MaxReputation + 1),
            Trust = MediaSeeds.Range(statsHash >> 13, definition.MinTrust, definition.MaxTrust + 1),
            Sensationalism = MediaSeeds.Range(
                statsHash >> 27,
                definition.MinSensationalism,
                definition.MaxSensationalism + 1),
            PublicationIntervalSeconds = interval,
            MinimumImportance = minimumImportance,
            Seed = id,
        };
        outlet.Validate();
        return outlet;
    }

    /// <summary>
    /// Генерирует набор изданий владельца с разными архетипами.
    /// </summary>
    /// <param name="ownerSeed">Сид владельца.</param>
    /// <param name="count">Число изданий (0..16; больше 16 обрезается).</param>
    /// <param name="faction">Фракция-владелец.</param>
    /// <returns>Стабильный по сиду набор изданий.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если число изданий отрицательно.</exception>
    public IReadOnlyList<MediaOutlet> GenerateSet(ulong ownerSeed, int count, FactionId faction)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "Число изданий не может быть отрицательным.");
        }

        int total = MediaOutletCatalog.Count;
        int wanted = Math.Min(count, total);
        if (wanted == 0)
        {
            return Array.Empty<MediaOutlet>();
        }

        ulong startHash = MediaSeeds.For(RootSeed, MediaSeedPurpose.OutletSetPick, ownerSeed, 0L, 0);
        int start = MediaSeeds.Range(startHash, 0, total);
        var result = new MediaOutlet[wanted];
        for (int i = 0; i < wanted; i++)
        {
            MediaOutletKind kind = (MediaOutletKind)((start + i) % total);
            result[i] = Generate(ownerSeed, i, faction, kind);
        }

        return result;
    }

    private MediaOutletKind PickKind(ulong ownerSeed, int index)
    {
        ulong hash = MediaSeeds.For(
            RootSeed,
            MediaSeedPurpose.OutletKind,
            MediaSeeds.PackOwner(ownerSeed, index),
            0L,
            index);
        int value = MediaSeeds.Range(hash, 0, MediaOutletCatalog.Count);
        MediaOutletDefinition definition = MediaOutletCatalog.All[value];
        return definition.Kind;
    }

    private static MediaLanguage PickLanguage(FactionId faction, ulong hash)
    {
        MediaLanguage[] pool = faction switch
        {
            FactionId.OrderOfKeepers => new[] { MediaLanguage.KeeperCant, MediaLanguage.MachineBinary, MediaLanguage.Imperial },
            FactionId.VoidSyndicate => new[] { MediaLanguage.SyndicateCode, MediaLanguage.TradePidgin, MediaLanguage.MachineBinary },
            FactionId.EmpireOfDawn => new[] { MediaLanguage.Imperial, MediaLanguage.MachineBinary, MediaLanguage.ArchitectLiturgical },
            FactionId.GreatArchitectCult => new[] { MediaLanguage.ArchitectLiturgical, MediaLanguage.AlienChoir, MediaLanguage.Imperial },
            FactionId.FreeTradersGuild => new[] { MediaLanguage.TradePidgin, MediaLanguage.SyndicateCode, MediaLanguage.Imperial },
            _ => new[] { MediaLanguage.ClanPidgin, MediaLanguage.SyndicateCode, MediaLanguage.AlienChoir },
        };
        return pool[MediaSeeds.Range(hash, 0, pool.Length)];
    }

    private CosmicEventAddress DeriveRegion(ulong hash)
    {
        int cluster = MediaSeeds.Range(hash, 0, 3);
        int group = MediaSeeds.Range(hash >> 7, 0, 3);
        int galaxy = MediaSeeds.Range(hash >> 13, 0, 8);
        int sector = MediaSeeds.Range(hash >> 20, 0, 16);
        int system = MediaSeeds.Range(hash >> 27, 0, 128);
        return CosmicEventAddress.System(cluster, group, galaxy, sector, system);
    }

    private static string BuildLogo(string prefix, string word, ulong hash)
    {
        string upper = word.ToUpperInvariant();
        if (upper.Length > 26)
        {
            upper = upper.Substring(0, 26);
        }

        // Хеш выбирает один из трёх разделителей: логотип остаётся текстовым и не требует ассетов.
        string separator = (hash & 1UL) == 0UL ? " " : "·";
        return prefix + separator + upper;
    }
}