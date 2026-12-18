using System.Globalization;

namespace DarkSpace.Core.Text;

/// <summary>
/// Кэш строковых представлений небольших чисел: порт <c>ToStringExtensions</c>
/// из XNA-прототипа Dark Space.
/// </summary>
/// <remarks>
/// <para>
/// Строки <c>"0"</c>…<c>"255"</c> и суффиксы стопки <c>" (N)"</c> создаются один раз
/// при инициализации типа в <see cref="CultureInfo.InvariantCulture"/>; попадание
/// возвращает готовую ссылку и не аллоцирует. Это важно для HUD-цифр, которые
/// перерисовываются каждый кадр.
/// </para>
/// <para>
/// Оба массива заполняются только в статическом конструкторе и дальше не меняются,
/// поэтому чтение безопасно из любого потока без блокировок. Форматирование не зависит
/// от текущей культуры, а <see cref="object.GetHashCode"/> не используется — результат
/// одинаков между процессами и машинами.
/// </para>
/// <para>
/// Отличие от прототипа: отрицательное значение в <see cref="ToStackString(int)"/>
/// в XNA-версии индексировало массив и бросало <see cref="IndexOutOfRangeException"/>.
/// Здесь такие числа (и всё больше <see cref="CacheStackTop"/>) форматируются по месту —
/// <c>" (-5)"</c> — и не роняют UI из-за кривого состояния.
/// </para>
/// </remarks>
public static class ToStringExtensions
{
    /// <summary>Наибольшее число, для которого <see cref="ToStringLookup(int)"/> берёт строку из кэша.</summary>
    public const int CacheTop = 255;

    /// <summary>Наибольшее число, для которого <see cref="ToStackString(int)"/> берёт строку из кэша.</summary>
    public const int CacheStackTop = 250;

    /// <summary>Строки <c>"0"</c>…<c>"255"</c>; индекс — само число.</summary>
    private static readonly string[] Cache = CreateNumberCache();

    /// <summary>
    /// Суффиксы стопки <c>" (N)"</c> для 0…250. Индексы 0 и 1 — <see langword="null"/>,
    /// как в прототипе: стопку из одного предмета не показываем.
    /// </summary>
    private static readonly string?[] StackCache = CreateStackCache();

    /// <summary>
    /// Возвращает строку числа в инвариантной культуре: 0…255 — из кэша,
    /// иначе — обычное форматирование.
    /// </summary>
    /// <param name="value">Число для вывода.</param>
    /// <returns>Строка вида <c>"42"</c>; попадание в кэш не аллоцирует.</returns>
    public static string ToStringLookup(this int value)
        => (uint)value <= (uint)CacheTop
            ? Cache[value]
            : value.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Возвращает строку числа в инвариантной культуре: 0…255 — из кэша,
    /// иначе — обычное форматирование.
    /// </summary>
    /// <param name="value">Число для вывода.</param>
    /// <returns>Строка вида <c>"42"</c>; попадание в кэш не аллоцирует.</returns>
    public static string ToStringLookup(this short value)
        => (uint)value <= (uint)CacheTop
            ? Cache[value]
            : value.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Возвращает суффикс стопки <c>" (N)"</c>: 0 и 1 — <see langword="null"/> (стопку не показываем),
    /// 0…<see cref="CacheStackTop"/> — из кэша, остальные — форматирование по месту.
    /// </summary>
    /// <param name="value">Количество предметов в стопке.</param>
    /// <returns>
    /// <see langword="null"/> для 0 и 1, иначе строка вида <c>" (250)"</c>; попадание не аллоцирует.
    /// Отрицательные значения дают <c>" (-5)"</c> вместо исключения.
    /// </returns>
    public static string? ToStackString(this int value)
    {
        if ((uint)value <= (uint)CacheStackTop)
        {
            return StackCache[value];
        }

        return string.Create(CultureInfo.InvariantCulture, $" ({value})");
    }

    /// <summary>
    /// Возвращает суффикс стопки <c>" (N)"</c>: 0 и 1 — <see langword="null"/> (стопку не показываем),
    /// 0…<see cref="CacheStackTop"/> — из кэша, остальные — форматирование по месту.
    /// </summary>
    /// <param name="value">Количество предметов в стопке.</param>
    /// <returns>
    /// <see langword="null"/> для 0 и 1, иначе строка вида <c>" (250)"</c>; попадание не аллоцирует.
    /// Отрицательные значения дают <c>" (-5)"</c> вместо исключения.
    /// </returns>
    public static string? ToStackString(this short value)
    {
        if ((uint)value <= (uint)CacheStackTop)
        {
            return StackCache[value];
        }

        return string.Create(CultureInfo.InvariantCulture, $" ({value})");
    }

    /// <summary>
    /// Заполняет кэш строк чисел 0…<see cref="CacheTop"/> один раз при инициализации типа.
    /// </summary>
    private static string[] CreateNumberCache()
    {
        var cache = new string[CacheTop + 1];
        for (int i = 0; i < cache.Length; i++)
        {
            cache[i] = i.ToString(CultureInfo.InvariantCulture);
        }

        return cache;
    }

    /// <summary>
    /// Заполняет кэш суффиксов стопки 0…<see cref="CacheStackTop"/>; 0 и 1 остаются
    /// <see langword="null"/>, как в прототипе.
    /// </summary>
    private static string?[] CreateStackCache()
    {
        var cache = new string?[CacheStackTop + 1];
        for (int i = 2; i < cache.Length; i++)
        {
            cache[i] = string.Create(CultureInfo.InvariantCulture, $" ({i})");
        }

        return cache;
    }
}