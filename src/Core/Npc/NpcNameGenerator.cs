using System;
using System.Globalization;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Npc;

/// <summary>
/// Процедурный генератор имён, позывных и названий рас для NPC.
/// </summary>
/// <remarks>
/// Детерминирован: результат зависит только от корневого сида, сида NPC, фракции и поселения.
/// Строковые хеши платформы не используются — только <see cref="NpcSeeds"/> и пулы каталога.
/// </remarks>
public static class NpcNameGenerator
{
    /// <summary>Максимальная длина сгенерированного имени.</summary>
    public const int MaxNameLength = 24;

    /// <summary>Генерирует полное имя NPC.</summary>
    /// <param name="root">Корневой сид <see cref="NpcSeeds.Root(ulong)"/>.</param>
    /// <param name="npcSeed">Сид NPC.</param>
    /// <param name="faction">Фракция NPC (влияет на выбор слогов).</param>
    /// <param name="settlement">Поселение NPC (влияет на звучание).</param>
    public static string GenerateName(ulong root, ulong npcSeed, FactionId faction, SettlementKind settlement)
    {
        long epoch = ((long)faction * 100L) + (long)settlement;
        ulong hashStart = NpcSeeds.For(root, NpcSeedPurpose.NamePick, npcSeed, epoch, 0);
        ulong hashMiddle = NpcSeeds.For(root, NpcSeedPurpose.NamePick, npcSeed, epoch, 1);
        ulong hashEnd = NpcSeeds.For(root, NpcSeedPurpose.NamePick, npcSeed, epoch, 2);
        string start = NpcCatalog.NameStartsPool[NpcSeeds.Range(hashStart, 0, NpcCatalog.NameStartsPool.Count)];
        string end = NpcCatalog.NameEndsPool[NpcSeeds.Range(hashEnd, 0, NpcCatalog.NameEndsPool.Count)];
        bool useMiddle = NpcSeeds.Permille(hashMiddle) < 450;
        string middle = useMiddle
            ? NpcCatalog.NameMiddlesPool[NpcSeeds.Range(hashMiddle, 0, NpcCatalog.NameMiddlesPool.Count)]
            : string.Empty;
        string name = start + middle + end;
        return name.Length <= MaxNameLength ? name : name[..MaxNameLength];
    }

    /// <summary>Генерирует позывной/прозвище NPC.</summary>
    /// <param name="root">Корневой сид <see cref="NpcSeeds.Root(ulong)"/>.</param>
    /// <param name="npcSeed">Сид NPC.</param>
    /// <param name="faction">Фракция NPC.</param>
    public static string GenerateCallsign(ulong root, ulong npcSeed, FactionId faction)
    {
        ulong hashWord = NpcSeeds.For(root, NpcSeedPurpose.CallsignPick, npcSeed, (long)faction, 0);
        ulong hashNumber = NpcSeeds.For(root, NpcSeedPurpose.CallsignPick, npcSeed, (long)faction, 1);
        string word = NpcCatalog.CallsignWordsPool[NpcSeeds.Range(hashWord, 0, NpcCatalog.CallsignWordsPool.Count)];
        int number = NpcSeeds.Range(hashNumber, 10, 100);
        return string.Create(CultureInfo.InvariantCulture, $"{word}-{number}");
    }

    /// <summary>Генерирует название процедурной расы по индексу.</summary>
    /// <param name="root">Корневой сид <see cref="NpcSeeds.Root(ulong)"/>.</param>
    /// <param name="raceIndex">Индекс расы (0+).</param>
    public static string GenerateRaceName(ulong root, int raceIndex)
    {
        int index = Math.Max(0, raceIndex);
        ulong hashStart = NpcSeeds.For(root, NpcSeedPurpose.RaceName, unchecked((ulong)(uint)index), 0L, 0);
        ulong hashEnd = NpcSeeds.For(root, NpcSeedPurpose.RaceName, unchecked((ulong)(uint)index), 0L, 1);
        string start = NpcCatalog.NameStartsPool[NpcSeeds.Range(hashStart, 0, NpcCatalog.NameStartsPool.Count)];
        string end = NpcCatalog.NameEndsPool[NpcSeeds.Range(hashEnd, 0, NpcCatalog.NameEndsPool.Count)];
        string name = start + end + "и";
        return name.Length <= MaxNameLength ? name : name[..MaxNameLength];
    }
}
