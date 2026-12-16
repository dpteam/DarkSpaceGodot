using System;
using DarkSpace.Core.Curiosities;
using DarkSpace.Core.PlayerEditor;
using DarkSpace.Core.Utils;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Menus;

namespace DarkSpace.Gameplay.Ship;

/// <summary>Награда за дискавери: найденный секретный предмет и результат выдачи.</summary>
/// <param name="Item">Найденный предмет.</param>
/// <param name="Result">Первый раз найден или дубликат (осколки).</param>
/// <param name="ShardsAdded">Сколько осколков начислено за дубликат.</param>
public readonly record struct SecretDiscoveryReward(
    SecretCosmeticItem Item,
    SecretAcquireResult Result,
    int ShardsAdded);

/// <summary>
/// Выдача секретных находок за дискавери и сканирование в полёте.
/// </summary>
/// <remarks>
/// <para>
/// Место находки детерминировано: <see cref="SecretCosmeticsCatalog.ItemAt"/> от мирового сида,
/// индекса системы и индекса тела-хозяина диковинки. Космические диковинки без тела-хозяина
/// получают псевдо-тело от своего детерминированного id — так у аномалий тоже есть шанс отдать
/// находку, но раскладка остаётся стабильной для одного и того же мира.
/// </para>
/// <para>
/// Профиль пилота живёт в локальном <c>player_profile.json</c> (аддитивный блок
/// <c>secretCosmetics</c>): снимок симуляции, golden и сеть не затрагиваются. Повторная находка
/// превращается в осколки, а не в второй экземпляр.
/// </para>
/// </remarks>
public static class SecretCosmeticsRuntime
{
    private const string LogCategory = "SecretCosmetics";

    /// <summary>
    /// Возвращает предмет, который можно найти на месте диковинки, без выдачи (для подсказок и тестов).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="instance">Диковинка, у которой сработал скан.</param>
    /// <returns>Предмет или <see langword="null"/>, если здесь ничего нет.</returns>
    public static SecretCosmeticItem? FindAt(ulong worldSeed, CuriosityInstance? instance)
    {
        if (instance is null)
        {
            return null;
        }

        int bodyIndex = instance.HostBodyIndex >= 0
            ? instance.HostBodyIndex
            : (int)(instance.Id % (ulong)SecretCosmeticsCatalog.BodySpan);
        return SecretCosmeticsCatalog.ItemAt(worldSeed, instance.SystemIndex, bodyIndex);
    }

    /// <summary>
    /// Пытается выдать находку за открытую диковинку. Неизвестный/пустой ключ или отсутствие места
    /// возвращают <see langword="null"/>; профиль при этом не меняется.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="instance">Диковинка, у которой сработал скан.</param>
    /// <returns>Награда либо <see langword="null"/>.</returns>
    public static SecretDiscoveryReward? TryAwardFromDiscovery(ulong worldSeed, CuriosityInstance? instance)
    {
        SecretCosmeticItem? item = FindAt(worldSeed, instance);
        if (item is null)
        {
            return null;
        }

        SecretAcquireResult result = PlayerProfileStore.AcquireSecret(item.Key);
        if (result == SecretAcquireResult.Unknown)
        {
            return null;
        }

        int shards = result == SecretAcquireResult.Duplicate ? item.ShardValue : 0;
        Log.Info(
            LogCategory,
            result == SecretAcquireResult.Acquired
                ? $"Секретная находка: «{item.Title}» ({item.Key})."
                : $"Повторная находка «{item.Title}»: +{shards} осколков.");
        return new SecretDiscoveryReward(item, result, shards);
    }

    /// <summary>Форматирует текст тоста для найденного секретного предмета.</summary>
    /// <param name="reward">Результат выдачи.</param>
    /// <returns>Короткая строка для HUD-тоста.</returns>
    public static string FormatToast(SecretDiscoveryReward reward)
    {
        if (reward.Result == SecretAcquireResult.Duplicate)
        {
            return $"ПОВТОР НАХОДКИ: {reward.Item.Title} · +{reward.ShardsAdded} осколков";
        }

        return $"НАХОДКА: {reward.Item.Title} · надень в редакторе пилота";
    }

    /// <summary>
    /// Возвращает слот находки для сообщений интерфейса (например, «шлем»/«визор»).
    /// </summary>
    /// <param name="item">Найденный предмет.</param>
    /// <returns>Русское название слота.</returns>
    public static string SlotTitle(SecretCosmeticItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return SecretCosmeticsCatalog.SlotTitle(item.Slot);
    }
}