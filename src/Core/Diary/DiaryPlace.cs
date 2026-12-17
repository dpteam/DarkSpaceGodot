using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.CosmicEvents;

namespace DarkSpace.Core.Diary;

/// <summary>
/// Место записи дневника: галактика → сектор → звёздная система → планета → тело.
/// </summary>
/// <remarks>
/// <para>
/// Неизменяемая запись без ссылок на карту и состояние мира. Уровни хранятся индексами;
/// отсутствующий уровень равен −1, поэтому один тип покрывает запись масштаба вселенной и
/// запись на конкретном теле. Иерархия проверяется в конструкторе.
/// </para>
/// <para>
/// Имена необязательны: если имени нет, в текстах используется индекс. Для интеграции с
/// космическими событиями и СМИ есть адаптер <see cref="FromCosmicEventAddress"/>: тело адреса
/// становится планетой дневника, а уровень «тело» остаётся пустым.
/// </para>
/// </remarks>
public sealed class DiaryPlace
{
    /// <summary>Максимальный индекс галактики (как в генераторе: 0–255).</summary>
    public const int MaxGalaxyIndex = 255;

    /// <summary>Максимальный индекс сектора внутри галактики.</summary>
    public const int MaxSectorIndex = 255;

    /// <summary>Максимальный индекс звёздной системы.</summary>
    public const int MaxSystemIndex = 4095;

    /// <summary>Максимальный индекс планеты внутри системы.</summary>
    public const int MaxPlanetIndex = 63;

    /// <summary>Максимальный индекс тела (луны, станции) у планеты.</summary>
    public const int MaxBodyIndex = 63;

    /// <summary>Максимальная длина имени уровня, символы.</summary>
    public const int MaxNameLength = 64;

    /// <summary>Создаёт место с проверкой иерархии уровней.</summary>
    /// <param name="galaxyIndex">Индекс галактики или −1.</param>
    /// <param name="sectorIndex">Индекс сектора или −1.</param>
    /// <param name="systemIndex">Индекс системы или −1.</param>
    /// <param name="planetIndex">Индекс планеты или −1.</param>
    /// <param name="bodyIndex">Индекс тела или −1.</param>
    /// <param name="galaxyName">Имя галактики (необязательно).</param>
    /// <param name="sectorName">Имя сектора (необязательно).</param>
    /// <param name="systemName">Имя системы (необязательно).</param>
    /// <param name="planetName">Имя планеты (необязательно).</param>
    /// <param name="bodyName">Имя тела (необязательно).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона или нарушена иерархия.</exception>
    public DiaryPlace(
        int galaxyIndex,
        int sectorIndex,
        int systemIndex,
        int planetIndex,
        int bodyIndex,
        string? galaxyName = null,
        string? sectorName = null,
        string? systemName = null,
        string? planetName = null,
        string? bodyName = null)
    {
        RequireRange(galaxyIndex, MaxGalaxyIndex, nameof(galaxyIndex));
        RequireRange(sectorIndex, MaxSectorIndex, nameof(sectorIndex));
        RequireRange(systemIndex, MaxSystemIndex, nameof(systemIndex));
        RequireRange(planetIndex, MaxPlanetIndex, nameof(planetIndex));
        RequireRange(bodyIndex, MaxBodyIndex, nameof(bodyIndex));

        RequireParent(galaxyIndex, sectorIndex, nameof(sectorIndex));
        RequireParent(galaxyIndex, systemIndex, nameof(systemIndex));
        RequireParent(systemIndex, planetIndex, nameof(planetIndex));
        RequireParent(planetIndex, bodyIndex, nameof(bodyIndex));

        GalaxyIndex = galaxyIndex;
        SectorIndex = sectorIndex;
        SystemIndex = systemIndex;
        PlanetIndex = planetIndex;
        BodyIndex = bodyIndex;
        GalaxyName = NormalizeName(galaxyName);
        SectorName = NormalizeName(sectorName);
        SystemName = NormalizeName(systemName);
        PlanetName = NormalizeName(planetName);
        BodyName = NormalizeName(bodyName);
    }

    /// <summary>Индекс галактики или −1.</summary>
    public int GalaxyIndex { get; }

    /// <summary>Индекс сектора или −1.</summary>
    public int SectorIndex { get; }

    /// <summary>Индекс звёздной системы или −1.</summary>
    public int SystemIndex { get; }

