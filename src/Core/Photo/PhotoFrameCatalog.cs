using System;
using DarkSpace.Core.Versioning;

namespace DarkSpace.Core.Photo;

/// <summary>Рамка кадра фоторежима (рисуется процедурно, без внешних ассетов).</summary>
public enum PhotoFrameStyle
{
    /// <summary>Без рамки — чистый кадр.</summary>
    None = 0,

    /// <summary>Тонкая двойная рамка «классический снимок».</summary>
    Classic = 1,

    /// <summary>Голографические уголки и холодное свечение.</summary>
    Holo = 2,

    /// <summary>Толстая пиксельная рамка в духе PS1.</summary>
    Ps1 = 3,

    /// <summary>Рамка архивного снимка с плашкой.</summary>
    Archive = 4,

    /// <summary>Открытка: широкая паспарту и полоса подписи.</summary>
    Postcard = 5,
}

/// <summary>Стикер в углу кадра фоторежима.</summary>
public enum PhotoStickerKind
{
    /// <summary>Без стикера.</summary>
    None = 0,

    /// <summary>Звезда.</summary>
    Star = 1,

    /// <summary>Планета с кольцом.</summary>
    Planet = 2,

    /// <summary>Ракета.</summary>
    Rocket = 3,

    /// <summary>Колобок.</summary>
    Kolobok = 4,

    /// <summary>Сердце.</summary>
    Heart = 5,
}

/// <summary>Логотип на кадре фоторежима.</summary>
public enum PhotoLogoMode
{
    /// <summary>Без логотипа.</summary>
    None = 0,

    /// <summary>Только словесный знак.</summary>
    Wordmark = 1,

    /// <summary>Словесный знак и версия игры.</summary>
    WordmarkVersion = 2,
}

/// <summary>Описание рамки кадра: стабильный id, подписи, цвет и геометрия отрисовки.</summary>
/// <param name="Index">Позиция в каталоге.</param>
/// <param name="Id">Стабильный строковый id.</param>
/// <param name="Title">Название для панели.</param>
/// <param name="Rgb">Основной цвет рамки в формате 0xRRGGBB.</param>
/// <param name="Inset">Отступ рамки от края кадра, пиксели 640×480.</param>
/// <param name="Thickness">Толщина линии, пиксели.</param>
/// <param name="CornerAccents">Рисовать ли уголки-акценты.</param>
/// <param name="LabelStrip">Рисовать ли полосу подписи снизу.</param>
public sealed record PhotoFrameDefinition(
    int Index,
    string Id,
    string Title,
    uint Rgb,
    float Inset,
    float Thickness,
    bool CornerAccents,
    bool LabelStrip);

/// <summary>Описание стикера: стабильный id, название и цвет.</summary>
/// <param name="Index">Позиция в каталоге.</param>
/// <param name="Id">Стабильный строковый id.</param>
/// <param name="Title">Название для панели.</param>
/// <param name="Rgb">Цвет стикера в формате 0xRRGGBB.</param>
public sealed record PhotoStickerDefinition(
    int Index,
    string Id,
    string Title,
    uint Rgb);

/// <summary>Детерминированные каталоги рамок, стикеров и логотипа фоторежима.</summary>
public static class PhotoFrameCatalog
{
    /// <summary>Рамка по умолчанию.</summary>
    public const PhotoFrameStyle DefaultFrame = PhotoFrameStyle.Classic;

    /// <summary>Стикер по умолчанию.</summary>
    public const PhotoStickerKind DefaultSticker = PhotoStickerKind.None;

    /// <summary>Режим логотипа по умолчанию.</summary>
    public const PhotoLogoMode DefaultLogo = PhotoLogoMode.WordmarkVersion;

