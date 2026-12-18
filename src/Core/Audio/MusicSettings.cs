using System;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Пользовательские настройки встроенного музыкального проигрывателя: включён ли он,
/// выбранный трек, режим «авто по контексту», состояние play/pause и длительность кроссфейда.
/// </summary>
/// <remarks>
/// Чистая модель без Godot: IO выполняет <c>SettingsStore</c>, звук — <c>AudioDirector</c>.
/// Отсутствие секции <c>music</c> в старом <c>settings.json</c> означает дефолты (включён,
/// играет, авто-режим, трек меню), поэтому миграция не требует отдельного кода.
/// </remarks>
public sealed class MusicSettings
{
    /// <summary>Минимальный кроссфейд между треками, с.</summary>
    public const float MinCrossfadeSeconds = 0.2f;

    /// <summary>Максимальный кроссфейд между треками, с.</summary>
    public const float MaxCrossfadeSeconds = 4f;

    /// <summary>Кроссфейд по умолчанию, с.</summary>
    public const float DefaultCrossfadeSeconds = 1.5f;

    /// <summary>
    /// Включён ли встроенный проигрыватель. Когда выключен, в меню снова играет штатный
    /// процедурный эмбиент <c>MenuSynth</c>.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Играет ли музыка сейчас (play/pause); состояние сохраняется между запусками.</summary>
    public bool Playing { get; set; } = true;

    /// <summary>
    /// Автоматически выбирать трек по контексту (меню/хаб/полёт). Ручной выбор трека
    /// выключает режим, пока пользователь не включит его обратно.
    /// </summary>
    public bool AutoByContext { get; set; } = true;

    /// <summary>Выбранный трек проигрывателя (нормализуется в <see cref="Normalize"/>).</summary>
    public MusicTrackId Track { get; set; } = MusicTrackId.Menu;

    /// <summary>Длительность кроссфейда между треками, с (0.2..4).</summary>
    public float CrossfadeSeconds { get; set; } = DefaultCrossfadeSeconds;

    /// <summary>Возвращает копию настроек проигрывателя.</summary>
    public MusicSettings Clone() => new()
    {
        Enabled = Enabled,
        Playing = Playing,
        AutoByContext = AutoByContext,
        Track = Track,
        CrossfadeSeconds = CrossfadeSeconds,
    };

    /// <summary>Приводит значения к допустимым диапазонам и чинит неизвестный трек.</summary>
    public void Normalize()
    {
        if (!MusicCatalog.IsDefined(Track))
        {
            Track = MusicTrackId.Menu;
        }

        if (!float.IsFinite(CrossfadeSeconds))
        {
            CrossfadeSeconds = DefaultCrossfadeSeconds;
        }

        CrossfadeSeconds = Math.Clamp(CrossfadeSeconds, MinCrossfadeSeconds, MaxCrossfadeSeconds);
    }
}