    /// <summary>Индекс планеты или −1.</summary>
    public int PlanetIndex { get; }

    /// <summary>Индекс тела или −1.</summary>
    public int BodyIndex { get; }

    /// <summary>Имя галактики или пустая строка.</summary>
    public string GalaxyName { get; }

    /// <summary>Имя сектора или пустая строка.</summary>
    public string SectorName { get; }

    /// <summary>Имя системы или пустая строка.</summary>
    public string SystemName { get; }

    /// <summary>Имя планеты или пустая строка.</summary>
    public string PlanetName { get; }

    /// <summary>Имя тела или пустая строка.</summary>
    public string BodyName { get; }

    /// <summary>Полностью пустое место (вселенная без уточнений).</summary>
    public static DiaryPlace Empty => new(-1, -1, -1, -1, -1);

    /// <summary>Есть ли в месте хотя бы один уровень.</summary>
    public bool HasAnyLevel => GalaxyIndex >= 0;

    /// <summary>Есть ли уровень звёздной системы.</summary>
    public bool HasSystem => SystemIndex >= 0;

    /// <summary>Есть ли уровень планеты.</summary>
    public bool HasPlanet => PlanetIndex >= 0;

    /// <summary>Канонический идентификатор места (<c>u/x1/sec2/s3/p4/b5</c>).</summary>
    public string CanonicalId
    {
        get
        {
            string id = "u";
            if (GalaxyIndex >= 0)
            {
                id += "/x" + Index(GalaxyIndex);
            }

            if (SectorIndex >= 0)
            {
                id += "/sec" + Index(SectorIndex);
            }

            if (SystemIndex >= 0)
            {
                id += "/s" + Index(SystemIndex);
            }

            if (PlanetIndex >= 0)
            {
                id += "/p" + Index(PlanetIndex);
            }

            if (BodyIndex >= 0)
            {
                id += "/b" + Index(BodyIndex);
            }

            return id;
        }
    }

    /// <summary>Детерминированный ключ места для отпечатков и фильтров.</summary>
    public ulong Signature => DiarySeeds.PackPlace(GalaxyIndex, SectorIndex, SystemIndex, PlanetIndex, BodyIndex);

    /// <summary>Создаёт место из адреса космического события (тело адреса — планета дневника).</summary>
    /// <param name="address">Адрес космического события.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="address"/> равен <see langword="null"/>.</exception>
    public static DiaryPlace FromCosmicEventAddress(CosmicEventAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return new DiaryPlace(
            address.GalaxyIndex,
            address.SectorIndex,
            address.SystemIndex,
            address.BodyIndex,
            -1,
            systemName: address.SystemName,
            planetName: address.BodyName);
    }

    /// <summary>Полная строка места: все уровни через стрелку.</summary>
    public string FormatFull()
    {
        var parts = new List<string>(6) { "Вселенная" };
        if (GalaxyIndex >= 0)
        {
            parts.Add("галактика " + Label(GalaxyName, GalaxyIndex));
        }

        if (SectorIndex >= 0)
        {
            parts.Add("сектор " + Label(SectorName, SectorIndex));
        }

        if (SystemIndex >= 0)
        {
            parts.Add("система " + Label(SystemName, SystemIndex));
        }

        if (PlanetIndex >= 0)
        {
            parts.Add("планета " + Label(PlanetName, PlanetIndex));
        }

        if (BodyIndex >= 0)
        {
            parts.Add("тело " + Label(BodyName, BodyIndex));
        }

        return string.Join(" → ", parts);
    }

    /// <summary>Короткая строка места для HUD и ленты записей.</summary>
    public string FormatShort()
    {
        var parts = new List<string>(5);
        if (GalaxyIndex >= 0)
        {
            parts.Add("г" + Index(GalaxyIndex));
        }

        if (SectorIndex >= 0)
        {
            parts.Add("с" + Index(SectorIndex));
        }

        if (SystemIndex >= 0)
        {
            parts.Add(Label(SystemName, SystemIndex));
        }

        if (PlanetIndex >= 0)
        {
            parts.Add(Label(PlanetName, PlanetIndex));
        }

        if (BodyIndex >= 0)
        {
            parts.Add(Label(BodyName, BodyIndex));
        }

        return parts.Count == 0 ? "вселенная" : string.Join(" · ", parts);
    }