    /// <summary>Все рамки каталога.</summary>
    public static readonly PhotoFrameDefinition[] Frames =
    {
        new(0, "none", "Без рамки", 0x000000, 0f, 0f, false, false),
        new(1, "classic", "Классика", 0xE6EEF5, 10f, 1.5f, false, false),
        new(2, "holo", "Голограмма", 0x46E0FF, 12f, 1.5f, true, false),
        new(3, "ps1", "PS1", 0x9BE86A, 6f, 4f, true, false),
        new(4, "archive", "Архив", 0xC8A45A, 14f, 1.5f, false, true),
        new(5, "postcard", "Открытка", 0xF2E6C8, 18f, 2f, false, true),
    };

    /// <summary>Все стикеры каталога.</summary>
    public static readonly PhotoStickerDefinition[] Stickers =
    {
        new(0, "none", "Без стикера", 0x000000),
        new(1, "star", "Звезда", 0xFFE07A),
        new(2, "planet", "Планета", 0x8CC8FF),
        new(3, "rocket", "Ракета", 0xFF9A6E),
        new(4, "kolobok", "Колобок", 0xFFC83C),
        new(5, "heart", "Сердце", 0xFF6E8A),
    };

    /// <summary>Число рамок в каталоге.</summary>
    public static int FrameCount => Frames.Length;

    /// <summary>Число стикеров в каталоге.</summary>
    public static int StickerCount => Stickers.Length;

    /// <summary>Число режимов логотипа.</summary>
    public static int LogoCount => Enum.GetValues<PhotoLogoMode>().Length;

    /// <summary>Возвращает описание рамки или <see langword="null"/> для неизвестного значения.</summary>
    /// <param name="frame">Рамка.</param>
    public static PhotoFrameDefinition? FindFrame(PhotoFrameStyle frame)
        => Enum.IsDefined(frame) && (int)frame < Frames.Length ? Frames[(int)frame] : null;

    /// <summary>Возвращает описание стикера или <see langword="null"/> для неизвестного значения.</summary>
    /// <param name="sticker">Стикер.</param>
    public static PhotoStickerDefinition? FindSticker(PhotoStickerKind sticker)
        => Enum.IsDefined(sticker) && (int)sticker < Stickers.Length ? Stickers[(int)sticker] : null;

    /// <summary>Ищет рамку по стабильному id без учёта регистра.</summary>
    /// <param name="id">Строковый id рамки.</param>
    public static PhotoFrameDefinition? FindFrameById(string? id) => FindBy(Frames, static f => f.Id, id);

    /// <summary>Ищет стикер по стабильному id без учёта регистра.</summary>
    /// <param name="id">Строковый id стикера.</param>
    public static PhotoStickerDefinition? FindStickerById(string? id)
        => FindBy(Stickers, static s => s.Id, id);

    /// <summary>Переключает рамку по кругу; неизвестное значение трактуется как рамка по умолчанию.</summary>
    /// <param name="current">Текущая рамка.</param>
    /// <param name="step">Шаг переключения.</param>
    public static PhotoFrameStyle CycleFrame(PhotoFrameStyle current, int step)
        => (PhotoFrameStyle)Norm(Enum.IsDefined(current) ? (int)current : (int)DefaultFrame, Frames.Length, step);

    /// <summary>Переключает стикер по кругу; неизвестное значение трактуется как «без стикера».</summary>
    /// <param name="current">Текущий стикер.</param>
    /// <param name="step">Шаг переключения.</param>
    public static PhotoStickerKind CycleSticker(PhotoStickerKind current, int step)
        => (PhotoStickerKind)Norm(Enum.IsDefined(current) ? (int)current : (int)DefaultSticker, Stickers.Length, step);

    /// <summary>Переключает режим логотипа по кругу.</summary>
    /// <param name="current">Текущий режим.</param>
    /// <param name="step">Шаг переключения.</param>
    public static PhotoLogoMode CycleLogo(PhotoLogoMode current, int step)
        => (PhotoLogoMode)Norm(Enum.IsDefined(current) ? (int)current : (int)DefaultLogo, LogoCount, step);

    /// <summary>Название рамки для панели.</summary>
    /// <param name="frame">Рамка.</param>
    public static string FrameTitle(PhotoFrameStyle frame) => FindFrame(frame)?.Title ?? Frames[(int)DefaultFrame].Title;

