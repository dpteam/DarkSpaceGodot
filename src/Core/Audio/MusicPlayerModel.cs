using System;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Детерминированная модель встроенного проигрывателя: выбор трека, next/prev, play/pause,
/// авто-режим по контексту. Мутирует переданные <see cref="MusicSettings"/> и сообщает,
/// изменилось ли состояние (чтобы представление запустило кроссфейд только по факту).
/// </summary>
/// <remarks>
/// Модель не знает про Godot, время и случайность. Все методы чистые относительно порядка
/// вызовов: одинаковую последовательность команд можно повторить и получить то же состояние.
/// </remarks>
public sealed class MusicPlayerModel
{
    /// <summary>Создаёт модель над живыми настройками проигрывателя.</summary>
    /// <param name="settings">Настройки (нормализуются на месте).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="settings"/> равен <see langword="null"/>.</exception>
    public MusicPlayerModel(MusicSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Normalize();
        Settings = settings;
    }

    /// <summary>Живые настройки проигрывателя.</summary>
    public MusicSettings Settings { get; }

    /// <summary>Описание текущего трека.</summary>
    public MusicTrackDefinition Current => MusicCatalog.Get(Settings.Track);

    /// <summary>Играет ли музыка (play/pause).</summary>
    public bool IsPlaying => Settings.Enabled && Settings.Playing;

    /// <summary>
    /// Выбирает трек вручную. Ручной выбор выключает авто-режим, даже если трек не изменился.
    /// </summary>
    /// <param name="track">Новый трек.</param>
    /// <returns><see langword="true"/>, если трек действительно изменился.</returns>
    public bool Select(MusicTrackId track)
    {
        if (!MusicCatalog.IsDefined(track))
        {
            track = MusicTrackId.Menu;
        }

        bool changed = Settings.Track != track;
        Settings.Track = track;
        Settings.AutoByContext = false;
        return changed;
    }

    /// <summary>Выбирает трек по индексу каталога (по кругу).</summary>
    /// <param name="index">Индекс трека.</param>
    public bool SelectIndex(int index) => Select(MusicCatalog.Get(index).Id);

    /// <summary>Следующий трек по кругу каталога (ручной выбор, авто-режим выключается).</summary>
    public bool Next() => SelectIndex(MusicCatalog.IndexOf(Settings.Track) + 1);

    /// <summary>Предыдущий трек по кругу каталога (ручной выбор, авто-режим выключается).</summary>
    public bool Previous() => SelectIndex(MusicCatalog.IndexOf(Settings.Track) - 1);

    /// <summary>Переключает play/pause.</summary>
    /// <returns>Новое состояние воспроизведения.</returns>
    public bool TogglePlayback()
    {
        Settings.Playing = !Settings.Playing;
        return Settings.Playing;
    }

    /// <summary>Задаёт состояние play/pause.</summary>
    /// <param name="playing">true — играть, false — пауза.</param>
    /// <returns><see langword="true"/>, если состояние изменилось.</returns>
    public bool SetPlaying(bool playing)
    {
        if (Settings.Playing == playing)
        {
            return false;
        }

        Settings.Playing = playing;
        return true;
    }

    /// <summary>Включает/выключает встроенный проигрыватель.</summary>
    /// <param name="enabled">true — проигрыватель владеет музыкой, false — штатный эмбиент.</param>
    /// <returns><see langword="true"/>, если состояние изменилось.</returns>
    public bool SetEnabled(bool enabled)
    {
        if (Settings.Enabled == enabled)
        {
            return false;
        }

        Settings.Enabled = enabled;
        return true;
    }

    /// <summary>Включает/выключает авто-режим.</summary>
    /// <param name="autoByContext">true — трек выбирается по контексту.</param>
    /// <returns><see langword="true"/>, если состояние изменилось.</returns>
    public bool SetAutoByContext(bool autoByContext)
    {
        if (Settings.AutoByContext == autoByContext)
        {
            return false;
        }

        Settings.AutoByContext = autoByContext;
        return true;
    }

    /// <summary>
    /// Применяет контекст состояния звуковой картины в авто-режиме.
    /// </summary>
    /// <param name="state">Логическое состояние (меню/хаб/полёт/планета).</param>
    /// <returns><see langword="true"/>, если трек сменился.</returns>
    public bool ApplyContext(AudioState state)
    {
        if (!Settings.Enabled || !Settings.AutoByContext)
        {
            return false;
        }

        MusicTrackId target = MusicCatalog.ForState(state);
        if (Settings.Track == target)
        {
            return false;
        }

        Settings.Track = target;
        return true;
    }
}