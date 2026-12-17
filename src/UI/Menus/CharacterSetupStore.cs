using System;
using DarkSpace.Core.CharacterCreation;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Тонкая Godot-обёртка над <see cref="CharacterSetupFileStore"/>: путь
/// <c>user://character_setup.json</c>, дебаунс сохранения и общий кэш для меню и экрана создания.
/// </summary>
/// <remarks>
/// Ядро не знает про <c>user://</c>: путь передаётся здесь через
/// <see cref="ProjectSettings.GlobalizePath"/>. Файл настроек отдельный от профиля внешности
/// (<c>user://player_profile.json</c>), поэтому старая внешность и её формат не меняются, а
/// настройки новой игры переживают перезапуск. Ошибки чтения/записи логируются ядром и не
/// роняют игру; в headless-режиме файловые операции работают так же.
/// </remarks>
public static class CharacterSetupStore
{
    /// <summary>Путь к файлу настроек новой игры в <c>user://</c>.</summary>
    public const string DefaultPath = "user://character_setup.json";

    /// <summary>Задержка дебаунса перед сохранением после изменения, с.</summary>
    public const float SaveDebounceSeconds = 0.35f;

    private static readonly object Sync = new();
    private static CharacterSetupFileStore? _store;

    /// <summary>Общий файловый стор настроек (ленивая загрузка с диска при первом обращении).</summary>
    public static CharacterSetupFileStore Store
    {
        get
        {
            lock (Sync)
            {
                if (_store is null)
                {
                    var store = new CharacterSetupFileStore(ResolvePath(DefaultPath));
                    store.Load();
                    _store = store;
                }

                return _store;
            }
        }
    }

    /// <summary>Текущие настройки новой игры (живой объект; для изменения используйте <see cref="Replace"/>).</summary>
    public static NewGameSetup Current => Store.Current;

    /// <summary>Была ли выполнена загрузка с диска.</summary>
    public static bool Loaded => Store.Loaded;

    /// <summary>Есть ли несохранённые изменения.</summary>
    public static bool Dirty => Store.Dirty;

    /// <summary>Сколько раз файл успешно записывался.</summary>
    public static int SavedCount => Store.SavedCount;

    /// <summary>Гарантирует однократную загрузку настроек с диска (идемпотентно).</summary>
    public static void EnsureLoaded()
    {
        _ = Store;
    }

    /// <summary>Заменяет текущие настройки нормализованной копией и помечает файл изменённым.</summary>
    /// <param name="setup">Новые настройки.</param>
    public static void Replace(NewGameSetup setup) => Store.Replace(setup);

    /// <summary>Сбрасывает настройки к значениям по умолчанию и помечает файл изменённым.</summary>
    public static void ResetToDefault() => Store.ResetToDefault();

    /// <summary>Продвигает дебаунс сохранения; вызывается из <c>_Process</c> панели.</summary>
    /// <param name="delta">Кадровое время, с.</param>
    public static void Tick(double delta) => Store.Tick(delta, SaveDebounceSeconds);

    /// <summary>Сохраняет настройки немедленно, если есть несохранённые изменения.</summary>
    public static void SaveNowIfDirty() => Store.SaveNowIfDirty();

    /// <summary>Сохраняет настройки немедленно (атомарно через временный файл).</summary>
    /// <returns><see langword="true"/>, если запись удалась.</returns>
    public static bool SaveNow() => Store.SaveNow();

    /// <summary>Сбрасывает кэш стора и перечитывает файл с диска (для тестов/смены профиля).</summary>
    public static void Reload()
    {
        lock (Sync)
        {
            _store = null;
        }

        EnsureLoaded();
    }

    /// <summary>Переводит <c>user://</c>-путь Godot в путь файловой системы; обычный путь возвращается как есть.</summary>
    /// <param name="path">Путь Godot или обычный путь.</param>
    /// <returns>Путь файловой системы.</returns>
    public static string ResolvePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return path.StartsWith("user://", StringComparison.Ordinal) || path.StartsWith("res://", StringComparison.Ordinal)
            ? ProjectSettings.GlobalizePath(path)
            : path;
    }
}
