using System;
using System.Globalization;

namespace DarkSpace.Core.ShipMarket;

/// <summary>
/// Адаптер кошелька верфи над делегатами игры: чтение баланса, списание и начисление
/// передаются наружу, поэтому ядро витрины не зависит от сессии, снимка мира или движка.
/// </summary>
/// <remarks>
/// <para>
/// Используется слоем игры: предрейсовый хаб подключает кошелёк <c>GameContext.HubCredits</c>,
/// доковый хаб — кредиты текущей смены в <c>GameServer</c>. Все три делегата обязательны;
/// их можно менять по режиму, создав отдельный экземпляр адаптера.
/// </para>
/// <para>
/// Проверка достаточности выполняется самим адаптером до вызова <c>spend</c>, а делегат
/// списания обязан быть атомарным: при отказе баланс не меняется.
/// </para>
/// </remarks>
public sealed class ShipyardWallet : IShipyardWallet
{
    /// <summary>Допуск сравнения денежных сумм, кредиты.</summary>
    public const double Epsilon = 1e-9;

    private readonly Func<double> _balance;
    private readonly Func<double, bool> _spend;
    private readonly Action<double> _receive;

    /// <summary>Создаёт адаптер кошелька.</summary>
    /// <param name="balance">Чтение текущего баланса, кредиты.</param>
    /// <param name="spend">Атомарное списание; возвращает <see langword="false"/> при нехватке.</param>
    /// <param name="receive">Начисление кредитов.</param>
    /// <exception cref="ArgumentNullException">Любой из делегатов равен <see langword="null"/>.</exception>
    public ShipyardWallet(Func<double> balance, Func<double, bool> spend, Action<double> receive)
    {
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentNullException.ThrowIfNull(spend);
        ArgumentNullException.ThrowIfNull(receive);
        _balance = balance;
        _spend = spend;
        _receive = receive;
    }

    /// <inheritdoc />
    public double BalanceCredits => Normalize(_balance());

    /// <inheritdoc />
    public bool TrySpend(double amountCredits)
    {
        if (!IsValidAmount(amountCredits))
        {
            return false;
        }

        if (amountCredits <= Epsilon)
        {
            return true;
        }

        if (BalanceCredits + Epsilon < amountCredits)
        {
            return false;
        }

        return _spend(amountCredits);
    }

    /// <inheritdoc />
    public void Receive(double amountCredits)
    {
        if (!IsValidAmount(amountCredits) || amountCredits <= Epsilon)
        {
            return;
        }

        _receive(amountCredits);
    }

    private static bool IsValidAmount(double value) => double.IsFinite(value) && value >= 0.0;

    private static double Normalize(double value)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            return 0.0;
        }

        return Math.Abs(value) < Epsilon ? 0.0 : value;
    }

    /// <inheritdoc />
    public override string ToString()
        => BalanceCredits.ToString("0", CultureInfo.InvariantCulture) + " кр.";
}

/// <summary>
/// Локальный автономный кошелёк верфи: используется, когда игра не передала общий баланс
/// (legacy-файл гаража, unit-тесты, отдельный запуск панели).
/// </summary>
/// <remarks>
/// Суммы нормализуются так же, как в <see cref="ShipMarketLedger"/>: отрицательные,
/// нечисловые и бесконечно малые значения обнуляются, баланс не уходит ниже нуля.
/// </remarks>
public sealed class LocalShipyardWallet : IShipyardWallet
{
    /// <summary>Создаёт кошелёк с указанным балансом.</summary>
    /// <param name="credits">Начальный баланс, кредиты.</param>
    public LocalShipyardWallet(double credits = ShipMarketLedger.StartingCredits)
    {
        BalanceCredits = ShipMarketLedger.NormalizeCredits(credits);
    }

    /// <inheritdoc />
    public double BalanceCredits { get; private set; }

    /// <inheritdoc />
    public bool TrySpend(double amountCredits)
    {
        if (!double.IsFinite(amountCredits) || amountCredits < 0.0)
        {
            return false;
        }

        if (amountCredits <= ShipyardWallet.Epsilon)
        {
            return true;
        }

        if (BalanceCredits + ShipyardWallet.Epsilon < amountCredits)
        {
            return false;
        }

        BalanceCredits = ShipMarketLedger.NormalizeCredits(BalanceCredits - amountCredits);
        return true;
    }

    /// <inheritdoc />
    public void Receive(double amountCredits)
    {
        if (!double.IsFinite(amountCredits) || amountCredits <= ShipyardWallet.Epsilon)
        {
            return;
        }

        BalanceCredits = ShipMarketLedger.NormalizeCredits(BalanceCredits + amountCredits);
    }
}