    /// <summary>Совпадает ли уровень галактики (у обеих сторон он должен быть задан).</summary>
    /// <param name="other">Другое место.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="other"/> равен <see langword="null"/>.</exception>
    public bool IsSameGalaxy(DiaryPlace other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return GalaxyIndex >= 0 && GalaxyIndex == other.GalaxyIndex;
    }

    /// <summary>Та же звёздная система (галактика, сектор и система совпадают).</summary>
    /// <param name="other">Другое место.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="other"/> равен <see langword="null"/>.</exception>
    public bool IsSameSystem(DiaryPlace other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return SystemIndex >= 0
            && GalaxyIndex == other.GalaxyIndex
            && SectorIndex == other.SectorIndex
            && SystemIndex == other.SystemIndex;
    }

    /// <summary>Та же планета (совпадают галактика, сектор, система и планета).</summary>
    /// <param name="other">Другое место.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="other"/> равен <see langword="null"/>.</exception>
    public bool IsSamePlanet(DiaryPlace other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return PlanetIndex >= 0
            && GalaxyIndex == other.GalaxyIndex
            && SectorIndex == other.SectorIndex
            && SystemIndex == other.SystemIndex
            && PlanetIndex == other.PlanetIndex;
    }

    /// <summary>
    /// Разбирает канонический идентификатор места (<c>u/x1/sec2/s3/p4/b5</c>).
    /// </summary>
    /// <param name="id">Идентификатор места.</param>
    /// <param name="place">Разобранное место или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если идентификатор синтаксически корректен.</returns>
    public static bool TryParse(string? id, out DiaryPlace? place)
    {
        place = null;
        if (string.IsNullOrWhiteSpace(id) || id.Length > 128)
        {
            return false;
        }

        string[] tokens = id.Split('/');
        if (tokens.Length == 0 || !string.Equals(tokens[0], "u", StringComparison.Ordinal))
        {
            return false;
        }

        int galaxy = -1;
        int sector = -1;
        int system = -1;
        int planet = -1;
        int body = -1;
        int position = 1;

        if (!TryConsume(tokens, ref position, "x", out galaxy)
            || !TryConsume(tokens, ref position, "sec", out sector)
            || !TryConsume(tokens, ref position, "s", out system)
            || !TryConsume(tokens, ref position, "p", out planet)
            || !TryConsume(tokens, ref position, "b", out body))
        {
            return false;
        }

        if (position != tokens.Length)
        {
            return false;
        }

        try
        {
            place = new DiaryPlace(galaxy, sector, system, planet, body);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            place = null;
            return false;
        }
    }

    /// <inheritdoc />
    public override string ToString() => CanonicalId;

    private static string Label(string name, int index)
        => string.IsNullOrEmpty(name) ? Index(index) : name;

    private static string Index(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static bool TryConsume(string[] tokens, ref int position, string prefix, out int value)
    {
        value = -1;
        if (position >= tokens.Length)
        {
            return true;
        }

        string token = tokens[position];
        if (!token.StartsWith(prefix, StringComparison.Ordinal))
        {
            return true;
        }

        // «s» не должен съедать «sec»: более длинный префикс проверяется первым.
        if (prefix.Length == 1 && token.Length > 1 && token[1] == 'e')
        {
            return true;
        }

        string digits = token.Substring(prefix.Length);
        if (!TryParseIndex(digits, out value))
        {
            return false;
        }

        position++;
        return true;
    }

    private static bool TryParseIndex(string digits, out int value)
    {
        value = -1;
        if (digits.Length == 0 || digits.Length > 6)
        {
            return false;
        }

        if (digits.Length > 1 && digits[0] == '0')
        {
            return false;
        }

        for (int i = 0; i < digits.Length; i++)
        {
            if (digits[i] is < '0' or > '9')
            {
                return false;
            }
        }

        return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= 0;
    }

    private static string NormalizeName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        string trimmed = value.Trim();
        return trimmed.Length <= MaxNameLength ? trimmed : trimmed.Substring(0, MaxNameLength);
    }

    private static void RequireRange(int value, int max, string parameterName)
    {
        if (value < -1 || value > max)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                value,
                $"Индекс должен быть в диапазоне −1..{max}.");
        }
    }

    private static void RequireParent(int parent, int child, string parameterName)
    {
        if (child >= 0 && parent < 0)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                child,
                "Уровень места не может существовать без родительского уровня.");
        }
    }
}