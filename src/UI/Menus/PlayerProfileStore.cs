using System;
using DarkSpace.Core.PlayerEditor;
using Godot;

namespace DarkSpace.UI.Menus;

/// <summary>
/// Тонкая Godot-обёртка над <see cref="PilotProfileFileStore"/>: путь <c>user://player_profile.json</c>,
/// дебаунс сохранения и преобразование HEX-цветов профиля в <see cref="Color"/> для сцен.
/// </summary>
/// <remarks>
/// Ядро не знает про <c>user://</c>: путь передаётся отсюда через
/// <see cref="ProjectSettings.GlobalizePath"/>. Стор общий для главного меню, редактора пилота и
/// будущих сцен (хаб, лобби, кооп, скриншоты): они читают <see cref="Current"/> после
/// <see cref="EnsureLoaded"/>. Ошибки чтения/записи логируются ядром и не роняют игру; в headless
/// режиме путь и файловые операции работают так же, без обращения к окну/рендереру.
/// </remarks>
public static class PlayerProfileStore
{
    /// <summary>Путь к файлу профиля пилота в <c>user://</c>.</summary>
    public const string DefaultPath = "user://player_profile.json";

    /// <summary>Задержка дебаунса перед сохранением после изменения, с.</summary>
    public const float SaveDebounceSeconds = 0.35f;

    private static readonly object Sync = new();
    private static PilotProfileFileStore? _store;
    private static int _revision;

    /// <summary>
    /// Событие изменения профиля пилота: поднимается после <see cref="Replace"/>,
    /// <see cref="ResetToDefault"/> и <see cref="Reload"/> (в том числе при правке в редакторе).
    /// Сцены (хаб, интерьер корабля, поверхность) перечитывают <see cref="Current"/> и обновляют
    /// модель локального игрока. Обработчики вызываются в главном потоке.
    /// </summary>
    public static event Action? Changed;

    /// <summary>Номер версии профиля в текущем процессе (увеличивается при каждом изменении).</summary>
    public static int Revision => _revision;

    /// <summary>Общий файловый стор профиля (ленивая загрузка с диска при первом обращении).</summary>
    public static PilotProfileFileStore Store
    {
        get
        {
            lock (Sync)
            {
                if (_store is null)
                {
                    var store = new PilotProfileFileStore(ResolvePath(DefaultPath));
                    store.Load();
                    _store = store;
                }

                return _store;
            }
        }
    }

    /// <summary>
    /// Текущая внешность пилота. Для изменения используйте <see cref="Replace"/>, чтобы профиль
    /// был помечен изменённым и сохранён на диск.
    /// </summary>
    public static PilotAppearance Current => Store.Current;

    /// <summary>
    /// Коллекция найденных секретных предметов и надетый набор (живой объект). Для изменения
    /// используйте <see cref="ReplaceSecrets"/>, <see cref="AcquireSecret"/> и <see cref="SetSecretWorn"/>.
    /// </summary>
    public static SecretCosmeticsState Secrets => Store.Secrets;

    /// <summary>Была ли выполнена загрузка профиля с диска.</summary>
    public static bool Loaded => Store.Loaded;

    /// <summary>Есть ли несохранённые изменения профиля.</summary>
    public static bool Dirty => Store.Dirty;

    /// <summary>Сколько раз профиль успешно записывался в файл.</summary>
    public static int SavedCount => Store.SavedCount;

    /// <summary>Гарантирует однократную загрузку профиля с диска (идемпотентно).</summary>
    public static void EnsureLoaded()
    {
        _ = Store;
    }

    /// <summary>Заменяет текущий профиль нормализованной копией и помечает его изменённым.</summary>
    /// <param name="appearance">Новая внешность пилота.</param>
    public static void Replace(PilotAppearance appearance)
    {
        Store.Replace(appearance);
        NotifyChanged();
    }

    /// <summary>Сбрасывает профиль к пресету «Пилот» и помечает его изменённым.</summary>
    public static void ResetToDefault()
    {
        Store.ResetToDefault();
        NotifyChanged();
    }

