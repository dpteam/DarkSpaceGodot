using System;

namespace DarkSpace.Core.Pets;

/// <summary>
/// Кошелёк, которым пользуется станционный питомник: покупка питомца списывает кредиты
/// того же игрового баланса, что видит хаб/полёт.
/// </summary>
/// <remarks>
/// <para>
/// Ядро магазина (<see cref="PetShop"/>) не знает, откуда берутся кредиты: кошелёк передаёт
/// слой игры (предрейсовый хаб, смена/снимок мира, локальный счёт для тестов). Благодаря этому
/// <c>DarkSpace.Core</c> остаётся свободным от движка, а транзакции проверяются unit-тестами.
/// </para>
/// <para>
/// Контракт атомарности: <see cref="TrySpend"/> либо списывает всю сумму и возвращает
/// <see langword="true"/>, либо не меняет баланс и возвращает <see langword="false"/>.
/// </para>
/// </remarks>
public interface IPetCreditsWallet
{
    /// <summary>Допуск сравнения денежных сумм, кредиты.</summary>
    const double Epsilon = 1e-9;

    /// <summary>Текущий баланс, кредиты.</summary>
    double BalanceCredits { get; }

    /// <summary>
    /// Пытается списать сумму; при нехватке кредитов баланс не меняется.
    /// </summary>
    /// <param name="amountCredits">Сумма, кредиты (неотрицательная).</param>
    /// <returns><see langword="true"/>, если списание выполнено.</returns>
    bool TrySpend(double amountCredits);
}

/// <summary>
/// Адаптер кошелька питомника над делегатами игры: чтение баланса и списание передаются
/// наружу, поэтому ядро магазина не зависит от сессии и движка.
/// </summary>
public sealed class DelegatePetCreditsWallet : IPetCreditsWallet
{
    private readonly Func<double> _balance;
    private readonly Func<double, bool> _spend;

    /// <summary>Создаёт адаптер кошелька.</summary>
    /// <param name="balance">Чтение текущего баланса, кредиты.</param>
    /// <param name="spend">Атомарное списание; возвращает <see langword="false"/> при нехватке.</param>
    /// <exception cref="ArgumentNullException">Любой из делегатов равен <see langword="null"/>.</exception>
    public DelegatePetCreditsWallet(Func<double> balance, Func<double, bool> spend)
    {
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentNullException.ThrowIfNull(spend);
        _balance = balance;
        _spend = spend;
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

        if (amountCredits <= IPetCreditsWallet.Epsilon)
        {
            return true;
        }

        if (BalanceCredits + IPetCreditsWallet.Epsilon < amountCredits)
        {
            return false;
        }

        return _spend(amountCredits);
    }

    private static bool IsValidAmount(double value) => double.IsFinite(value) && value >= 0.0;

    private static double Normalize(double value)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            return 0.0;
        }

        return Math.Abs(value) < IPetCreditsWallet.Epsilon ? 0.0 : value;
    }
}

/// <summary>
/// Локальный автономный кошелёк питомника: используется в тестах и при отдельном запуске
/// панели магазина, когда игра не передала общий баланс.
/// </summary>
public sealed class LocalPetCreditsWallet : IPetCreditsWallet
{
    /// <summary>Создаёт кошелёк с указанным балансом.</summary>
    /// <param name="credits">Начальный баланс, кредиты (отрицательный/нечисловой приводится к 0).</param>
    public LocalPetCreditsWallet(double credits = 0.0)
    {
        BalanceCredits = double.IsFinite(credits) && credits > 0.0 ? credits : 0.0;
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

        if (amountCredits <= IPetCreditsWallet.Epsilon)
        {
            return true;
        }

        if (BalanceCredits + IPetCreditsWallet.Epsilon < amountCredits)
        {
            return false;
        }

        BalanceCredits = Math.Abs(BalanceCredits - amountCredits) < IPetCreditsWallet.Epsilon
            ? 0.0
            : BalanceCredits - amountCredits;
        return true;
    }
}