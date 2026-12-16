namespace DarkSpace.Core.ShipMarket;

/// <summary>
/// Мост «сохранение игры ↔ гараж верфи»: восстановление гаража из аддитивного блока
/// <c>SaveGame.Shipyard</c> или legacy-файла поверх общего кошелька игры.
/// </summary>
/// <remarks>
/// <para>
/// Не зависит от движка и файловой системы: JSON legacy-файла читает слой игры и передаёт сюда
/// строкой. Кредиты сохранения гаража не применяются — источник истины по деньгам всегда
/// <see cref="IShipyardWallet"/> (предрейсовый хаб или кредиты текущей смены).
/// </para>
/// <para>
/// Битые и несовместимые блоки не ломают загрузку: возвращается пустой гараж с текущим
/// кошельком, а слой игры помечает гараж как изменённый и перезапишет его следующим сохранением.
/// </para>
/// </remarks>
public static class ShipyardSaveBridge
{
    /// <summary>
    /// Восстанавливает гараж из блока сохранения; при отсутствии/повреждении — пустой гараж.
    /// </summary>
    /// <param name="state">Блок <c>SaveGame.Shipyard</c> или <see langword="null"/>.</param>
    /// <param name="wallet">Кошелёк игры.</param>
    /// <exception cref="System.ArgumentNullException">Если <paramref name="wallet"/> равен <see langword="null"/>.</exception>
    public static ShipMarketLedger Restore(ShipMarketSaveState? state, IShipyardWallet wallet)
    {
        System.ArgumentNullException.ThrowIfNull(wallet);
        if (ShipMarketLedger.TryFromSave(state, wallet, out ShipMarketLedger? ledger) && ledger is not null)
        {
            return ledger;
        }

        return new ShipMarketLedger(wallet);
    }

    /// <summary>
    /// Восстанавливает гараж из JSON legacy-файла (<c>user://saves/shipyard-garage.json</c>);
    /// при отсутствии/повреждении — пустой гараж.
    /// </summary>
    /// <param name="json">Содержимое файла или <see langword="null"/>.</param>
    /// <param name="wallet">Кошелёк игры.</param>
    /// <exception cref="System.ArgumentNullException">Если <paramref name="wallet"/> равен <see langword="null"/>.</exception>
    public static ShipMarketLedger RestoreLegacy(string? json, IShipyardWallet wallet)
    {
        System.ArgumentNullException.ThrowIfNull(wallet);
        if (ShipMarketLedger.TryReadJson(json, wallet, out ShipMarketLedger? ledger) && ledger is not null)
        {
            return ledger;
        }

        return new ShipMarketLedger(wallet);
    }
}
