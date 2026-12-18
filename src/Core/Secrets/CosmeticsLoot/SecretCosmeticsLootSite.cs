using DarkSpace.Core.PlayerEditor;

namespace DarkSpace.Core.Secrets.CosmeticsLoot;

/// <summary>
/// Одно место мира в детерминированной раскладке секретных находок: тип места, редкость, привязка к
/// системе и телу, а также фрагмент предмета (или пустое место для сканера).
/// </summary>
/// <param name="WorldSeed">Мировой сид, от которого посчитано место.</param>
/// <param name="SiteIndex">Глобальный индекс места (0..<see cref="SecretCosmeticsLootCatalog.SiteSpan"/>−1).</param>
/// <param name="SystemIndex">Индекс системы (0..<see cref="SecretCosmeticsLootCatalog.SystemSpan"/>−1).</param>
/// <param name="BodyIndex">Индекс тела в системе (0..<see cref="SecretCosmeticsLootCatalog.BodySpan"/>−1).</param>
/// <param name="Kind">Тип места (руины, затонувший корабль, тайник, планемо/аномалия, секрет поселения).</param>
/// <param name="ItemKey">Ключ предмета-фрагмента либо пустая строка для пустого места.</param>
/// <param name="Rarity">Редкость находки (для пустого места — выпавшая по таблице редкости места).</param>
/// <param name="FragmentIndex">Номер фрагмента предмета (0-based; для пустого места — 0).</param>
/// <param name="FragmentCount">Сколько всего фрагментов у предмета (0 для пустого места).</param>
/// <param name="SiteSeed">Сид места: производный от мирового сида, индекса места и ключа предмета.</param>
public readonly record struct SecretCosmeticsLootSite(
    ulong WorldSeed,
    int SiteIndex,
    int SystemIndex,
    int BodyIndex,
    SecretCosmeticsLootSiteKind Kind,
    string ItemKey,
    SecretCosmeticRarity Rarity,
    int FragmentIndex,
    int FragmentCount,
    ulong SiteSeed)
{
    /// <summary>Есть ли в месте фрагмент секретной находки.</summary>
    public bool HasItem => !string.IsNullOrEmpty(ItemKey);

    /// <summary>Является ли место фрагментом находки (а не пустым местом для сканера).</summary>
    public bool IsFragment => HasItem && FragmentCount > 0;

    /// <summary>Номер фрагмента для интерфейса (1-based; 0 для пустого места).</summary>
    public int FragmentNumber => HasItem ? FragmentIndex + 1 : 0;
}

/// <summary>
/// Результат попытки забрать лут из места мира.
/// </summary>
/// <param name="Kind">Что произошло.</param>
/// <param name="Site">Место, к которому относится событие (для ошибок может быть пустым).</param>
/// <param name="Item">Предмет-находка, если он известен.</param>
/// <param name="FragmentNumber">Номер собранного фрагмента (1-based; 0, если фрагмент не начислялся).</param>
/// <param name="FragmentRequired">Сколько фрагментов нужно предмету.</param>
/// <param name="ShardsAdded">Сколько осколков начислено за дубликат (информационно; начисляет состояние коллекции).</param>
public readonly record struct SecretCosmeticsLootEvent(
    SecretCosmeticsLootDiscoveryKind Kind,
    SecretCosmeticsLootSite Site,
    SecretCosmeticItem? Item,
    int FragmentNumber,
    int FragmentRequired,
    int ShardsAdded)
{
    /// <summary>Создаёт событие-ошибку без привязки к месту.</summary>
    /// <param name="kind">Исход.</param>
    /// <returns>Событие с пустым местом и предметом.</returns>
    public static SecretCosmeticsLootEvent Error(SecretCosmeticsLootDiscoveryKind kind)
        => new(kind, default, null, 0, 0, 0);
}
