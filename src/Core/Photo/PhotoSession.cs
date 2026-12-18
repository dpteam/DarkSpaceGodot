using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.UI;

namespace DarkSpace.Core.Photo;

/// <summary>
/// Где открыт фоторежим. Полёт, станция, поверхность планеты и интерьер корабля — части одного
/// бесшовного мира (AGENT §3.2): камера/скриншот/альбом общие, отличается только точка съёмки
/// и подпись места.
/// </summary>
public enum PhotoSessionContext
{
    /// <summary>Полёт в космосе/атмосфере: свободная камера из кабины или орбита вокруг корабля.</summary>
    Flight = 0,

    /// <summary>Прогулка по станции: обзор из глаз или орбита вокруг колобка.</summary>
    StationHub = 1,

    /// <summary>Прогулка по поверхности планеты у посадочной площадки.</summary>
    Surface = 2,

    /// <summary>Прогулка по интерьеру корабля («Утренняя Звезда»).</summary>
    ShipInterior = 3,
}

/// <summary>
/// Подпись места и базовый FOV для записи кадра. Строки не нормализуются здесь — это делает
/// <see cref="PhotoSessionMetadata"/> через <see cref="PhotoAlbumCatalog"/>.
/// </summary>
/// <param name="SystemName">Название системы (может быть пустым у хаба, где системы не знают).</param>
/// <param name="Landmark">Ориентир: «станция «Ковчег»», «поверхность Марс», «борт ...».</param>
/// <param name="WorldSeed">Сид мира на момент съёмки.</param>
/// <param name="BaseFov">FOV камеры до входа в фоторежим, градусы.</param>
public readonly record struct PhotoSessionScene(string? SystemName, string? Landmark, ulong WorldSeed, float BaseFov);

/// <summary>Именованные константы фотосессии вне полёта (без Godot-типов).</summary>
public static class PhotoSessionCatalog
{
    /// <summary>Дистанция орбиты вокруг колобка по умолчанию, метры.</summary>
    public const float CharacterOrbitDistanceMeters = 2.6f;

    /// <summary>Минимальная дистанция орбиты (камера не входит в модель), метры.</summary>
    public const float CharacterOrbitMinDistanceMeters = 1.2f;

    /// <summary>Максимальная дистанция орбиты, метры.</summary>
    public const float CharacterOrbitMaxDistanceMeters = 6.0f;

    /// <summary>Высота точки фокуса над ногами колобка (примерно глаза/грудь), метры.</summary>
    public const float CharacterFocusHeightMeters = 1.2f;

    /// <summary>Смещение орбиты вверх, радианы: камера по умолчанию чуть выше уровня глаз.</summary>
    public const float OrbitElevationBiasRadians = 0.12f;

    /// <summary>Предел подъёма/спуска орбиты, радианы (±83°).</summary>
    public const float OrbitMaxElevationRadians = 1.45f;

    /// <summary>Проверяет, что значение контекста известно (защита от мусора из UI/сети).</summary>
    /// <param name="context">Контекст фотосессии.</param>
    public static bool IsDefined(PhotoSessionContext context) => Enum.IsDefined(context);

    /// <summary>Название контекста для панели подсказок и логов.</summary>
    /// <param name="context">Контекст фотосессии.</param>
    public static string ContextTitle(PhotoSessionContext context) => context switch
    {
        PhotoSessionContext.Flight => "ПОЛЁТ",
        PhotoSessionContext.StationHub => "СТАНЦИЯ",
        PhotoSessionContext.Surface => "ПОВЕРХНОСТЬ",
        PhotoSessionContext.ShipInterior => "КОРАБЛЬ",
        _ => "ФОТО",
    };

    /// <summary>
    /// Строит подпись места кадра: «СИСТЕМА · ориентир». Ориентир получает контекстный префикс,
    /// чтобы в общем альбоме было видно, где снят кадр; пустые части пропускаются.
    /// </summary>
    /// <param name="context">Контекст фотосессии.</param>
    /// <param name="systemName">Название системы (может быть пустым).</param>
    /// <param name="landmark">Ориентир без префикса: имя станции, планеты или корабля.</param>
    public static string PlaceLabel(PhotoSessionContext context, string? systemName, string? landmark)
    {
        string detail = string.IsNullOrWhiteSpace(landmark) ? string.Empty : landmark.Trim();
        string prefixed = context switch
        {
            PhotoSessionContext.StationHub => detail.Length == 0 ? "станция" : "станция " + detail,
            PhotoSessionContext.Surface => detail.Length == 0 ? "поверхность" : "поверхность " + detail,
            PhotoSessionContext.ShipInterior => detail.Length == 0 ? "борт корабля" : "борт " + detail,
            _ => detail,
        };
        return PhotoAlbumCatalog.FormatPlace(systemName, prefixed);
    }
}

