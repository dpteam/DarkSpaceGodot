using System;

namespace DarkSpace.Core.Photo;

/// <summary>Позы колобка для фоторежима (стабильные числовые id, порядок фиксирован).</summary>
public enum PhotoPoseId
{
    /// <summary>Нейтральная стойка — поза по умолчанию.</summary>
    Stand = 0,

    /// <summary>Машет рукой.</summary>
    Wave = 1,

    /// <summary>Указывает в сторону цели.</summary>
    Point = 2,

    /// <summary>Поясной поклон.</summary>
    Bow = 3,

    /// <summary>Палец вверх: «смена принята».</summary>
    ThumbsUp = 4,

    /// <summary>Честь по уставу.</summary>
    Salute = 5,

    /// <summary>Пляска колобка.</summary>
    Dance = 6,

    /// <summary>Сидит на краю кадра.</summary>
    Sit = 7,

    /// <summary>Мирный жест двумя пальцами.</summary>
    Peace = 8,

    /// <summary>Смеётся, запрокинув голову.</summary>
    Laugh = 9,
}

/// <summary>Ключ процедурной анимации позы (для 3D-рига и миниатюр галереи).</summary>
public enum PhotoPoseMotion
{
    /// <summary>Лёгкое дыхание на месте.</summary>
    Idle,

    /// <summary>Машущая рука.</summary>
    Waving,

    /// <summary>Вытянутая рука-указатель.</summary>
    Pointing,

    /// <summary>Наклон корпуса вперёд.</summary>
    Bowing,

    /// <summary>Рука с поднятым большим пальцем.</summary>
    ThumbsUp,

    /// <summary>Рука у виска.</summary>
    Saluting,

    /// <summary>Покачивание в пляске.</summary>
    Dancing,

    /// <summary>Сидячая поза с опорой.</summary>
    Sitting,

    /// <summary>Рука с двумя пальцами.</summary>
    Peace,

    /// <summary>Запрокинутая голова и смех.</summary>
    Laughing,
}

/// <summary>
/// Описание позы фоторежима: стабильный id, подписи, вид анимации, длительность цикла,
/// рекомендованная дистанция кадра и цвет штампа.
/// </summary>
/// <param name="Index">Позиция в каталоге.</param>
/// <param name="Id">Стабильный строковый id (не зависит от локали и порядка в UI).</param>
/// <param name="Title">Короткое название позы для панели.</param>
/// <param name="ShortLabel">Подпись для штампа/миниатюры (до 9 символов).</param>
/// <param name="Hint">Пояснение, что происходит в кадре.</param>
/// <param name="Motion">Ключ процедурной анимации.</param>
/// <param name="LoopSeconds">Длительность цикла анимации, секунды (больше нуля).</param>
/// <param name="CameraDistance">Рекомендованная дистанция камеры до колобка, метры.</param>
/// <param name="Rgb">Цвет штампа позы в формате 0xRRGGBB.</param>
public sealed record PhotoPoseDefinition(
    int Index,
    string Id,
    string Title,
    string ShortLabel,
    string Hint,
    PhotoPoseMotion Motion,
    float LoopSeconds,
    float CameraDistance,
    uint Rgb);

/// <summary>
/// Детерминированный каталог поз колобка для фоторежима. Порядок фиксирован, id стабильны,
/// поэтому кадры в галерее и сохранённые метаданные читаются одинаково на любой платформе.
/// </summary>
public static class PhotoPoseCatalog
{
    /// <summary>Поза по умолчанию: нейтральная стойка.</summary>
    public const PhotoPoseId DefaultPose = PhotoPoseId.Stand;

    /// <summary>Все позы каталога в фиксированном порядке.</summary>
    public static readonly PhotoPoseDefinition[] Items =
    {
        new(0, "stand", "Стойка", "СТОЙКА", "Спокойно стоит в кадре и дышит", PhotoPoseMotion.Idle, 2.4f, 3.2f, 0xD8E4F0),
        new(1, "wave", "Волна", "ВОЛНА", "Машет рукой экипажу и Архитектору", PhotoPoseMotion.Waving, 2.4f, 3.4f, 0x46E0FF),
        new(2, "point", "Указать", "УКАЗ", "Указывает в сторону цели", PhotoPoseMotion.Pointing, 2.2f, 4.0f, 0xFF6E8A),
        new(3, "bow", "Поклон", "ПОКЛОН", "Отвешивает почтительный поклон", PhotoPoseMotion.Bowing, 2.0f, 3.6f, 0x7CE05A),
        new(4, "thumbsUp", "Палец вверх", "КЛАСС", "Поднимает большой палец: «смена принята»", PhotoPoseMotion.ThumbsUp, 2.0f, 3.2f, 0xFFC83C),
        new(5, "salute", "Честь", "ЧЕСТЬ", "Отдаёт честь по уставу смены", PhotoPoseMotion.Saluting, 2.4f, 3.2f, 0x66B8FF),
        new(6, "dance", "Танец", "ТАНЕЦ", "Пускается в пляс — колобок доволен", PhotoPoseMotion.Dancing, 3.8f, 4.2f, 0xFF9A3C),
        new(7, "sit", "Сидит", "СИДИТ", "Усаживается на край кадра и болтает ногами", PhotoPoseMotion.Sitting, 3.0f, 3.0f, 0xB48CFF),
        new(8, "peace", "Мир", "МИР", "Показывает два пальца: «всё будет хорошо»", PhotoPoseMotion.Peace, 2.4f, 3.2f, 0x8CE8B8),
        new(9, "laugh", "Смех", "СМЕХ", "Заливается смехом над байками бармена", PhotoPoseMotion.Laughing, 2.4f, 3.4f, 0xFFB26E),
    };