    /// <summary>Название стикера для панели.</summary>
    /// <param name="sticker">Стикер.</param>
    public static string StickerTitle(PhotoStickerKind sticker)
        => FindSticker(sticker)?.Title ?? Stickers[(int)DefaultSticker].Title;

    /// <summary>Название режима логотипа для панели.</summary>
    /// <param name="mode">Режим.</param>
    public static string LogoTitle(PhotoLogoMode mode) => mode switch
    {
        PhotoLogoMode.None => "БЕЗ ЛОГОТИПА",
        PhotoLogoMode.Wordmark => "ЛОГОТИП",
        PhotoLogoMode.WordmarkVersion => "ЛОГОТИП + ВЕРСИЯ",
        _ => "БЕЗ ЛОГОТИПА",
    };

    /// <summary>Строковый id рамки (для JSON и миниатюр).</summary>
    /// <param name="frame">Рамка.</param>
    public static string FrameId(PhotoFrameStyle frame) => FindFrame(frame)?.Id ?? Frames[(int)DefaultFrame].Id;

    /// <summary>Строковый id стикера (для JSON и миниатюр).</summary>
    /// <param name="sticker">Стикер.</param>
    public static string StickerId(PhotoStickerKind sticker)
        => FindSticker(sticker)?.Id ?? Stickers[(int)DefaultSticker].Id;

    /// <summary>Строковый id режима логотипа (для JSON).</summary>
    /// <param name="mode">Режим.</param>
    public static string LogoId(PhotoLogoMode mode) => mode switch
    {
        PhotoLogoMode.Wordmark => "wordmark",
        PhotoLogoMode.WordmarkVersion => "wordmarkVersion",
        _ => "none",
    };

    /// <summary>Разбирает строковый id рамки; неизвестный id даёт рамку по умолчанию.</summary>
    /// <param name="id">Строковый id.</param>
    public static PhotoFrameStyle ParseFrame(string? id)
        => FindFrameById(id) is { } def ? (PhotoFrameStyle)def.Index : DefaultFrame;

    /// <summary>Разбирает строковый id стикера; неизвестный id даёт «без стикера».</summary>
    /// <param name="id">Строковый id.</param>
    public static PhotoStickerKind ParseSticker(string? id)
        => FindStickerById(id) is { } def ? (PhotoStickerKind)def.Index : DefaultSticker;

    /// <summary>Разбирает строковый id логотипа; неизвестный id даёт логотип по умолчанию.</summary>
    /// <param name="id">Строковый id.</param>
    public static PhotoLogoMode ParseLogo(string? id) => id?.Trim().ToLowerInvariant() switch
    {
        "wordmark" => PhotoLogoMode.Wordmark,
        "wordmarkversion" => PhotoLogoMode.WordmarkVersion,
        "none" => PhotoLogoMode.None,
        _ => DefaultLogo,
    };

    private static T? FindBy<T>(T[] items, Func<T, string> idOf, string? id)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        string needle = id.Trim();
        for (int i = 0; i < items.Length; i++)
        {
            if (string.Equals(idOf(items[i]), needle, StringComparison.OrdinalIgnoreCase))
            {
                return items[i];
            }
        }

        return null;
    }

    private static int Norm(int current, int count, int step)
    {
        if (count <= 0)
        {
            return 0;
        }

        return (((current + step) % count) + count) % count;
    }
}

/// <summary>Словесный знак и подпись версии для рамки/штампа фоторежима.</summary>
public static class PhotoBranding
{
    /// <summary>Словесный знак игры на кадре.</summary>
    public const string Wordmark = "DARK SPACE";

    /// <summary>Хэштег для текста публикации.</summary>
    public const string ShareTag = "#DarkSpace";

    /// <summary>
    /// Текст логотипа на кадре по режиму. Версия берётся из <see cref="GameVersion.Version"/>,
    /// чтобы кадры и диагностика не расходились.
    /// </summary>
    /// <param name="mode">Режим логотипа.</param>
    public static string LogoText(PhotoLogoMode mode) => mode switch
    {
        PhotoLogoMode.Wordmark => Wordmark,
        PhotoLogoMode.WordmarkVersion => Wordmark + " " + GameVersion.Version,
        _ => string.Empty,
    };
}

