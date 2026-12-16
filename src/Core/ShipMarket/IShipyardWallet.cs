namespace DarkSpace.Core.ShipMarket;

/// <summary>
/// Кошелёк, которым пользуется верфь: покупка, сборка, ремонт, продажа и обновление витрины
/// списывают и начисляют кредиты одного и того же игрового баланса.
/// </summary>
/// <remarks>
/// <para>
/// Ядро <see cref="ShipMarketLedger"/> не знает, откуда берутся кредиты: кошелёк передаёт
/// слой игры (предрейсовый хаб, текущая смена/снимок мира или локальный счёт для legacy-режима).
/// Поэтому <c>DarkSpace.Core</c> остаётся свободным от движка, а логика транзакций — общей.
/// </para>
/// <para>
/// Контракт атомарности: <see cref="TrySpend"/> либо списывает всю сумму и возвращает
/// <see langword="true"/>, либо не меняет баланс и возвращает <see langword="false"/>.
/// <see cref="Receive"/> начисляет только конечную неотрицательную сумму.
/// </para>
/// </remarks>
public interface IShipyardWallet
{
    /// <summary>Текущий баланс, кредиты.</summary>
    double BalanceCredits { get; }

    /// <summary>
    /// Пытается списать сумму; при нехватке кредитов баланс не меняется.
    /// </summary>
    /// <param name="amountCredits">Сумма, кредиты (неотрицательная).</param>
    /// <returns><see langword="true"/>, если списание выполнено.</returns>
    bool TrySpend(double amountCredits);

    /// <summary>Начисляет сумму (продажа корабля, зачёт верфи).</summary>
    /// <param name="amountCredits">Сумма, кредиты (неотрицательная).</param>
    void Receive(double amountCredits);
}
