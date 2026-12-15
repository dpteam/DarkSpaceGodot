namespace DarkSpace.Core.Inventory;

/// <summary>Статический стак предметов в слоте контейнера.</summary>
/// <param name="ItemId">Идентификатор предмета из <see cref="ItemDefs"/>.</param>
/// <param name="Count">Количество единиц в стаке (1..<see cref="ItemDef.StackMax"/>).</param>
/// <param name="DurabilityPercent">Износ инструмента/оружия 0..100 (у остальных 100).</param>
/// <param name="Energy">Текущая энергия инструмента 0..<see cref="ItemDef.MaxEnergy"/>.</param>
/// <param name="GiftId">Идентификатор содержимого подарочной коробки в реестре (0 — пустая коробка).</param>
/// <param name="ExtraWeightKg">Дополнительный вес (содержимое подарочной коробки), кг; у обычных предметов 0.</param>
public sealed record ItemStack(
    int ItemId,
    int Count,
    int DurabilityPercent = 100,
    int Energy = 0,
    int GiftId = 0,
    double ExtraWeightKg = 0)
{
    /// <summary>Пуст ли стак (нулевое количество или невалидный id).</summary>
    public bool IsEmpty => Count <= 0 || ItemId < 0;

    /// <summary>Полный вес стака с учётом содержимого подарочной коробки.</summary>
    public double TotalWeightKg
    {
        get
        {
            if (!ItemDefs.TryGet(ItemId, out ItemDef? definition) || definition is null)
            {
                return 0;
            }

            return (Count * definition.WeightKg) + ExtraWeightKg;
        }
    }

    /// <summary>Проверяет, можно ли объединить этот стак с другим без потери свойств.</summary>
    /// <param name="other">Другой стак.</param>
    public bool HasSameStackIdentity(ItemStack other)
        => other is not null
            && ItemId == other.ItemId
            && DurabilityPercent == other.DurabilityPercent
            && Energy == other.Energy
            && GiftId == other.GiftId
            && ExtraWeightKg.Equals(other.ExtraWeightKg);
}