/// <summary>
/// Состояние стиля кадра в фоторежиме: поза, рамка, стикер, логотип и штамп позы.
/// Детерминированы: значения по умолчанию фиксированы, неизвестные значения игнорируются.
/// </summary>
public sealed class PhotoStyleState
{
    /// <summary>Текущая поза колобка.</summary>
    public PhotoPoseId Pose { get; private set; } = PhotoPoseCatalog.DefaultPose;

    /// <summary>Текущая рамка кадра.</summary>
    public PhotoFrameStyle Frame { get; private set; } = PhotoFrameCatalog.DefaultFrame;

    /// <summary>Текущий стикер.</summary>
    public PhotoStickerKind Sticker { get; private set; } = PhotoFrameCatalog.DefaultSticker;

    /// <summary>Текущий режим логотипа.</summary>
    public PhotoLogoMode Logo { get; private set; } = PhotoFrameCatalog.DefaultLogo;

    /// <summary>Показывать ли штамп с позой колобка в углу кадра.</summary>
    public bool ShowPoseStamp { get; private set; } = true;

    /// <summary>Сбрасывает стиль к детерминированным значениям по умолчанию.</summary>
    public void Reset()
    {
        Pose = PhotoPoseCatalog.DefaultPose;
        Frame = PhotoFrameCatalog.DefaultFrame;
        Sticker = PhotoFrameCatalog.DefaultSticker;
        Logo = PhotoFrameCatalog.DefaultLogo;
        ShowPoseStamp = true;
    }

    /// <summary>Переключает позу по кругу.</summary>
    /// <param name="step">Шаг (1 — следующая, −1 — предыдущая).</param>
    public void CyclePose(int step = 1) => Pose = PhotoPoseCatalog.Cycle(Pose, step);

    /// <summary>Выбирает позу напрямую; неизвестное значение игнорируется.</summary>
    /// <param name="pose">Поза.</param>
    public void SetPose(PhotoPoseId pose)
    {
        if (PhotoPoseCatalog.IsDefined(pose))
        {
            Pose = pose;
        }
    }

    /// <summary>Переключает рамку по кругу.</summary>
    /// <param name="step">Шаг переключения.</param>
    public void CycleFrame(int step = 1) => Frame = PhotoFrameCatalog.CycleFrame(Frame, step);

    /// <summary>Выбирает рамку напрямую; неизвестное значение игнорируется.</summary>
    /// <param name="frame">Рамка.</param>
    public void SetFrame(PhotoFrameStyle frame)
    {
        if (Enum.IsDefined(frame))
        {
            Frame = frame;
        }
    }

    /// <summary>Переключает стикер по кругу.</summary>
    /// <param name="step">Шаг переключения.</param>
    public void CycleSticker(int step = 1) => Sticker = PhotoFrameCatalog.CycleSticker(Sticker, step);

    /// <summary>Выбирает стикер напрямую; неизвестное значение игнорируется.</summary>
    /// <param name="sticker">Стикер.</param>
    public void SetSticker(PhotoStickerKind sticker)
    {
        if (Enum.IsDefined(sticker))
        {
            Sticker = sticker;
        }
    }

    /// <summary>Переключает режим логотипа по кругу.</summary>
    /// <param name="step">Шаг переключения.</param>
    public void CycleLogo(int step = 1) => Logo = PhotoFrameCatalog.CycleLogo(Logo, step);

    /// <summary>Выбирает режим логотипа напрямую; неизвестное значение игнорируется.</summary>
    /// <param name="mode">Режим.</param>
    public void SetLogo(PhotoLogoMode mode)
    {
        if (Enum.IsDefined(mode))
        {
            Logo = mode;
        }
    }

    /// <summary>Переключает видимость штампа позы.</summary>
    public void TogglePoseStamp() => ShowPoseStamp = !ShowPoseStamp;
}