using System;
using System.Globalization;

namespace DarkSpace.Core.Wonders;

/// <summary>
/// Данные награды за маленькое чудо: вид, стабильный идентификатор токена и подпись.
/// </summary>
/// <remarks>
/// Награда ничего не создаёт и не загружает: это коллекционная отметка, косметика или
/// текстовый токен. Хост сам решает, как показать её в инвентаре или коллекции. Все поля
/// проверяются в конструкторе, поэтому экземпляр всегда валиден.
/// </remarks>
public sealed class SmallWonderReward
{
    /// <summary>Максимальная длина идентификатора награды.</summary>
    public const int MaxIdLength = 40;

    /// <summary>Максимальная длина подписи награды.</summary>
    public const int MaxTitleLength = 60;

    /// <summary>Минимальная длина идентификатора награды.</summary>
    public const int MinIdLength = 3;

    /// <summary>Создаёт проверенные данные награды.</summary>
    /// <param name="kind">Вид награды.</param>
    /// <param name="id">Стабильный идентификатор токена (латиница в нижнем регистре, цифры, подчёркивание).</param>
    /// <param name="title">Короткая подпись для журнала и тоста.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если вид награды неизвестен или длины полей вне границ.</exception>
    /// <exception cref="ArgumentException">Если идентификатор или подпись пусты либо содержат недопустимые символы.</exception>
    public SmallWonderReward(SmallWonderRewardKind kind, string id, string title)
    {
        if (!Enum.IsDefined(typeof(SmallWonderRewardKind), kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный вид награды маленького чуда.");
        }

        if (string.IsNullOrEmpty(id) || id.Length < MinIdLength || id.Length > MaxIdLength)
        {
            throw new ArgumentException(
                string.Create(CultureInfo.InvariantCulture, $"Идентификатор награды должен быть длиной {MinIdLength}–{MaxIdLength}."),
                nameof(id));
        }

        for (int i = 0; i < id.Length; i++)
        {
            char c = id[i];
            bool allowed = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_';
            if (!allowed)
            {
                throw new ArgumentException("Идентификатор награды допускает только a–z, 0–9 и «_».", nameof(id));
            }
        }

        if (string.IsNullOrWhiteSpace(title) || title.Length > MaxTitleLength)
        {
            throw new ArgumentException(
                string.Create(CultureInfo.InvariantCulture, $"Подпись награды должна быть непустой и не длиннее {MaxTitleLength} символов."),
                nameof(title));
        }

        Kind = kind;
        Id = id;
        Title = title.Trim();
    }

    /// <summary>Вид награды.</summary>
    public SmallWonderRewardKind Kind { get; }

    /// <summary>Стабильный идентификатор токена награды.</summary>
    public string Id { get; }

    /// <summary>Короткая подпись награды.</summary>
    public string Title { get; }

    /// <summary>Является ли награда «редкой» для показа в журнале (коллекционные и косметические).</summary>
    public bool IsCollectible => Kind is SmallWonderRewardKind.CollectorCard
        or SmallWonderRewardKind.Cosmetic
        or SmallWonderRewardKind.ItemToken
        or SmallWonderRewardKind.LoreFragment
        or SmallWonderRewardKind.NavigationHint;

    /// <summary>Возвращает читаемую подпись награды для журнала.</summary>
    public override string ToString() => Title;
}
