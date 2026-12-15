using System;
using DarkSpace.Core.Audio;

namespace DarkSpace.Audio;

/// <summary>Снимок диагностики аудиоподсистемы для логов и отладки.</summary>
public sealed class AudioDiagnostics
{
    /// <summary>Включён ли звук (не headless/dummy вне movie-режима).</summary>
    public bool Enabled { get; init; }

    /// <summary>Причина отключения звука (пусто, если включён).</summary>
    public string DisabledReason { get; init; } = string.Empty;

    /// <summary>Имя аудиодрайвера Godot (<c>WASAPI</c>, <c>Dummy</c>, …).</summary>
    public string DriverName { get; init; } = string.Empty;

    /// <summary>Частота микшера, Гц.</summary>
    public float MixRate { get; init; }

    /// <summary>Задержка вывода, мс.</summary>
    public float OutputLatencyMs { get; init; }

    /// <summary>Текущее устройство вывода.</summary>
    public string OutputDevice { get; init; } = string.Empty;

    /// <summary>Список доступных устройств вывода.</summary>
    public string[] OutputDevices { get; init; } = Array.Empty<string>();

    /// <summary>Запуск в headless-режиме (без окна).</summary>
    public bool IsHeadless { get; init; }

    /// <summary>Запуск в режиме Movie Maker (<c>--write-movie</c>).</summary>
    public bool IsMovie { get; init; }

    /// <summary>Текущее логическое состояние звуковой картины.</summary>
    public AudioState State { get; init; }

    /// <summary>Число проигрывателей, играющих в данный момент.</summary>
    public int ActivePlayers { get; init; }

    /// <summary>Число закэшированных потоков банка.</summary>
    public int BankStreams { get; init; }

    /// <summary>Размер банка PCM в байтах.</summary>
    public long BankBytes { get; init; }

    /// <summary>Время синхронного бейка UI-банка на старте, мс.</summary>
    public double StartupBakeUiMs { get; init; }

    /// <summary>Сколько раз настройки сохранялись в файл.</summary>
    public int SettingsSavedCount { get; init; }

    /// <summary>Путь к файлу настроек.</summary>
    public string SettingsPath { get; init; } = string.Empty;

    /// <summary>Группы громкости (0..1): Master, Music, Ambience, Effects, Ui.</summary>
    public float[] GroupVolumes { get; init; } = Array.Empty<float>();

    /// <summary>Включён ли Mute.</summary>
    public bool Muted { get; init; }

    /// <summary>Включены ли плазменные события космоса.</summary>
    public bool SpacePlasma { get; init; }

    /// <summary>Число обработанных кью (UI/SFX/портал) — счётчик для smoke-проверок.</summary>
    public int CueCount { get; init; }
}
