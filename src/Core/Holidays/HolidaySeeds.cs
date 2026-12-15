using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Holidays;

/// <summary>
/// Детерминированное наследование сидов для праздничного контента.
/// </summary>
/// <remarks>
/// <para>
/// Для <see cref="HolidayIds.None"/> или неизвестного id формула совпадает с legacy-формулой
/// <c>SeedHelper.Combine(worldSeed, baseKind, (ulong)(uint)index)</c>, поэтому базовый контент
/// и golden-потоки не меняются.
/// </para>
/// <para>
/// Для активного праздника к той же формуле добавляются теги <c>"holiday"</c> и канонический id,
/// так что сезонный поток сидов отделён от базового и полностью определяется кортежем
/// <c>(worldSeed, baseKind, index, holidayId)</c>.
/// </para>
/// </remarks>
public static class HolidaySeeds
{
    /// <summary>Тег домена праздничного наследования сидов.</summary>
    public const string HolidaySeedTag = "holiday";

    /// <summary>Тег базового типа для сидов модификаторов праздника.</summary>
    public const string ModifiersSeedTag = "holiday-modifiers";

    /// <summary>
    /// Возвращает legacy-сид генератора без учёта праздника.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="baseKind">Базовый тип генератора/контента (например, <c>"mission"</c>).</param>
    /// <param name="index">Индекс элемента/попытки.</param>
    /// <returns>Детерминированный 64-битный сид.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="baseKind"/> равен <see langword="null"/>.</exception>
    public static ulong LegacySeed(ulong worldSeed, string baseKind, int index)
    {
        ArgumentNullException.ThrowIfNull(baseKind);
        return SeedHelper.Combine(worldSeed, baseKind, (ulong)(uint)index);
    }

    /// <summary>
    /// Выводит сид с учётом праздника; для <see cref="HolidayIds.None"/> и неизвестного id
    /// возвращает точный <see cref="LegacySeed"/>.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="baseKind">Базовый тип генератора/контента.</param>
    /// <param name="index">Индекс элемента/попытки.</param>
    /// <param name="holidayId">Идентификатор праздника или <see langword="null"/>.</param>
    /// <returns>Детерминированный 64-битный сид.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="baseKind"/> равен <see langword="null"/>.</exception>
    public static ulong DeriveSeed(ulong worldSeed, string baseKind, int index, string? holidayId)
    {
        ArgumentNullException.ThrowIfNull(baseKind);
        string normalized = HolidayCalendar.NormalizeOrNone(holidayId);
        ulong indexSeed = (ulong)(uint)index;
        if (string.Equals(normalized, HolidayIds.None, StringComparison.Ordinal))
        {
            return SeedHelper.Combine(worldSeed, baseKind, indexSeed);
        }

        return SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString(baseKind),
            indexSeed,
            SeedHelper.FromString(HolidaySeedTag),
            SeedHelper.FromString(normalized));
    }

    /// <summary>
    /// Создаёт детерминированный PRNG, производный от <see cref="DeriveSeed"/>.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="baseKind">Базовый тип генератора/контента.</param>
    /// <param name="index">Индекс элемента/попытки.</param>
    /// <param name="holidayId">Идентификатор праздника или <see langword="null"/>.</param>
    /// <returns>Новый экземпляр <see cref="DeterministicRandom"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="baseKind"/> равен <see langword="null"/>.</exception>
    public static DeterministicRandom CreateRandom(ulong worldSeed, string baseKind, int index, string? holidayId)
        => new(DeriveSeed(worldSeed, baseKind, index, holidayId));
}