/// <summary>
/// Чистая математика орбиты фото-камеры вокруг субъекта: направление задаётся в осях взгляда
/// (+X вправо, +Y вверх, +Z назад), поэтому при yaw = 0 камера стоит за спиной и смотрит вперёд.
/// </summary>
public static class PhotoSessionOrbit
{
    /// <summary>
    /// Единичное направление «от субъекта к камере» по yaw/pitch. Некорректные углы трактуются
    /// как 0, подъём ограничен <see cref="PhotoSessionCatalog.OrbitMaxElevationRadians"/>.
    /// </summary>
    /// <param name="yawRadians">Поворот вправо (положительный — вправо), радианы.</param>
    /// <param name="pitchRadians">Наклон (положительный — камера выше), радианы.</param>
    public static Vector3D Direction(float yawRadians, float pitchRadians)
    {
        double yaw = float.IsFinite(yawRadians) ? yawRadians : 0.0;
        double pitch = float.IsFinite(pitchRadians) ? pitchRadians : 0.0;
        double elevation = Math.Clamp(
            pitch + PhotoSessionCatalog.OrbitElevationBiasRadians,
            -PhotoSessionCatalog.OrbitMaxElevationRadians,
            PhotoSessionCatalog.OrbitMaxElevationRadians);
        double horizontal = Math.Cos(elevation);
        return new Vector3D(Math.Sin(yaw) * horizontal, Math.Sin(elevation), Math.Cos(yaw) * horizontal);
    }

    /// <summary>Ограничивает дистанцию орбиты; некорректное значение даёт дистанцию по умолчанию.</summary>
    /// <param name="meters">Желаемая дистанция, метры.</param>
    public static float ClampDistance(float meters) => float.IsFinite(meters)
        ? Math.Clamp(meters, PhotoSessionCatalog.CharacterOrbitMinDistanceMeters, PhotoSessionCatalog.CharacterOrbitMaxDistanceMeters)
        : PhotoSessionCatalog.CharacterOrbitDistanceMeters;

    /// <summary>Позиция камеры на орбите вокруг точки фокуса.</summary>
    /// <param name="subject">Точка фокуса в мире (голова/центр колобка).</param>
    /// <param name="yawRadians">Поворот вправо, радианы.</param>
    /// <param name="pitchRadians">Наклон, радианы.</param>
    /// <param name="distanceMeters">Дистанция орбиты, метры (клампится).</param>
    public static Vector3D Position(Vector3D subject, float yawRadians, float pitchRadians, float distanceMeters)
        => subject + (Direction(yawRadians, pitchRadians) * ClampDistance(distanceMeters));
}

/// <summary>
/// Состояние мира для проверки доступности фоторежима. Заполняется тонким адаптером конкретной
/// сцены (полёт/хаб/поверхность/интерьер); сама политика — чистая и тестируемая.
/// </summary>
public sealed record PhotoSessionState
{
    /// <summary>Идёт выход из игры/сцены.</summary>
    public bool Leaving { get; init; }

    /// <summary>Идёт кат-сцена/переход (гиперпрыжок, старт со станции, сводка перехода).</summary>
    public bool Transitioning { get; init; }

    /// <summary>Открыта модальная панель (рынок, карта, ПК, диалог, инвентарь, гид).</summary>
    public bool ModalOpen { get; init; }

    /// <summary>Открыта пауза.</summary>
    public bool Paused { get; init; }

    /// <summary>Открыт «Полётный лист» (сводка смены).</summary>
    public bool SummaryOpen { get; init; }

    /// <summary>Связь с хостом потеряна (сеть).</summary>
    public bool NetDisconnected { get; init; }

    /// <summary>Корабль разрушен.</summary>
    public bool Destroyed { get; init; }

    /// <summary>Открыто колесо эмоций/пингов или его защитный таймер.</summary>
    public bool WheelOpen { get; init; }

    /// <summary>Сцена сама блокирует ввод (панель интерьера, диалог хаба, старт станции).</summary>
    public bool InputBlocked { get; init; }

    /// <summary>Игрок в полёте (контекст <c>Flight</c>).</summary>
    public bool InFlight { get; init; }

    /// <summary>Игрок гуляет по станции (контекст <c>StationRoam</c>, фаза прогулки).</summary>
    public bool InHubRoam { get; init; }

    /// <summary>Игрок гуляет по поверхности планеты (после посадки, вне кокпита).</summary>
    public bool WalkingOnSurface { get; init; }

