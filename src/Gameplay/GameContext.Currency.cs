using System;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.Economy.Currencies;
using DarkSpace.Core.Utils;
using DarkSpace.Core.Utils.Logging;

namespace DarkSpace.Gameplay;

/// <summary>
/// Валютный кошелёк хаба в рамках игровой сессии (аддитивная часть <see cref="GameContext"/>).
/// </summary>
/// <remarks>
/// <para>
/// Источник истины по кредитам — сама игра: в предрейсовом хабе это <see cref="HubCredits"/>
/// (тот же кошелёк, что у буфета и верфи), в доковом хабе — кредиты смены
/// (<see cref="DockedShipyardCredits"/>). <see cref="Currency"/> пересчитывает их в минорные
/// единицы валюты <c>CRD</c> и держит журнал связным: покупки вне биржи попадают в журнал
/// записью перевода в кассу станции, обмен — записью обмена.
/// </para>
/// <para>
/// Журнал, реестр Архикоина и история курсов пишутся в JSON <see cref="HubCurrencySession.ToJson"/>
/// рядом с сохранениями сессии и восстанавливаются при первом обращении в новой сессии. Файл
/// привязан к мировому сиду, поэтому другая вселенная не подхватывает чужой кошелёк.
/// </para>
/// </remarks>
public static partial class GameContext
{
    private const string CurrencyLogCategory = "HubCurrency";
    private const string CurrencyWalletFilePrefix = "currency-hub-";
    private const string CurrencyWalletFileExtension = ".json";

    private static HubCurrencySession? _currencySession;
    private static GameSession? _currencyOwner;

    /// <summary>
    /// Валютный кошелёк хаба текущей сессии: лениво восстанавливается из файла кошелька или
    /// создаётся по мировому сиду с балансом кредитов игры.
    /// </summary>
    public static HubCurrencySession Currency
    {
        get
        {
            EnsureCurrencySession();
            return _currencySession!;
        }
    }

    /// <summary>
    /// Кредиты, которыми реально располагает игрок: в доке — баланс смены, иначе — предрейсовый кошелёк.
    /// </summary>
    public static double CurrencyCredits => _dockedShipyardWallet?.BalanceCredits ?? HubCredits;

    /// <summary>Кредиты игры в минорных единицах валюты <c>CRD</c> (2 знака).</summary>
    public static long CurrencyCreditsMinor => CreditsToMinor(CurrencyCredits);

    /// <summary>Переводит кредиты игры (крупные единицы) в минорные единицы валюты.</summary>
    /// <param name="credits">Кредиты; отрицательные/нечисловые значения дают 0.</param>
    public static long CreditsToMinor(double credits)
    {
        if (!double.IsFinite(credits) || credits <= 0.0)
        {
            return 0L;
        }

        decimal major;
        try
        {
            major = (decimal)credits;
        }
        catch (OverflowException)
        {
            return CurrencyLimits.MaxAmountMinor;
        }

        long minor = CurrencyMath.MajorToMinor(major, 2);
        return Math.Clamp(minor, 0L, CurrencyLimits.MaxAmountMinor);
    }

    /// <summary>
    /// Применяет баланс кошелька валют к кредитам игры после обмена.
    /// </summary>
    /// <param name="creditsMinor">Новый баланс кредитов в минорных единицах.</param>
    public static void ApplyCurrencyCredits(long creditsMinor)
    {
        double credits = (double)CurrencyMath.MinorToMajor(Math.Clamp(creditsMinor, 0L, CurrencyLimits.MaxAmountMinor), 2);
        if (_dockedShipyardWallet is not null)
        {
            double delta = credits - _dockedShipyardWallet.BalanceCredits;
            if (delta > 0.0)
            {
                _dockedShipyardWallet.Receive(delta);
            }
            else if (delta < 0.0)
            {
                _dockedShipyardWallet.TrySpend(-delta);
            }

            return;
        }

        HubCredits = Math.Max(0.0, credits);
    }

    /// <summary>Пишет журнал кошелька, реестр Архикоина и историю курсов в файл сессии.</summary>
    /// <returns><see langword="true"/>, если файл записан.</returns>
    /// <remarks>
    /// Запись атомарна (<c>.tmp</c> + замена): прерванная запись не должна оставить обрезанный
    /// JSON, иначе при следующем запуске кошелёк молча начнётся с нуля и потеряет журнал.
    /// </remarks>
    public static bool SaveCurrencyWallet()
    {
        if (_currencySession is null)
        {
            return false;
        }

        try
        {
            EnsureSaveDirectory();
            if (AtomicJsonFile.TryWrite(CurrencyWalletPath(_currencySession.WorldSeed), _currencySession.ToJson(), out Exception? error))
            {
                return true;
            }

            Log.Warning(CurrencyLogCategory, $"Не удалось записать кошелёк хаба: {error?.Message}");
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Warning(CurrencyLogCategory, $"Не удалось записать кошелёк хаба: {ex.Message}");
            return false;
        }
    }

    private static void EnsureCurrencySession()
    {
        GameSession? owner = Session;
        if (_currencySession is not null && ReferenceEquals(_currencyOwner, owner))
        {
            return;
        }

        EnsureSaveDirectory();
        ulong worldSeed = owner?.WorldSeed ?? DefaultWorldSeed;
        double credits = CurrencyCredits;
        long creditsMinor = CreditsToMinor(credits);
        HubCurrencySession? restored = TryReadCurrencyWallet(worldSeed);
        if (restored is not null)
        {
            restored.TrySetCredits(creditsMinor, restored.EpochDay, out _);
            _currencySession = restored;
        }
        else
        {
            _currencySession = HubCurrencySession.Create(worldSeed, creditsMinor, CurrencySandboxForSession(), 0L);
        }

        _currencyOwner = owner;
        Log.Info("GameContext", $"Кошелёк хаба готов: кредиты {creditsMinor} минорных единиц, сид 0x{worldSeed:X16}.");
    }

    private static CurrencySandboxFlags CurrencySandboxForSession()
        => CurrentStartPlan?.IsSandbox == true
            ? CurrencySandboxFlags.IsolatedSave
                | CurrencySandboxFlags.SeparateLedger
                | CurrencySandboxFlags.NoAchievements
                | CurrencySandboxFlags.NoLeaderboards
                | CurrencySandboxFlags.NoMarketImpact
            : CurrencySandboxFlags.None;

    private static HubCurrencySession? TryReadCurrencyWallet(ulong worldSeed)
    {
        try
        {
            string path = CurrencyWalletPath(worldSeed);
            if (!File.Exists(path))
            {
                return null;
            }

            return HubCurrencySession.TryRestore(File.ReadAllText(path), out HubCurrencySession? session) ? session : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Warning(CurrencyLogCategory, $"Не удалось прочитать кошелёк хаба: {ex.Message}");
            return null;
        }
    }

    private static string CurrencyWalletPath(ulong worldSeed)
        => Path.Combine(
            SaveDirectory,
            CurrencyWalletFilePrefix + worldSeed.ToString("X16") + CurrencyWalletFileExtension);
}