using System;
using System.Globalization;
using DarkSpace.Core.Curiosities;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.UI;

/// <summary>
/// Чистое форматирование подписей, статусов и дистанций диковинок космоса для HUD и карты.
/// </summary>
/// <remarks>
/// Не зависит от движка и текущей культуры: все числа и строки строятся в
/// <see cref="CultureInfo.InvariantCulture"/>. Используется оверлеями полёта и картой системы,
/// а также unit-тестами.
/// </remarks>
public static class CuriosityUiText
{
    /// <summary>Русская подпись редкости диковинки.</summary>
    /// <param name="rarity">Редкость.</param>
    public static string RarityLabel(CuriosityRarity rarity) => rarity switch
    {
        CuriosityRarity.Common => "Обычная",
        CuriosityRarity.Rare => "Редкая",
        CuriosityRarity.Legendary => "Легендарная",
        _ => "Неизвестная",
    };

    /// <summary>Русская подпись уровня опасности диковинки.</summary>
    /// <param name="danger">Уровень опасности.</param>
    public static string DangerLabel(CuriosityDanger danger) => danger switch
    {
        CuriosityDanger.Harmless => "Безвредна",
        CuriosityDanger.Caution => "Осторожно",
        CuriosityDanger.Dangerous => "Опасно",
        CuriosityDanger.Lethal => "Смертельно",
        _ => "Неизвестно",
    };

    /// <summary>Русская подпись категории диковинки.</summary>
    /// <param name="kind">Категория.</param>
    public static string KindLabel(CuriosityKind kind) => kind switch
    {
        CuriosityKind.SpaceObject => "Космический объект",
        CuriosityKind.PlanetAnomaly => "Аномальная планета",
        _ => "Диковинка",
    };

    /// <summary>Русская подпись вида награды за сканирование.</summary>
    /// <param name="kind">Вид награды.</param>
    public static string RewardKindLabel(CuriosityRewardKind kind) => kind switch
    {
        CuriosityRewardKind.ScienceData => "Научные данные",
        CuriosityRewardKind.LoreFragment => "Фрагмент лора",
        CuriosityRewardKind.NavigationHint => "Навигационная подсказка",
        CuriosityRewardKind.Joke => "Курьёз",
        _ => "Находка",
    };

    /// <summary>Короткое русское название типа диковинки по ASCII-идентификатору каталога.</summary>
    /// <param name="typeId">Идентификатор типа (например, <c>quiet_buoy</c>).</param>
    public static string TypeTitle(string typeId) => typeId switch
    {
        "quiet_buoy" => "Тихий буй",
        "architect_probe" => "Зонд Архитектора",
        "space_seam" => "Шов Тёмного Разрыва",
        "singing_comet_ice" => "Поющий кометный лёд",
        "crystal_garden" => "Кристаллический сад",
        "ghost_station" => "Мёртвая станция-призрак",
        "morning_star_blackbox" => "Чёрная коробка «Утренней Звезды»",
        "gravity_mirage" => "Гравитационный мираж",
        "silent_capsule" => "Немая капсула",
        "spiral_meteor_hive" => "Спиральный метеорный улей",
        "spinner_weaver" => "«Пряха»",
        "signal_debris_field" => "Поле обломков с сигналом",
        "void_cache" => "Схрон Синдиката Пустоты",
        "white_dwarf_ring" => "Белый карлик с кольцом",
        "glass_planet" => "Стеклянная планета",
        "gear_planet" => "Планета-шестерня",
        "oil_ocean" => "Нефтяной океан",
        "singing_planet" => "Поющая планета",
        "ring_inscription" => "Надпись на кольцах",
        "starless_ghost" => "Беззвёздный призрак",
        "living_metal" => "Живой металл",
        "storm_eye" => "Глаз бури",
        _ => string.IsNullOrWhiteSpace(typeId) ? "Диковинка" : typeId,
    };

