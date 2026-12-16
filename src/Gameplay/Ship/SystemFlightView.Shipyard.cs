using DarkSpace.Core.ShipMarket;
using DarkSpace.UI.Net;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Кошелёк верфи в полёте (аддитивная часть <see cref="SystemFlightView"/>): доковый хаб тратит
/// кредиты текущей смены через сервер, а не отдельный счёт.
/// </summary>
/// <remarks>
/// <para>
/// В одиночной игре при выходе на борт подключается <see cref="ShipyardWallet"/>: чтение баланса —
/// <c>GameServer.Credits</c>, списание/начисление — <c>TryAdjustShipyardCredits</c>. Симуляция в это
/// время стоит на паузе (доковый хаб), поэтому снимок не пересобирается, а баланс панели и HUD
/// остаются одним и тем же числом. Формат снимка, digest и golden-сценарий не меняются.
/// </para>
/// <para>
/// В сети кошелёк верфи не подключается: мир принадлежит хосту, а гараж/витрина пока локальные
/// (синхронизация — следующая фаза). Панель в сетевом доке остаётся на предрейсовом кошельке,
/// о чём сказано в <c>docs/shipyard-wallet.md</c>.
/// </para>
/// </remarks>
public partial class SystemFlightView
{
    /// <summary>Подключает доковый кошелёк верфи (идемпотентно, только одиночная игра).</summary>
    private void AttachShipyardDockedWallet()
    {
        if (_netMode != NetSessionMode.Off || _server is null)
        {
            GameContext.AttachDockedShipyardWallet(null);
            return;
        }

        if (GameContext.DockedShipyardCredits is not null)
        {
            return;
        }

        GameContext.AttachDockedShipyardWallet(new ShipyardWallet(
            () => _server.Credits,
            amountCredits => _server.TryAdjustShipyardCredits(-amountCredits),
            amountCredits => _server.TryAdjustShipyardCredits(amountCredits)));
    }

    /// <summary>Возвращает верфи предрейсовый кошелёк (выход из полёта/загрузка слота).</summary>
    private void DetachShipyardDockedWallet() => GameContext.AttachDockedShipyardWallet(null);
}