    /// <summary>Число поз в каталоге.</summary>
    public static int Count => Items.Length;

    /// <summary>Описание позы по умолчанию.</summary>
    public static PhotoPoseDefinition Default => Items[(int)DefaultPose];

    /// <summary>Проверяет, что значение является позой каталога.</summary>
    /// <param name="pose">Проверяемое значение.</param>
    public static bool IsDefined(PhotoPoseId pose) => Enum.IsDefined(pose);

    /// <summary>Нормализует индекс позы в диапазон [0, Count) с заворачиванием.</summary>
    /// <param name="index">Индекс (может быть отрицательным).</param>
    public static int NormalizeIndex(int index)
    {
        if (Items.Length == 0)
        {
            return 0;
        }

        return ((index % Items.Length) + Items.Length) % Items.Length;
    }

    /// <summary>Возвращает позу по индексу с заворачиванием в диапазон каталога.</summary>
    /// <param name="index">Индекс позы (может быть отрицательным).</param>
    public static PhotoPoseDefinition Get(int index) => Items[NormalizeIndex(index)];

    /// <summary>Возвращает описание позы или <see langword="null"/> для неизвестного значения.</summary>
    /// <param name="pose">Поза.</param>
    public static PhotoPoseDefinition? Find(PhotoPoseId pose)
        => IsDefined(pose) && (int)pose < Items.Length ? Items[(int)pose] : null;

    /// <summary>Ищет позу по стабильному id без учёта регистра.</summary>
    /// <param name="id">Строковый id позы.</param>
    public static PhotoPoseDefinition? FindById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        for (int i = 0; i < Items.Length; i++)
        {
            if (string.Equals(Items[i].Id, id.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return Items[i];
            }
        }

        return null;
    }

    /// <summary>Переключает позу по кругу; неизвестное значение трактуется как поза по умолчанию.</summary>
    /// <param name="current">Текущая поза.</param>
    /// <param name="step">Шаг переключения (1 — следующая, −1 — предыдущая).</param>
    public static PhotoPoseId Cycle(PhotoPoseId current, int step)
    {
        int index = IsDefined(current) ? (int)current : (int)DefaultPose;
        return (PhotoPoseId)NormalizeIndex(index + step);
    }

    /// <summary>Название позы для панели; неизвестное значение даёт название стойки.</summary>
    /// <param name="pose">Поза.</param>
    public static string Title(PhotoPoseId pose) => Find(pose)?.Title ?? Default.Title;

    /// <summary>Подпись позы для штампа; неизвестное значение даёт подпись стойки.</summary>
    /// <param name="pose">Поза.</param>
    public static string ShortLabel(PhotoPoseId pose) => Find(pose)?.ShortLabel ?? Default.ShortLabel;

    /// <summary>Цвет штампа позы; неизвестное значение даёт цвет стойки.</summary>
    /// <param name="pose">Поза.</param>
    public static uint Rgb(PhotoPoseId pose) => Find(pose)?.Rgb ?? Default.Rgb;

    /// <summary>
    /// Детерминированная фаза цикла позы 0..1 по времени. Системные часы не читаются,
    /// поэтому одинаковый вход всегда даёт одинаковую фазу (нужно для тестов и записи кадров).
    /// </summary>
    /// <param name="pose">Поза.</param>
    /// <param name="seconds">Время с начала цикла, секунды.</param>
    public static float Phase(PhotoPoseDefinition pose, double seconds)
    {
        ArgumentNullException.ThrowIfNull(pose);
        if (!double.IsFinite(seconds) || pose.LoopSeconds <= 0f)
        {
            return 0f;
        }

        double loop = pose.LoopSeconds;
        double wrapped = seconds % loop;
        if (wrapped < 0.0)
        {
            wrapped += loop;
        }

        return (float)(wrapped / loop);
    }

    /// <summary>Детерминированная фаза цикла позы 0..1 (по id).</summary>
    /// <param name="pose">Поза.</param>
    /// <param name="seconds">Время с начала цикла, секунды.</param>
    public static float Phase(PhotoPoseId pose, double seconds) => Phase(Find(pose) ?? Default, seconds);
}