    /// <summary>
    /// Заменяет коллекцию находок нормализованной копией и поднимает <see cref="Changed"/>
    /// (внешность при этом не меняется).
    /// </summary>
    /// <param name="secrets">Новое состояние находок.</param>
    public static void ReplaceSecrets(SecretCosmeticsState secrets)
    {
        Store.ReplaceSecrets(secrets);
        NotifyChanged();
    }

    /// <summary>
    /// Выдаёт найденный в мире секретный предмет (дубликат превращается в осколки) и поднимает
    /// <see cref="Changed"/>, чтобы открытые сцены пересобрали модель.
    /// </summary>
    /// <param name="key">Ключ предмета из <see cref="SecretCosmeticsCatalog"/>.</param>
    /// <returns>Результат выдачи.</returns>
    public static SecretAcquireResult AcquireSecret(string? key)
    {
        SecretAcquireResult result = Store.AcquireSecret(key);
        if (result != SecretAcquireResult.Unknown)
        {
            NotifyChanged();
        }

        return result;
    }

    /// <summary>
    /// Надевает найденный секретный предмет (пустой ключ снимает предмет слота) и поднимает
    /// <see cref="Changed"/>.
    /// </summary>
    /// <param name="slot">Слот секретного предмета.</param>
    /// <param name="key">Ключ предмета либо пустая строка для снятия.</param>
    /// <returns><see langword="true"/>, если состояние слота изменилось.</returns>
    public static bool SetSecretWorn(SecretCosmeticSlot slot, string? key)
    {
        if (!Store.SetSecretWorn(slot, key))
        {
            return false;
        }

        NotifyChanged();
        return true;
    }

    /// <summary>Снимает секретный предмет слота и поднимает <see cref="Changed"/>.</summary>
    /// <param name="slot">Слот секретного предмета.</param>
    /// <returns><see langword="true"/>, если что-то было снято.</returns>
    public static bool UnwearSecret(SecretCosmeticSlot slot)
    {
        if (!Store.UnwearSecret(slot))
        {
            return false;
        }

        NotifyChanged();
        return true;
    }

    /// <summary>Продвигает дебаунс сохранения; вызывается из <c>_Process</c> редактора.</summary>
    /// <param name="delta">Кадровое время, с.</param>
    public static void Tick(double delta) => Store.Tick(delta, SaveDebounceSeconds);

    /// <summary>Сохраняет профиль немедленно, если есть несохранённые изменения.</summary>
    public static void SaveNowIfDirty() => Store.SaveNowIfDirty();

    /// <summary>Сохраняет профиль немедленно (атомарно через временный файл).</summary>
    /// <returns><see langword="true"/>, если запись удалась.</returns>
    public static bool SaveNow() => Store.SaveNow();

    /// <summary>Сбрасывает кэш стора и перечитывает профиль с диска (для смены сцены/тестов).</summary>
    public static void Reload()
    {
        lock (Sync)
        {
            _store = null;
        }

        EnsureLoaded();
        NotifyChanged();
    }

    /// <summary>
    /// Поднимает <see cref="Changed"/> и увеличивает <see cref="Revision"/>; вызывается после
    /// любого изменения профиля (не только записи на диск).
    /// </summary>
    public static void NotifyChanged()
    {
        _revision++;
        Changed?.Invoke();
    }

    /// <summary>
    /// Переводит HEX-цвет профиля (<c>#RRGGBB</c>) в <see cref="Color"/> Godot; при мусоре
    /// возвращает <paramref name="fallback"/>.
    /// </summary>
    /// <param name="hex">Цвет профиля в формате <c>#RRGGBB</c> (может быть <see langword="null"/>).</param>
    /// <param name="fallback">Запасной цвет.</param>
    /// <returns>Цвет Godot.</returns>
    public static Color ToGodotColor(string? hex, Color fallback)
    {
        if (!PilotPaletteCatalog.TryParseHex(hex, out byte r, out byte g, out byte b))
        {
            return fallback;
        }

        return new Color(r / 255f, g / 255f, b / 255f, 1f);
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