    /// <summary>Игрок гуляет по интерьеру корабля (контекст <c>ShipInterior</c>).</summary>
    public bool InInterior { get; init; }

    /// <summary>Полёт в фазе снижения/взлёта: 3D-сцена ещё не готова к свободной камере.</summary>
    public bool LandingFlight { get; init; }
}

/// <summary>
/// Политика доступности фоторежима: какие контексты его открывают и что блокирует вход.
/// Чистая, без Godot — тестируется без запуска движка.
/// </summary>
public static class PhotoSessionPolicy
{
    /// <summary>
    /// Можно ли открыть фоторежим в <paramref name="context"/> при состоянии
    /// <paramref name="state"/>. Блокеры общие для всех контекстов, плюс у полёта — запрет
    /// в фазе снижения/взлёта (3D-сцена поверхности ещё не выставлена).
    /// </summary>
    /// <param name="context">Контекст фотосессии.</param>
    /// <param name="state">Состояние мира/ввода.</param>
    public static bool CanOpen(PhotoSessionContext context, PhotoSessionState? state)
    {
        if (state is null || !PhotoSessionCatalog.IsDefined(context))
        {
            return false;
        }

        if (state.Leaving || state.Transitioning || state.ModalOpen || state.Paused || state.SummaryOpen
            || state.NetDisconnected || state.Destroyed || state.WheelOpen || state.InputBlocked)
        {
            return false;
        }

        return context switch
        {
            PhotoSessionContext.Flight => state.InFlight && !state.LandingFlight,
            PhotoSessionContext.StationHub => state.InHubRoam,
            PhotoSessionContext.Surface => state.WalkingOnSurface,
            PhotoSessionContext.ShipInterior => state.InInterior,
            _ => false,
        };
    }
}

/// <summary>
/// Сборка записи альбома для кадра, снятого в любом контексте: место по контексту, время от
/// UI-слоя, сид мира и стиль кадра. Нормализация — общая с полётным альбомом.
/// </summary>
public static class PhotoSessionMetadata
{
    /// <summary>
    /// Создаёт нормализованную запись альбома. Значения стиля берутся из текущего
    /// <see cref="PhotoStyleState"/> (поза/рамка/стикер/логотип/штамп), неизвестные фильтры
    /// подменяются обычным.
    /// </summary>
    /// <param name="context">Контекст фотосессии.</param>
    /// <param name="fileName">Имя сохранённого PNG.</param>
    /// <param name="systemName">Название системы (может быть пустым).</param>
    /// <param name="landmark">Ориентир без префикса (станция/планета/корабль).</param>
    /// <param name="timeLabel">Человекочитаемая метка времени от UI-слоя.</param>
    /// <param name="worldSeed">Сид мира.</param>
    /// <param name="style">Стиль кадра или <see langword="null"/> для значений по умолчанию.</param>
    /// <param name="filter">Экранный фильтр кадра.</param>
    public static PhotoAlbumEntry CreateEntry(
        PhotoSessionContext context,
        string? fileName,
        string? systemName,
        string? landmark,
        string? timeLabel,
        ulong worldSeed,
        PhotoStyleState? style,
        PhotoFilter filter)
    {
        PhotoStyleState frameStyle = style ?? new PhotoStyleState();
        var entry = new PhotoAlbumEntry(
            fileName ?? string.Empty,
            PhotoSessionCatalog.PlaceLabel(context, systemName, landmark),
            timeLabel ?? string.Empty,
            PhotoCaptionCatalog.Default,
            worldSeed,
            frameStyle.Pose,
            filter,
            frameStyle.Frame,
            frameStyle.Sticker,
            frameStyle.Logo,
            frameStyle.ShowPoseStamp);
        return PhotoAlbumCatalog.Normalize(entry);
    }
}

/// <summary>
/// Общий на игровую сессию альбом фоторежима. Кадры, снятые в полёте, на станции, на поверхности
/// и в интерьере, попадают в один список: галерея в любом контексте показывает все снимки.
/// </summary>
/// <remarks>
/// Состояние presentation-слоя (не мира): живёт в памяти процесса до выхода в меню/перезапуска,
/// PNG остаются на диске. Сброс нужен тестам и новой игре.
/// </remarks>
public static class PhotoAlbumSession
{
    private static PhotoGalleryModel _shared = new();

    /// <summary>Общий альбом текущей сессии.</summary>
    public static PhotoGalleryModel Shared => _shared;

    /// <summary>Сбрасывает общий альбом (новая игра, тесты).</summary>
    public static void Reset() => _shared = new PhotoGalleryModel();
}