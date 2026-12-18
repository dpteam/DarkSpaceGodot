using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Rewards.Platform;

/// <summary>
/// Локальная битовая маска полученных достижений для платформенного моста.
/// </summary>
/// <remarks>
/// <para>
/// Маска индексируется <see cref="AchievementPlatformCatalog"/>, а не хешем идентификатора,
/// поэтому не зависит от рантайма. Отдельная от <see cref="AchievementService"/>: сервис —
/// источник истины для геймплея, маска — только зеркало для Xbox/Steam-подобного API.
/// </para>
/// <para>
/// Все операции с индексами и идентификаторами безопасны: неизвестный идентификатор или
/// индекс вне диапазона не бросают исключение, а возвращают <see langword="false"/>.
/// </para>
/// </remarks>
public sealed class EarnedAchievementBits
{
    private readonly bool[] _earned;

    /// <summary>Создаёт пустую маску для каталога (по умолчанию — основной каталог).</summary>
    /// <param name="catalog">Каталог отображения; <see langword="null"/> — <see cref="AchievementPlatformCatalog.Default"/>.</param>
    public EarnedAchievementBits(AchievementPlatformCatalog? catalog = null)
    {
        Catalog = catalog ?? AchievementPlatformCatalog.Default;
        _earned = new bool[Catalog.Count];
    }

    /// <summary>Каталог, которому принадлежит маска.</summary>
    public AchievementPlatformCatalog Catalog { get; }

    /// <summary>Количество достижений в маске.</summary>
    public int Count => _earned.Length;

    /// <summary>Количество отмеченных достижений.</summary>
    public int EarnedCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _earned.Length; i++)
            {
                if (_earned[i])
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Проверяет достижение по индексу; индекс вне маски даёт <see langword="false"/>.</summary>
    /// <param name="index">Индекс в каталоге.</param>
    public bool IsEarned(int index)
        => (uint)index < (uint)_earned.Length && _earned[index];

    /// <summary>Проверяет достижение по идентификатору; неизвестный идентификатор даёт <see langword="false"/>.</summary>
    /// <param name="id">Стабильный идентификатор достижения.</param>
    public bool IsEarned(string? id)
        => Catalog.TryGetIndex(id, out int index) && _earned[index];

    /// <summary>
    /// Отмечает достижение по индексу.
    /// </summary>
    /// <param name="index">Индекс в каталоге.</param>
    /// <returns><see langword="true"/>, если бит изменился с 0 на 1.</returns>
    public bool MarkEarned(int index)
    {
        if ((uint)index >= (uint)_earned.Length || _earned[index])
        {
            return false;
        }

        _earned[index] = true;
        return true;
    }

    /// <summary>
    /// Отмечает достижение по идентификатору.
    /// </summary>
    /// <param name="id">Стабильный идентификатор достижения.</param>
    /// <returns><see langword="true"/>, если бит изменился; неизвестный идентификатор — <see langword="false"/>.</returns>
    public bool MarkEarned(string? id)
        => Catalog.TryGetIndex(id, out int index) && MarkEarned(index);

    /// <summary>
    /// Снимает отметку достижения по индексу.
    /// </summary>
    /// <param name="index">Индекс в каталоге.</param>
    /// <returns><see langword="true"/>, если бит изменился с 1 на 0.</returns>
    public bool Clear(int index)
    {
        if ((uint)index >= (uint)_earned.Length || !_earned[index])
        {
            return false;
        }

        _earned[index] = false;
        return true;
    }

    /// <summary>Сбрасывает все биты.</summary>
    public void Reset() => Array.Clear(_earned, 0, _earned.Length);

    /// <summary>Возвращает копию маски в порядке индексов.</summary>
    public bool[] ToArray() => (bool[])_earned.Clone();

    /// <summary>
    /// Возвращает маску как 64-битное число (бит 0 — первое достижение).
    /// </summary>
    public ulong ToMask()
    {
        ulong mask = 0;
        for (int i = 0; i < _earned.Length; i++)
        {
            if (_earned[i])
            {
                mask |= 1UL << i;
            }
        }

        return mask;
    }

    /// <summary>
    /// Возвращает маску строкой из символов <c>0</c>/<c>1</c> в порядке индексов.
    /// </summary>
    public string ToBitString()
    {
        var chars = new char[_earned.Length];
        for (int i = 0; i < _earned.Length; i++)
        {
            chars[i] = _earned[i] ? '1' : '0';
        }

        return new string(chars);
    }

    /// <summary>Возвращает идентификаторы отмеченных достижений в порядке индексов.</summary>
    public string[] GetEarnedIds()
    {
        var ids = new List<string>(EarnedCount);
        for (int i = 0; i < _earned.Length; i++)
        {
            if (_earned[i])
            {
                ids.Add(Catalog.GetId(i));
            }
        }

        return ids.ToArray();
    }

    /// <summary>
    /// Восстанавливает маску из 64-битного числа; биты выше ёмкости каталога игнорируются.
    /// </summary>
    /// <param name="mask">Биты полученных достижений.</param>
    /// <param name="catalog">Каталог отображения; <see langword="null"/> — основной каталог.</param>
    /// <returns>Новая маска.</returns>
    public static EarnedAchievementBits FromMask(ulong mask, AchievementPlatformCatalog? catalog = null)
    {
        var bits = new EarnedAchievementBits(catalog);
        for (int i = 0; i < bits.Count; i++)
        {
            bits._earned[i] = (mask & (1UL << i)) != 0;
        }

        return bits;
    }

    /// <summary>
    /// Безопасно разбирает строку из символов <c>0</c>/<c>1</c>.
    /// </summary>
    /// <remarks>
    /// Пустая строка или <see langword="null"/> дают пустую маску. Хвост длиннее каталога
    /// отбрасывается (совместимость с более новыми каталогами), а любой другой символ — ошибка.
    /// Исключения не бросаются.
    /// </remarks>
    /// <param name="text">Строка маски.</param>
    /// <param name="catalog">Каталог отображения; <see langword="null"/> — основной каталог.</param>
    /// <param name="bits">Разобранная маска при успехе; иначе <see langword="null"/>.</param>
    /// <param name="error">Текст ошибки при неудаче; иначе <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если строка корректна.</returns>
    public static bool TryParse(
        string? text,
        AchievementPlatformCatalog? catalog,
        out EarnedAchievementBits? bits,
        out string? error)
    {
        bits = null;
        error = null;
        string trimmed = text?.Trim() ?? string.Empty;
        var parsed = new EarnedAchievementBits(catalog);
        int length = Math.Min(trimmed.Length, parsed.Count);
        for (int i = 0; i < length; i++)
        {
            char value = trimmed[i];
            if (value == '1')
            {
                parsed._earned[i] = true;
            }
            else if (value != '0')
            {
                error = $"Недопустимый символ '{value}' в позиции {i}: ожидалось 0 или 1.";
                return false;
            }
        }

        bits = parsed;
        return true;
    }

    /// <summary>
    /// Безопасно разбирает строку маски для основного каталога.
    /// </summary>
    /// <param name="text">Строка маски.</param>
    /// <param name="bits">Разобранная маска при успехе; иначе <see langword="null"/>.</param>
    /// <param name="error">Текст ошибки при неудаче; иначе <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если строка корректна.</returns>
    public static bool TryParse(string? text, out EarnedAchievementBits? bits, out string? error)
        => TryParse(text, null, out bits, out error);
}