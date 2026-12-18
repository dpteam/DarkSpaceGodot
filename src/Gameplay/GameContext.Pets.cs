using DarkSpace.Core.Pets;

namespace DarkSpace.Gameplay;

/// <summary>
/// Кошелёк станционного питомника в рамках игровой сессии (аддитивная часть <see cref="GameContext"/>).
/// </summary>
/// <remarks>
/// <para>
/// Питомцев покупают за те же кредиты, что видит игра: в предрейсовом хабе — <see cref="HubCredits"/>,
/// в доковом хабе — кредиты текущей смены (<c>AttachDockedShipyardWallet</c>), как у верфи и буфета.
/// Так панель питомника, верфь и полёт не рассинхронизируются по деньгам.
/// </para>
/// <para>
/// Ядро магазина (<see cref="PetShop"/>) получает только <see cref="IPetCreditsWallet"/>,
/// поэтому остаётся свободным от движка и сессии.
/// </para>
/// </remarks>
public static partial class GameContext
{
    private static IPetCreditsWallet? _petShopWallet;

    /// <summary>
    /// Кошелёк питомника текущей сессии: предрейсовый хаб или доковый кошелёк смены.
    /// </summary>
    public static IPetCreditsWallet PetShopWallet => _petShopWallet ??= new DelegatePetCreditsWallet(
        () => _dockedShipyardWallet?.BalanceCredits ?? HubCredits,
        amount => _dockedShipyardWallet is not null
            ? _dockedShipyardWallet.TrySpend(amount)
            : TrySpendHubCredits(amount));

    /// <summary>Кредиты, доступные питомнику сейчас (для подписи баланса в панели).</summary>
    public static double PetShopCredits => PetShopWallet.BalanceCredits;
}