    /// <summary>
    /// Форматирует дистанцию до диковинки: ближе 0,01 а.е. — в километрах, иначе в а.е.
    /// Правила совпадают с <c>FlightScaleBands.FormatDistanceAu</c>, но функция живёт в чистом ядре.
    /// </summary>
    /// <param name="distanceAu">Дистанция, а.е.</param>
    public static string FormatDistanceAu(double distanceAu)
    {
        if (!double.IsFinite(distanceAu) || distanceAu < 0.0)
        {
            return "—";
        }

        if (distanceAu < 0.01)
        {
            double km = distanceAu * ScaleModelV2.AuKm;
            return km < 100.0
                ? km.ToString("0.0", CultureInfo.InvariantCulture) + " км"
                : km.ToString("0", CultureInfo.InvariantCulture) + " км";
        }

        return distanceAu < 10.0
            ? distanceAu.ToString("0.000", CultureInfo.InvariantCulture) + " а.е."
            : distanceAu.ToString("0.00", CultureInfo.InvariantCulture) + " а.е.";
    }

    /// <summary>Подпись маркера в полёте: имя диковинки и дистанция до корабля.</summary>
    /// <param name="name">Имя диковинки.</param>
    /// <param name="distanceAu">Дистанция, а.е.</param>
    public static string FormatMarkerLabel(string name, double distanceAu)
    {
        string distance = FormatDistanceAu(distanceAu);
        return string.IsNullOrWhiteSpace(name) ? distance : name + " · " + distance;
    }

    /// <summary>Подпись режима фильтра карты диковинок.</summary>
    /// <param name="filter">Режим фильтра.</param>
    public static string FormatMapFilterLabel(CuriosityMapFilter filter) => filter switch
    {
        CuriosityMapFilter.All => "все",
        CuriosityMapFilter.SpaceObjects => "объекты",
        CuriosityMapFilter.PlanetAnomalies => "планеты",
        CuriosityMapFilter.Undiscovered => "не открытые",
        _ => "все",
    };

    /// <summary>Подпись статуса открытия для карты: «открыто» или «не открыто».</summary>
    /// <param name="discovered">Открыта ли диковинка.</param>
    public static string FormatStatusLabel(bool discovered) => discovered ? "открыто" : "не открыто";

    /// <summary>Строка типа для панели карты: название типа и категория.</summary>
    /// <param name="instance">Экземпляр диковинки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    public static string FormatTypeLine(CuriosityInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        return TypeTitle(instance.TypeId) + " · " + KindLabel(instance.Kind);
    }

    /// <summary>Строка редкости и опасности для панели карты.</summary>
    /// <param name="instance">Экземпляр диковинки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    public static string FormatRarityLine(CuriosityInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        return RarityLabel(instance.Rarity) + " · " + DangerLabel(instance.Danger);
    }

    /// <summary>
    /// Текст тоста ленты уведомлений после сканирования: «ОТКРЫТО: …» для первой находки
    /// или «ПОВТОРНЫЙ СКАН: …» с числом сканов и тем же лорным текстом награды.
    /// </summary>
    /// <param name="instance">Экземпляр диковинки.</param>
    /// <param name="scan">Результат журнала открытий.</param>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    public static string FormatScanToast(CuriosityInstance instance, CuriosityScanResult scan)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(scan);
        return scan.IsNewDiscovery
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"ОТКРЫТО: {instance.Name} · {RewardKindLabel(scan.RewardKind)}: {scan.RewardText}")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"ПОВТОРНЫЙ СКАН: {instance.Name} (×{scan.ScanCount}) · {scan.RewardText}");
    }

    /// <summary>Короткая строка для строки цели: «ОТКРЫТО: имя» или «УЖЕ ОТКРЫТО: имя (×N)».</summary>
    /// <param name="instance">Экземпляр диковинки.</param>
    /// <param name="scan">Результат журнала открытий.</param>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    public static string FormatScanShortMessage(CuriosityInstance instance, CuriosityScanResult scan)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(scan);
        return scan.IsNewDiscovery
            ? string.Create(CultureInfo.InvariantCulture, $"ОТКРЫТО: {instance.Name}")
            : string.Create(CultureInfo.InvariantCulture, $"УЖЕ ОТКРЫТО: {instance.Name} (×{scan.ScanCount})");
    }
}
