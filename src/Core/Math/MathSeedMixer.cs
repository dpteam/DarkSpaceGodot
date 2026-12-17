using DarkSpace.Core.Utils;

namespace DarkSpace.Core.MathCore;

/// <summary>
/// Детерминированное смешивание мирового сида, локального сида и константы в 64-битный сид.
/// </summary>
/// <remarks>
/// <para>
/// Используется финализатор SplitMix64 из <see cref="SeedHelper"/>; арифметика — только целочисленная,
/// поэтому результат побитово одинаков на всех платформах и рантаймах .NET 8. Доменная соль
/// <see cref="DomainSalt"/> отделяет математическое ядро от других подсистем.
/// </para>
/// <para>
/// Строковые идентификаторы хешируются FNV-1a (<see cref="SeedHelper.FromString"/>), тоже
/// детерминированно. Для одного и того же набора аргументов результат всегда один и тот же.
/// </para>
/// </remarks>
public static class MathSeedMixer
{
    /// <summary>Доменная соль математического ядра (ASCII «MATH_COR» в big-endian).</summary>
    public const ulong DomainSalt = 0x4D41_5448_5F43_4F52UL;

    /// <summary>Смешивает мировой сид, локальный сид и числовой идентификатор константы.</summary>
    /// <param name="worldSeed">Сид мира.</param>
    /// <param name="seed">Локальный сид подсистемы (например, индекс планеты).</param>
    /// <param name="constantId">Числовой код константы или произвольная соль.</param>
    /// <returns>Детерминированный 64-битный сид.</returns>
    public static ulong Mix(ulong worldSeed, ulong seed, ulong constantId)
        => SeedHelper.Combine(worldSeed, seed, constantId, DomainSalt);

    /// <summary>Смешивает мировой сид, локальный сид и строковый идентификатор константы.</summary>
    /// <param name="worldSeed">Сид мира.</param>
    /// <param name="seed">Локальный сид подсистемы.</param>
    /// <param name="constantId">Строковый идентификатор (например, «phi»).</param>
    /// <returns>Детерминированный 64-битный сид.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="constantId"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если <paramref name="constantId"/> пуст или состоит из пробелов.</exception>
    public static ulong Mix(ulong worldSeed, ulong seed, string constantId)
    {
        ArgumentNullException.ThrowIfNull(constantId);
        if (string.IsNullOrWhiteSpace(constantId))
        {
            throw new ArgumentException("Идентификатор константы не должен быть пустым.", nameof(constantId));
        }

        return SeedHelper.Combine(worldSeed, seed, SeedHelper.FromString(constantId.Trim()), DomainSalt);
    }

    /// <summary>Смешивает сиды с константой из каталога.</summary>
    /// <param name="worldSeed">Сид мира.</param>
    /// <param name="seed">Локальный сид подсистемы.</param>
    /// <param name="constant">Описание константы.</param>
    /// <returns>Детерминированный 64-битный сид.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="constant"/> равен <see langword="null"/>.</exception>
    public static ulong Mix(ulong worldSeed, ulong seed, MathConstantDefinition constant)
    {
        ArgumentNullException.ThrowIfNull(constant);
        return Mix(worldSeed, seed, constant.Id);
    }

    /// <summary>Создаёт детерминированный генератор, производный от аргументов миксера.</summary>
    /// <param name="worldSeed">Сид мира.</param>
    /// <param name="seed">Локальный сид подсистемы.</param>
    /// <param name="constantId">Строковый идентификатор константы.</param>
    /// <returns>Новый <see cref="DeterministicRandom"/> с производным сидом.</returns>
    public static DeterministicRandom CreateRandom(ulong worldSeed, ulong seed, string constantId)
        => new(Mix(worldSeed, seed, constantId));

    /// <summary>Создаёт производный сид от родительского и строкового тега подсистемы.</summary>
    /// <param name="rootSeed">Корневой сид.</param>
    /// <param name="tag">Тег подсистемы (например, «puzzle.deck»).</param>
    /// <returns>Детерминированный 64-битный сид.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="tag"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если <paramref name="tag"/> пуст.</exception>
    public static ulong Derive(ulong rootSeed, string tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        if (string.IsNullOrWhiteSpace(tag))
        {
            throw new ArgumentException("Тег не должен быть пустым.", nameof(tag));
        }

        return SeedHelper.Combine(rootSeed, SeedHelper.FromString(tag.Trim()), DomainSalt);
    }
}