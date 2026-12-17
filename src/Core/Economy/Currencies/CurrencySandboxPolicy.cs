using System;

namespace DarkSpace.Core.Economy.Currencies;

/// <summary>
/// Правила изоляции песочницы для валютного модуля и Архикоина.
/// </summary>
/// <remarks>
/// Песочные операции не должны смешиваться с обычным прогрессом: кошельки песочницы
/// помечаются флагом <see cref="CurrencyWallet.IsSandbox"/> и обслуживаются только песочным
/// сервисом обмена. Флаги изоляции отключают достижения, рейтинги, влияние на рынок и
/// требуют отдельного журнала/реестра.
/// </remarks>
public static class CurrencySandboxPolicy
{
    /// <summary>Флаги, меняющие экономику обмена (спред, комиссии, курсы, Архикоин).</summary>
    public const CurrencySandboxFlags EconomyMask =
        CurrencySandboxFlags.FreeExchange
        | CurrencySandboxFlags.NoFees
        | CurrencySandboxFlags.NoSpread
        | CurrencySandboxFlags.FixedRates
        | CurrencySandboxFlags.FreeArchicoin;

    /// <summary>Флаги, изолирующие песочницу от обычного прогресса и рейтингов.</summary>
    public const CurrencySandboxFlags IsolationMask =
        CurrencySandboxFlags.IsolatedSave
        | CurrencySandboxFlags.NoAchievements
        | CurrencySandboxFlags.NoLeaderboards
        | CurrencySandboxFlags.NoMarketImpact
        | CurrencySandboxFlags.SeparateLedger;

    /// <summary>Отбрасывает неизвестные биты флагов песочницы.</summary>
    /// <param name="flags">Исходные флаги.</param>
    public static CurrencySandboxFlags Normalize(CurrencySandboxFlags flags) => flags & CurrencySandboxFlags.All;

    /// <summary>Возвращает <see langword="true"/>, если включён хотя бы один флаг песочницы.</summary>
    /// <param name="flags">Флаги песочницы.</param>
    public static bool IsSandbox(CurrencySandboxFlags flags) => Normalize(flags) != CurrencySandboxFlags.None;

    /// <summary>Возвращает <see langword="true"/>, если песочница изолирована от обычного мира.</summary>
    /// <param name="flags">Флаги песочницы.</param>
    public static bool IsIsolated(CurrencySandboxFlags flags)
        => (Normalize(flags) & (CurrencySandboxFlags.IsolatedSave | CurrencySandboxFlags.SeparateLedger))
            != CurrencySandboxFlags.None;

    /// <summary>Требуется ли отдельный журнал/реестр для этих флагов.</summary>
    /// <param name="flags">Флаги песочницы.</param>
    public static bool RequiresSeparateLedger(CurrencySandboxFlags flags)
        => IsIsolated(flags) || Normalize(flags).HasFlag(CurrencySandboxFlags.SeparateLedger);

    /// <summary>Включён ли бесплатный обмен (без спреда и комиссий).</summary>
    /// <param name="flags">Флаги песочницы.</param>
    public static bool HasFreeExchange(CurrencySandboxFlags flags)
        => Normalize(flags).HasFlag(CurrencySandboxFlags.FreeExchange);

    /// <summary>Включены ли нулевые комиссии.</summary>
    /// <param name="flags">Флаги песочницы.</param>
    public static bool HasNoFees(CurrencySandboxFlags flags)
        => Normalize(flags).HasFlag(CurrencySandboxFlags.NoFees) || HasFreeExchange(flags);

    /// <summary>Включён ли нулевой спред.</summary>
    /// <param name="flags">Флаги песочницы.</param>
    public static bool HasNoSpread(CurrencySandboxFlags flags)
        => Normalize(flags).HasFlag(CurrencySandboxFlags.NoSpread) || HasFreeExchange(flags);

    /// <summary>Включены ли фиксированные курсы без инфляции и рыночного шума.</summary>
    /// <param name="flags">Флаги песочницы.</param>
    public static bool HasFixedRates(CurrencySandboxFlags flags)
        => Normalize(flags).HasFlag(CurrencySandboxFlags.FixedRates);

    /// <summary>Разрешена ли бесплатная выдача Архикоина.</summary>
    /// <param name="flags">Флаги песочницы.</param>
    public static bool AllowsFreeArchicoin(CurrencySandboxFlags flags)
        => Normalize(flags).HasFlag(CurrencySandboxFlags.FreeArchicoin);

    /// <summary>Могут ли операции с такими флагами влиять на обычный прогресс.</summary>
    /// <param name="flags">Флаги песочницы.</param>
    public static bool AllowsProgress(CurrencySandboxFlags flags)
        => (Normalize(flags) & IsolationMask) == CurrencySandboxFlags.None;

    /// <summary>Могут ли операции с такими флагами выдавать достижения.</summary>
    /// <param name="flags">Флаги песочницы.</param>
    public static bool AllowsAchievements(CurrencySandboxFlags flags)
        => (Normalize(flags)
            & (CurrencySandboxFlags.IsolatedSave | CurrencySandboxFlags.NoAchievements | CurrencySandboxFlags.SeparateLedger))
            == CurrencySandboxFlags.None;

    /// <summary>Могут ли операции с такими флагами попадать в рейтинги.</summary>
    /// <param name="flags">Флаги песочницы.</param>
    public static bool AllowsLeaderboards(CurrencySandboxFlags flags)
        => (Normalize(flags)
            & (CurrencySandboxFlags.IsolatedSave | CurrencySandboxFlags.NoLeaderboards | CurrencySandboxFlags.SeparateLedger))
            == CurrencySandboxFlags.None;

    /// <summary>Могут ли операции с такими флагами влиять на мировую экономику.</summary>
    /// <param name="flags">Флаги песочницы.</param>
    public static bool AllowsMarketImpact(CurrencySandboxFlags flags)
        => (Normalize(flags)
            & (CurrencySandboxFlags.IsolatedSave | CurrencySandboxFlags.NoMarketImpact | CurrencySandboxFlags.SeparateLedger))
            == CurrencySandboxFlags.None;
}
