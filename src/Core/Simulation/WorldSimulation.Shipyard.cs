namespace DarkSpace.Core.Simulation;

/// <summary>
/// Аддитивная точка транзакций верфи в доке: списание/начисление кредитов текущей смены.
/// </summary>
/// <remarks>
/// <para>
/// Покупка, сборка, ремонт, продажа и обновление витрины в доковом хабе должны тратить те же
/// кредиты, что показывает полётный HUD. Формат <see cref="SimulationSnapshot"/>, digest и
/// golden-сценарий не меняются: метод не добавляет полей снимка и не участвует в replay —
/// это прямой API интегратора для UI-момента «корабль уже пристыкован, симуляция на паузе».
/// </para>
/// <para>
/// Отрицательный баланс не допускается: списание сверх остатка возвращает
/// <see langword="false"/> и не меняет состояние. Положительная дельта начисляет кредиты
/// (продажа корабля). Счётчики смены (<c>EarnedCredits</c> и прочие) не затрагиваются:
/// квота рейса не должна расти от продажи личного корабля.
/// </para>
/// </remarks>
public sealed partial class WorldSimulation
{
    /// <summary>Допуск сравнения денежных сумм, кредиты.</summary>
    private const double ShipyardCreditsEpsilon = 1e-9;

    /// <summary>
    /// Пытается изменить кредиты смены на <paramref name="deltaCredits"/> (верфь в доке).
    /// </summary>
    /// <param name="deltaCredits">
    /// Дельта в кредитах: отрицательная — покупка/ремонт/сбор/сбор витрины, положительная — продажа.
    /// </param>
    /// <returns>
    /// <see langword="true"/>, если изменение применено; <see langword="false"/> — для нечисловой
    /// дельты или списания сверх текущего баланса (состояние не меняется).
    /// </returns>
    public bool TryAdjustShipyardCredits(double deltaCredits)
    {
        if (!double.IsFinite(deltaCredits))
        {
            return false;
        }

        if (System.Math.Abs(deltaCredits) <= ShipyardCreditsEpsilon)
        {
            return true;
        }

        if (deltaCredits < 0.0 && Credits + ShipyardCreditsEpsilon < -deltaCredits)
        {
            return false;
        }

        Credits += deltaCredits;
        if (Credits < 0.0 && System.Math.Abs(Credits) <= ShipyardCreditsEpsilon)
        {
            Credits = 0.0;
        }

        return true;
    }
}
