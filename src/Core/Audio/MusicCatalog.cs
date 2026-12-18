namespace DarkSpace.Core.Audio;

/// <summary>Процедурные музыкальные настроения встроенного проигрывателя.</summary>
public enum MusicTrackId
{
    /// <summary>Меню: медленный созерцательный пэд у обломков.</summary>
    Menu = 0,

    /// <summary>Хаб/станция: тёплый лаунж «последнего порта».</summary>
    Hub = 1,

    /// <summary>Полёт: тянущий вперёд арпеджио-драйв.</summary>
    Flight = 2,

    /// <summary>Тревога: короткий напряжённый пульс красного сектора.</summary>
    Alarm = 3,
}

/// <summary>
/// Неизменяемое описание процедурного трека: темп, тональность, гармония и целевые уровни.
/// </summary>
/// <remarks>
/// Каталог — единственный источник структуры трека. Синтез (<see cref="MusicSynth"/>) читает
/// только эти поля и сид, поэтому одинаковый <see cref="MusicTrackId"/> всегда даёт одинаковый PCM.
/// Никаких случайных значений в описании нет: вариации появляются только внутри синтеза от
/// детерминированного сида.
/// </remarks>
public sealed record MusicTrackDefinition(
    MusicTrackId Id,
    string Title,
    string Mood,
    int Bpm,
    int RootMidi,
    bool Minor,
    int Bars,
    int[] Progression,
    float TargetRmsDb,
    float PeakCeilingDb,
    ulong StyleSalt);

/// <summary>
/// Детерминированный каталог процедурных музыкальных треков для меню, хаба, полёта и тревоги.
/// </summary>
/// <remarks>
/// Порядок треков фиксирован и не зависит от времени/платформы: проигрыватель и тесты
/// индексируют каталог одинаково. Сиды треков смешиваются через <c>SeedHelper</c>.
/// </remarks>
public static class MusicCatalog
{
    /// <summary>Корневой сид музыки (не зависит от мира).</summary>
    public const ulong RootSeed = 0x4D5553_49430001UL;

    private static readonly MusicTrackDefinition[] Tracks =
    {
        new(
            MusicTrackId.Menu,
            "Дрейф у обломков",
            "меню · созерцание",
            Bpm: 54,
            RootMidi: 38, // D2
            Minor: true,
            Bars: 8,
            Progression: new[] { 0, 0, -4, -5 },
            TargetRmsDb: -29f,
            PeakCeilingDb: -12f,
            StyleSalt: 0x4D45_4E55UL),
        new(
            MusicTrackId.Hub,
            "Последний порт",
            "хаб · уют",
            Bpm: 88,
            RootMidi: 41, // F2
            Minor: false,
            Bars: 8,
            Progression: new[] { 0, 5, -3, -5 },
            TargetRmsDb: -27f,
            PeakCeilingDb: -10f,
            StyleSalt: 0x4855_4200UL),
        new(
            MusicTrackId.Flight,
            "Вектор к звезде",
            "полёт · драйв",
            Bpm: 112,
            RootMidi: 45, // A2
            Minor: true,
            Bars: 8,
            Progression: new[] { 0, 3, -2, -4 },
            TargetRmsDb: -26f,
            PeakCeilingDb: -9f,
            StyleSalt: 0x464C_4947UL),
        new(
            MusicTrackId.Alarm,
            "Красный сектор",
            "тревога · напряжение",
            Bpm: 136,
            RootMidi: 48, // C3
            Minor: true,
            Bars: 8,
            Progression: new[] { 0, 1, 0, -1 },
            TargetRmsDb: -25f,
            PeakCeilingDb: -8f,
            StyleSalt: 0x414C_4152UL),
    };

    /// <summary>Все треки в фиксированном порядке каталога.</summary>
    public static IReadOnlyList<MusicTrackDefinition> All => Tracks;

    /// <summary>Число треков в каталоге.</summary>
    public static int Count => Tracks.Length;

    /// <summary>Возвращает трек по индексу (индекс нормализуется по кругу).</summary>
    /// <param name="index">Индекс трека (может быть отрицательным).</param>
    public static MusicTrackDefinition Get(int index) => Tracks[NormalizeIndex(index)];

    /// <summary>Возвращает трек по идентификатору.</summary>
    /// <param name="id">Идентификатор трека.</param>
    public static MusicTrackDefinition Get(MusicTrackId id)
    {
        foreach (MusicTrackDefinition track in Tracks)
        {
            if (track.Id == id)
            {
                return track;
            }
        }

        return Tracks[0];
    }

    /// <summary>Индекс трека в каталоге (для неизвестного значения — 0).</summary>
    /// <param name="id">Идентификатор трека.</param>
    public static int IndexOf(MusicTrackId id)
    {
        for (int i = 0; i < Tracks.Length; i++)
        {
            if (Tracks[i].Id == id)
            {
                return i;
            }
        }

        return 0;
    }

    /// <summary>Нормализует индекс трека по кругу [0; <see cref="Count"/>).</summary>
    /// <param name="index">Произвольный индекс.</param>
    public static int NormalizeIndex(int index)
    {
        int count = Tracks.Length;
        int normalized = index % count;
        return normalized < 0 ? normalized + count : normalized;
    }

    /// <summary>Проверяет, что значение является известным треком каталога.</summary>
    /// <param name="id">Проверяемое значение.</param>
    public static bool IsDefined(MusicTrackId id)
    {
        foreach (MusicTrackDefinition track in Tracks)
        {
            if (track.Id == id)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Контекстный трек для логического состояния звуковой картины (для режима «авто»).
    /// </summary>
    /// <param name="state">Состояние звуковой картины.</param>
    /// <remarks>Неизвестные состояния трактуются как меню, чтобы проигрыватель не замолкал.</remarks>
    public static MusicTrackId ForState(AudioState state) => state switch
    {
        AudioState.Docked => MusicTrackId.Hub,
        AudioState.Flight => MusicTrackId.Flight,
        AudioState.Planet => MusicTrackId.Flight,
        AudioState.Underwater => MusicTrackId.Flight,
        _ => MusicTrackId.Menu,
    };
}