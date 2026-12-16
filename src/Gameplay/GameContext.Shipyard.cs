using System;
using System.IO;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.ShipMarket;
using DarkSpace.Core.Utils.Logging;

namespace DarkSpace.Gameplay;

/// <summary>
/// Гараж верфи и общий кошелёк верфи в рамках игровой сессии (аддитивная часть <see cref="GameContext"/>).
/// </summary>
/// <remarks>
/// <para>
/// Гараж живёт в статическом контексте, чтобы покупки в предрейсовом хабе сразу попадали в полёт
/// и доковый хаб, а сохранение (<c>SaveGame.Shipyard</c>) снимало его в момент записи слота.
/// При смене сессии (<see cref="StartNew"/>, «Продолжить», <see cref="Reset"/>) гараж пересоздаётся:
/// новая игра получает пустой гараж, загрузка слота — сохранённый, старая версия сохранения —
/// импорт legacy-файла.
/// </para>
/// <para>
/// Кошелёк — единый для верфи: в предрейсовом хабе это <see cref="HubCredits"/> (тот же, что у буфета
/// и стартового баланса полёта), в доковом хабе — кредиты текущей смены через
/// <see cref="AttachDockedShipyardWallet"/>. Так покупка/продажа/ремонт всегда тратят те же деньги,
/// что видит игра, без рассинхронизации панели и полёта.
/// </para>
/// </remarks>
public static partial class GameContext
{
    private const string ShipyardLogCategory = "Shipyard";
    private const string LegacyShipyardFileName = "shipyard-garage.json";

    private static ShipMarketLedger? _shipyard;
    private static GameSession? _shipyardOwner;
    private static ShipyardWallet? _shipyardWallet;
    private static ShipyardWallet? _dockedShipyardWallet;

    /// <summary>
    /// Счёт и гараж верфи текущей сессии: лениво восстанавливается из <c>SaveGame.Shipyard</c>
    /// или legacy-файла и пересоздаётся при смене сессии.
    /// </summary>
    public static ShipMarketLedger Shipyard
    {
        get
        {
            EnsureShipyard();
            return _shipyard!;
        }
    }

    /// <summary>Текущий баланс общего кошелька верфи, кредиты.</summary>
    public static double ShipyardCredits
    {
        get
        {
            EnsureShipyard();
            return _shipyardWallet!.BalanceCredits;
        }
    }

    /// <summary>
    /// Кредиты докового кошелька или <see langword="null"/>, если полёт не подключил его
    /// (предрейсовый хаб, панель вне полёта).
    /// </summary>
    public static double? DockedShipyardCredits => _dockedShipyardWallet?.BalanceCredits;

    /// <summary>
    /// Подключает кошелёк текущей смены для верфи в доковом хабе; <see langword="null"/> возвращает
    /// предрейсовый кошелёк (<see cref="HubCredits"/>).
    /// </summary>
    /// <param name="wallet">Кошелёк полёта или <see langword="null"/>.</param>
    public static void AttachDockedShipyardWallet(ShipyardWallet? wallet) => _dockedShipyardWallet = wallet;

    /// <summary>Снимает блок гаража для записи в <c>SaveGame.Shipyard</c>.</summary>
    public static ShipMarketSaveState CaptureShipyardSave()
    {
        EnsureShipyard();
        return _shipyard!.CaptureSave();
    }

    private static void EnsureShipyard()
    {
        GameSession? owner = Session;
        if (_shipyard is not null && ReferenceEquals(_shipyardOwner, owner))
        {
            return;
        }

        ShipyardWallet wallet = EnsureShipyardWallet();
        ShipMarketLedger ledger;
        if (owner?.InitialShipyard is { } state)
        {
            ledger = ShipyardSaveBridge.Restore(state, wallet);
        }
        else if (owner is { HasProgress: true })
        {
            // Старое сохранение без аддитивного блока: пробуем legacy-файл гаража и один раз
            // переносим его в сессию; следующая запись слота сохранит гараж уже в SaveGame.
            ledger = ShipyardSaveBridge.RestoreLegacy(ReadLegacyShipyardJson(), wallet);
        }
        else
        {
            // Новая игра: чистый гараж, стартовый корабль остаётся кораблём симуляции.
            ledger = new ShipMarketLedger(wallet);
        }

        _shipyard = ledger;
        _shipyardOwner = owner;
    }

    private static ShipyardWallet EnsureShipyardWallet()
        => _shipyardWallet ??= new ShipyardWallet(
            () => _dockedShipyardWallet?.BalanceCredits ?? HubCredits,
            amount => _dockedShipyardWallet is not null
                ? _dockedShipyardWallet.TrySpend(amount)
                : TrySpendHubCredits(amount),
            amount =>
            {
                if (_dockedShipyardWallet is not null)
                {
                    _dockedShipyardWallet.Receive(amount);
                }
                else
                {
                    ReceiveHubCredits(amount);
                }
            });

    private static bool TrySpendHubCredits(double amountCredits)
    {
        if (!double.IsFinite(amountCredits) || amountCredits < 0.0)
        {
            return false;
        }

        if (HubCredits + ShipyardWallet.Epsilon < amountCredits)
        {
            return false;
        }

        HubCredits -= amountCredits;
        if (Math.Abs(HubCredits) < ShipyardWallet.Epsilon)
        {
            HubCredits = 0.0;
        }

        return true;
    }

    private static void ReceiveHubCredits(double amountCredits)
    {
        if (!double.IsFinite(amountCredits) || amountCredits <= 0.0)
        {
            return;
        }

        HubCredits += amountCredits;
    }

    private static string? ReadLegacyShipyardJson()
    {
        try
        {
            EnsureSaveDirectory();
            string path = Path.Combine(SaveDirectory, LegacyShipyardFileName);
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Log.Warning(ShipyardLogCategory, $"Не удалось прочитать legacy-гараж верфи: {ex.Message}");
            return null;
        }
    }
}
