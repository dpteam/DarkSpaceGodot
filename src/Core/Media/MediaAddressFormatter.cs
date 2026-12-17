using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.CosmicEvents;

namespace DarkSpace.Core.Media;

/// <summary>
/// Форматирование координат события для новостей: все уровни мира, дистанция, направление,
/// дата игрового времени и канонические идентификаторы.
/// </summary>
/// <remarks>
/// <para>
/// Методы используют <see cref="CosmicEventAddress.FormatFull"/> и
/// <see cref="CosmicEventAddress.FormatShort"/>, поэтому уровни «вселенная → скопление →
/// группа → галактика → сектор → система → тело» совпадают с космическими событиями и картой.
/// </para>
/// <para>
/// Все числа форматируются в <see cref="CultureInfo.InvariantCulture"/>. Расстояние
/// переиспользует <see cref="CosmicEventText.FormatDistance"/>, чтобы новости и журнал
/// показывали одинаковые единицы.
/// </para>
/// </remarks>
public static class MediaAddressFormatter
{
    /// <summary>Секунд в игровых сутках.</summary>
    public const long SecondsPerDay = 86_400L;

    /// <summary>Полная строка координат: все уровни, дистанция, направление, дата и id.</summary>
    /// <param name="address">Адрес события.</param>
    /// <param name="observer">Адрес наблюдателя или <see langword="null"/>.</param>
    /// <param name="timeSecond">Игровая секунда события или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="address"/> равен <see langword="null"/>.</exception>
    public static string FormatFull(
        CosmicEventAddress address,
        CosmicEventAddress? observer = null,
        long? timeSecond = null)
    {
        ArgumentNullException.ThrowIfNull(address);
        var parts = new List<string>(6) { address.FormatFull() };
        if (observer != null)
        {
            parts.Add("дистанция " + FormatDistance(observer, address));
            parts.Add("направление " + FormatDirection(observer, address));
        }

        if (timeSecond.HasValue)
        {
            parts.Add("дата " + FormatDate(timeSecond.Value));
        }

        parts.Add("id " + address.CanonicalId);
        return string.Join(" · ", parts);
    }

    /// <summary>Короткая строка координат для HUD и ленты.</summary>
    /// <param name="address">Адрес события.</param>
    /// <param name="observer">Адрес наблюдателя или <see langword="null"/>.</param>
    /// <param name="timeSecond">Игровая секунда события или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="address"/> равен <see langword="null"/>.</exception>
    public static string FormatShort(
        CosmicEventAddress address,
        CosmicEventAddress? observer = null,
        long? timeSecond = null)
    {
        ArgumentNullException.ThrowIfNull(address);
        var parts = new List<string>(4) { address.FormatShort() };
        if (observer != null)
        {
            parts.Add(FormatDistance(observer, address));
            parts.Add(FormatDirection(observer, address));
        }

        if (timeSecond.HasValue)
        {
            parts.Add(FormatDateShort(timeSecond.Value));
        }

        return string.Join(" · ", parts);
    }

    /// <summary>Канонические идентификаторы адреса: расширенный и совместимый с картой.</summary>
    /// <param name="address">Адрес события.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="address"/> равен <see langword="null"/>.</exception>
    public static string FormatCanonical(CosmicEventAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        string system = address.SystemNodeId ?? string.Empty;
        return string.IsNullOrEmpty(system)
            ? address.CanonicalId
            : address.CanonicalId + " · " + system;
    }

    /// <summary>Расстояние между адресами в световых годах или «на месте».</summary>
    /// <param name="from">Наблюдатель.</param>
    /// <param name="to">Цель.</param>
    /// <exception cref="ArgumentNullException">Если адрес равен <see langword="null"/>.</exception>
    public static string FormatDistance(CosmicEventAddress from, CosmicEventAddress to)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        double distance = from.DistanceLyTo(to);
        if (distance < 0.000001)
        {
            return "на месте";
        }

        return CosmicEventText.FormatDistance(distance);
    }

    /// <summary>Направление от наблюдателя к событию по осям координат.</summary>
    /// <param name="from">Наблюдатель.</param>
    /// <param name="to">Цель.</param>
    /// <exception cref="ArgumentNullException">Если адрес равен <see langword="null"/>.</exception>
    public static string FormatDirection(CosmicEventAddress from, CosmicEventAddress to)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        double dx = to.PositionLy.X - from.PositionLy.X;
        double dy = to.PositionLy.Y - from.PositionLy.Y;
        double dz = to.PositionLy.Z - from.PositionLy.Z;
        double ax = Math.Abs(dx);
        double ay = Math.Abs(dy);
        double az = Math.Abs(dz);
        if (ax < 0.000001 && ay < 0.000001 && az < 0.000001)
        {
            return "на месте";
        }

        if (az > ax && az > ay)
        {
            return dz >= 0.0 ? "вверх" : "вниз";
        }

        double degrees = Math.Atan2(dy, dx) * 180.0 / Math.PI;
        int sector = (int)Math.Round(degrees / 45.0, MidpointRounding.AwayFromZero);
        sector %= 8;
        if (sector < 0)
        {
            sector += 8;
        }

        return sector switch
        {
            0 => "к востоку",
            1 => "к северо-востоку",
            2 => "к северу",
            3 => "к северо-западу",
            4 => "к западу",
            5 => "к юго-западу",
            6 => "к югу",
            _ => "к юго-востоку",
        };
    }

    /// <summary>Дата игрового времени: «День 12, 14:05».</summary>
    /// <param name="second">Игровые секунды (отрицательные приводятся к нулю).</param>
    public static string FormatDate(long second)
    {
        long safe = Math.Max(0L, second);
        long day = safe / SecondsPerDay;
        long rest = safe % SecondsPerDay;
        long hours = rest / 3_600L;
        long minutes = rest % 3_600L / 60L;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"День {day}, {hours:00}:{minutes:00}");
    }

    /// <summary>Короткая дата игрового времени: «Д12 14:05».</summary>
    /// <param name="second">Игровые секунды (отрицательные приводятся к нулю).</param>
    public static string FormatDateShort(long second)
    {
        long safe = Math.Max(0L, second);
        long day = safe / SecondsPerDay;
        long rest = safe % SecondsPerDay;
        long hours = rest / 3_600L;
        long minutes = rest % 3_600L / 60L;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Д{day} {hours:00}:{minutes:00}");
    }

    /// <summary>Строка «дата · дистанция · направление» для подзаголовка статьи.</summary>
    /// <param name="address">Адрес события.</param>
    /// <param name="observer">Наблюдатель.</param>
    /// <param name="timeSecond">Игровая секунда.</param>
    /// <exception cref="ArgumentNullException">Если адрес равен <see langword="null"/>.</exception>
    public static string FormatStamp(
        CosmicEventAddress address,
        CosmicEventAddress observer,
        long timeSecond)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(observer);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{FormatDate(timeSecond)} · {FormatDistance(observer, address)} · направление {FormatDirection(observer, address)}");
    }
}