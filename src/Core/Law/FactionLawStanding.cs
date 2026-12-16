using System;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Law;

/// <summary>
/// Источник репутации и межфракционных отношений для модуля права.
/// </summary>
/// <remarks>
/// Модуль права только читает фракционные данные и никогда их не меняет: слой объявлен интерфейсом,
/// поэтому ядро розыска остаётся автономным и тестируемым без <see cref="FactionSystem"/>.
/// </remarks>
public interface IFactionStandingSource
{
    /// <summary>Возвращает репутацию актора у фракции.</summary>
    /// <param name="faction">Фракция.</param>
    /// <param name="actorId">Актор; <see langword="null"/> или пусто — игрок.</param>
    int GetReputation(FactionId faction, string? actorId = null);

    /// <summary>Возвращает политическую стойку отношения двух фракций.</summary>
    /// <param name="first">Первая фракция.</param>
    /// <param name="second">Вторая фракция.</param>
    FactionRelationStance GetRelationStance(FactionId first, FactionId second);
}

/// <summary>Нейтральный источник отношений: репутация 0, все фракции нейтральны.</summary>
public sealed class NeutralFactionStandingSource : IFactionStandingSource
{
    /// <summary>Единственный экземпляр нейтрального источника.</summary>
    public static NeutralFactionStandingSource Instance { get; } = new();

    /// <inheritdoc />
    public int GetReputation(FactionId faction, string? actorId = null) => 0;

    /// <inheritdoc />
    public FactionRelationStance GetRelationStance(FactionId first, FactionId second)
        => first == second ? FactionRelationStance.Allied : FactionRelationStance.Neutral;
}

/// <summary>Адаптер только для чтения поверх <see cref="FactionSystem"/>.</summary>
public sealed class FactionSystemStandingSource : IFactionStandingSource
{
    private readonly FactionSystem _system;

    /// <summary>Создаёт адаптер над системой фракций.</summary>
    /// <param name="system">Система фракций (не изменяется адаптером).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public FactionSystemStandingSource(FactionSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        _system = system;
    }

    /// <summary>Система фракций, к которой привязан адаптер.</summary>
    public FactionSystem System => _system;

    /// <inheritdoc />
    public int GetReputation(FactionId faction, string? actorId = null)
        => _system.GetReputation(faction, actorId);

    /// <inheritdoc />
    public FactionRelationStance GetRelationStance(FactionId first, FactionId second)
        => _system.GetRelationStance(first, second);
}

/// <summary>
/// Формулы влияния фракционной репутации и межфракционных отношений на розыск.
/// </summary>
/// <remarks>
/// Все значения — данные-модификаторы: они не меняют репутацию и не пишут во фракционное состояние.
/// </remarks>
public static class LawStandingRules
{
    /// <summary>Нижняя граница множителя штрафа в permille.</summary>
    public const int FinePermilleMin = 500;

    /// <summary>Верхняя граница множителя штрафа в permille.</summary>
    public const int FinePermilleMax = 1500;

    /// <summary>Множитель штрафа по репутации: 1000 − rep/4, кламп 500…1500.</summary>
    /// <param name="reputation">Репутация актора у фракции (−1000…+1000).</param>
    public static int FinePermille(int reputation)
        => Math.Clamp(1000 - (reputation / 4), FinePermilleMin, FinePermilleMax);

    /// <summary>Надбавка к шансу взятки по репутации: rep/8, кламп −100…+100.</summary>
    /// <param name="reputation">Репутация актора у фракции.</param>
    public static int BribeChanceBonusPermille(int reputation)
        => Math.Clamp(reputation / 8, -100, 100);

    /// <summary>
    /// Вычисляет чувствительность правоохранительной системы: база 1000, союз с потерпевшей
    /// фракцией +250, вражда −250, плюс rep/10 (кламп −100…+100); итог клампится 500…1500.
    /// </summary>
    /// <param name="standings">Источник отношений; <see langword="null"/> — нейтральный.</param>
    /// <param name="authority">Фракция, ведущая розыск; <see langword="null"/> — нет.</param>
    /// <param name="victim">Пострадавшая фракция; <see langword="null"/> — нет.</param>
    /// <param name="reputation">Репутация актора у <paramref name="authority"/>.</param>
    public static int EnforcementSensitivityPermille(
        IFactionStandingSource? standings,
        FactionId? authority,
        FactionId? victim,
        int reputation)
    {
        int value = 1000;
        if (authority.HasValue && victim.HasValue && authority.Value != victim.Value)
        {
            IFactionStandingSource source = standings ?? NeutralFactionStandingSource.Instance;
            FactionRelationStance stance = source.GetRelationStance(authority.Value, victim.Value);
            value += stance switch
            {
                FactionRelationStance.Allied => 250,
                FactionRelationStance.Hostile => -250,
                _ => 0,
            };
        }

        value += Math.Clamp(reputation / 10, -100, 100);
        return Math.Clamp(value, 500, 1500);
    }

    /// <summary>
    /// Вычисляет множитель силы патрулей: база 1000 + уровень·60 + (чувствительность−1000)/2,
    /// кламп 100…2000.
    /// </summary>
    /// <param name="level">Уровень розыска.</param>
    /// <param name="sensitivityPermille">Чувствительность системы в permille (1000 — база).</param>
    public static int PatrolStrengthPermille(int level, int sensitivityPermille)
        => Math.Clamp(1000 + (Math.Max(0, level) * 60) + ((sensitivityPermille - 1000) / 2), 100, 2000);

    /// <summary>Возвращает репутацию у фракции или 0, если фракция не задана/нет источника.</summary>
    /// <param name="standings">Источник отношений.</param>
    /// <param name="faction">Фракция (может быть <see langword="null"/>).</param>
    /// <param name="actorId">Актор; <see langword="null"/> или пусто — игрок.</param>
    public static int TryGetReputation(IFactionStandingSource? standings, FactionId? faction, string? actorId = null)
        => standings is null || !faction.HasValue ? 0 : standings.GetReputation(faction.Value, actorId);
}
