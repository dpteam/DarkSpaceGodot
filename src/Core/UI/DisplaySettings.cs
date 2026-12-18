using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.UI;

/// <summary>
/// Режим окна: обычное окно, окно без рамки на весь экран, полноэкранный или эксклюзивный
/// полноэкранный режим.
/// </summary>
public enum DisplayWindowMode
{
    /// <summary>Обычное окно с рамкой и заголовком.</summary>
    Windowed = 0,

    /// <summary>Окно без рамки, развёрнутое на весь текущий монитор (borderless fullscreen).</summary>
    Borderless = 1,

    /// <summary>Полноэкранный режим средствами ОС (в Godot — borderless fullscreen).</summary>
    Fullscreen = 2,

    /// <summary>Эксклюзивный полноэкранный режим (монопольный захват видеовыхода).</summary>
    ExclusiveFullscreen = 3,
}

/// <summary>Режим масштабирования содержимого окна (соответствует stretch mode в Godot).</summary>
public enum DisplayStretchMode
{
    /// <summary>Без масштабирования: логические 640×480 занимают столько же физических пикселей.</summary>
    Disabled = 0,

    /// <summary>UI масштабируется, 3D рендерится в разрешении окна (лучшее качество картинки).</summary>
    CanvasItems = 1,

    /// <summary>Весь кадр рендерится в базовом разрешении и растягивается (дешёвый PS1-вид).</summary>
    Viewport = 2,
}

/// <summary>Как вписывать базовый кадр 640×480 в окно произвольного размера.</summary>
public enum DisplayStretchAspect
{
    /// <summary>Растянуть без сохранения пропорций (UI/3D искажаются).</summary>
    Ignore = 0,

    /// <summary>Вписать целиком, сохранив пропорции: чёрные полосы сверху/снизу или по бокам.</summary>
    Keep = 1,

    /// <summary>Вписать по ширине: пропорции сохранены, лишняя высота обрезается.</summary>
    KeepWidth = 2,

    /// <summary>Вписать по высоте: пропорции сохранены, лишняя ширина обрезается.</summary>
    KeepHeight = 3,

    /// <summary>Расширять логический viewport под пропорции окна: полос нет, видно больше мира.</summary>
    Expand = 4,
}

/// <summary>Разрешение окна в физических пикселях.</summary>
/// <param name="Width">Ширина, px.</param>
/// <param name="Height">Высота, px.</param>
public readonly record struct DisplayResolution(int Width, int Height)
{
    /// <summary>Подпись для интерфейса, например <c>1280×960</c>.</summary>
    public string Label => $"{Width}×{Height}";

    /// <inheritdoc />
    public override string ToString() => Label;
}

/// <summary>
/// Каталог разрешений окна и границы допустимых значений.
/// </summary>
/// <remarks>
/// Список детерминированный и отсортированный по площади: интерфейс листает его по кругу.
/// Базовое разрешение PS1-интерфейса — 640×480 (<see cref="DisplaySettings.BaseWidth"/>).
/// </remarks>
public static class DisplayResolutions
{
    /// <summary>Минимальная допустимая ширина окна, px.</summary>
    public const int MinWidth = 320;

    /// <summary>Минимальная допустимая высота окна, px.</summary>
    public const int MinHeight = 240;

    /// <summary>Максимальная допустимая ширина окна, px.</summary>
    public const int MaxWidth = 7680;

    /// <summary>Максимальная допустимая высота окна, px.</summary>
    public const int MaxHeight = 4320;

    /// <summary>Поддерживаемые разрешения окна (4:3 и 16:9, от 640×480 до 4K).</summary>
    public static readonly IReadOnlyList<DisplayResolution> All = new[]
    {
        new DisplayResolution(640, 480),
        new DisplayResolution(800, 600),
        new DisplayResolution(1024, 768),
        new DisplayResolution(1280, 720),
        new DisplayResolution(1280, 960),
        new DisplayResolution(1366, 768),
        new DisplayResolution(1600, 900),
        new DisplayResolution(1920, 1080),
        new DisplayResolution(2560, 1440),
        new DisplayResolution(3840, 2160),
    };

    /// <summary>Индекс точного совпадения разрешения или −1, если такого нет в каталоге.</summary>
    /// <param name="width">Ширина, px.</param>
    /// <param name="height">Высота, px.</param>
    public static int IndexOf(int width, int height)
    {
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i].Width == width && All[i].Height == height)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Индекс ближайшего по площади разрешения (детерминированный, без тай-брейков по времени).</summary>
    /// <param name="width">Ширина, px.</param>
    /// <param name="height">Высота, px.</param>
    public static int NearestIndex(int width, int height)
    {
        long area = (long)width * height;
        int best = 0;
        long bestDelta = long.MaxValue;
        for (int i = 0; i < All.Count; i++)
        {
            long delta = Math.Abs((long)All[i].Width * All[i].Height - area);
            if (delta < bestDelta)
            {
                best = i;
                bestDelta = delta;
            }
        }

        return best;
    }

    /// <summary>Разрешение по индексу с зажимом в границы каталога.</summary>
    /// <param name="index">Индекс (может быть любым целым).</param>
    public static DisplayResolution Get(int index)
    {
        int clamped = Math.Clamp(index, 0, All.Count - 1);
        return All[clamped];
    }
}

/// <summary>
/// Пользовательские настройки экрана: режим окна, разрешение, режим/аспект растяжения,
/// пиксель-перфект масштаб, вертикальная синхронизация и масштаб интерфейса.
/// </summary>
/// <remarks>
/// <para>
/// Чистая модель без Godot: живёт аддитивной секцией <c>display</c> в <c>user://settings.json</c>
/// и покрыта unit-тестами. Применением к движку занимается UI-слой
/// (<c>DisplaySettingsApplier</c>), поэтому модель можно проверять без запуска игры.
/// </para>
/// <para>
/// Старые файлы хранили только <c>fullscreen: true|false</c>; <c>GameSettings.Fullscreen</c>
/// остаётся совместимым фасадом и переписывает <see cref="WindowMode"/>.
/// </para>
/// <para>
/// Размер окна — часть пользовательского выбора, а не только значение из каталога:
/// <see cref="CaptureWindowedSize"/> запоминает реальный размер оконного режима (перетаскивание
/// рамки, maximize средствами ОС), чтобы возврат в меню не откатывал окно к старому значению.
/// </para>
/// </remarks>
public sealed class DisplaySettings
{
    /// <summary>Текущая версия схемы JSON.</summary>
    public const int CurrentVersion = 1;

    /// <summary>Базовая ширина логического кадра PS1-интерфейса, px.</summary>
    public const int BaseWidth = 640;

    /// <summary>Базовая высота логического кадра PS1-интерфейса, px.</summary>
    public const int BaseHeight = 480;

    /// <summary>Ширина окна по умолчанию (ровно 2× базового кадра), px.</summary>
    public const int DefaultWindowWidth = 1280;

    /// <summary>Высота окна по умолчанию (ровно 2× базового кадра), px.</summary>
    public const int DefaultWindowHeight = 960;

    /// <summary>Минимальный масштаб интерфейса, %.</summary>
    public const int MinUiScale = 75;

    /// <summary>Максимальный масштаб интерфейса, %.</summary>
    public const int MaxUiScale = 200;

    /// <summary>Масштаб интерфейса по умолчанию, %.</summary>
    public const int DefaultUiScale = 100;

    /// <summary>Порядок переключения режимов окна в интерфейсе.</summary>
    public static readonly IReadOnlyList<DisplayWindowMode> WindowModeCycle = new[]
    {
        DisplayWindowMode.Windowed,
        DisplayWindowMode.Borderless,
        DisplayWindowMode.Fullscreen,
        DisplayWindowMode.ExclusiveFullscreen,
    };

    /// <summary>Порядок переключения режимов растяжения в интерфейсе.</summary>
    public static readonly IReadOnlyList<DisplayStretchMode> StretchModeCycle = new[]
    {
        DisplayStretchMode.CanvasItems,
        DisplayStretchMode.Viewport,
        DisplayStretchMode.Disabled,
    };

    /// <summary>Порядок переключения аспекта растяжения в интерфейсе.</summary>
    public static readonly IReadOnlyList<DisplayStretchAspect> AspectCycle = new[]
    {
        DisplayStretchAspect.Keep,
        DisplayStretchAspect.Expand,
        DisplayStretchAspect.KeepWidth,
        DisplayStretchAspect.KeepHeight,
        DisplayStretchAspect.Ignore,
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Версия схемы настроек экрана.</summary>
    public int Version { get; set; } = CurrentVersion;

    /// <summary>Режим окна (<see cref="DisplayWindowMode"/>).</summary>
    public DisplayWindowMode WindowMode { get; set; } = DisplayWindowMode.Windowed;

    /// <summary>Ширина окна в оконном режиме, px (зажимается в 320..7680).</summary>
    public int WindowWidth { get; set; } = DefaultWindowWidth;

    /// <summary>Высота окна в оконном режиме, px (зажимается в 240..4320).</summary>
    public int WindowHeight { get; set; } = DefaultWindowHeight;

    /// <summary>Режим растяжения содержимого (<see cref="DisplayStretchMode"/>).</summary>
    public DisplayStretchMode StretchMode { get; set; } = DisplayStretchMode.CanvasItems;

    /// <summary>Как вписывать кадр в окно (<see cref="DisplayStretchAspect"/>).</summary>
    public DisplayStretchAspect Aspect { get; set; } = DisplayStretchAspect.Keep;

    /// <summary>
    /// Пиксель-перфект масштаб: целые множители 640×480 и чёрные полосы вместо дробного
    /// размытия. Выключение разрешает дробный масштаб (плавнее, но текст мылится).
    /// </summary>
    public bool PixelPerfect { get; set; } = true;

    /// <summary>Включена ли вертикальная синхронизация.</summary>
    public bool VSync { get; set; } = true;

    /// <summary>Масштаб интерфейса, % (75..200; 100 — как задумано).</summary>
    public int UiScale { get; set; } = DefaultUiScale;

    /// <summary>true, если режим окна полноэкранный (обычный или эксклюзивный).</summary>
    [JsonIgnore]
    public bool IsFullscreen => WindowMode is DisplayWindowMode.Fullscreen or DisplayWindowMode.ExclusiveFullscreen;

    /// <summary>true, если окно без рамки на весь экран.</summary>
    [JsonIgnore]
    public bool IsBorderless => WindowMode == DisplayWindowMode.Borderless;

    /// <summary>true, если кадр занимает весь экран без сохранения пропорций.</summary>
    [JsonIgnore]
    public bool StretchesWithoutAspect => Aspect == DisplayStretchAspect.Ignore;

    /// <summary>Множитель масштаба интерфейса (0.75..2.0) для <c>content_scale_factor</c>.</summary>
    [JsonIgnore]
    public float ContentScaleFactor => Math.Clamp(UiScale, MinUiScale, MaxUiScale) / 100f;

    /// <summary>
    /// true, если все поля совпадают со значениями по умолчанию (версия схемы не учитывается).
    /// Нужно, чтобы отличить настоящий пользовательский выбор от случайного сброса в памяти.
    /// </summary>
    [JsonIgnore]
    public bool MatchesDefaults
        => WindowMode == DisplayWindowMode.Windowed
            && WindowWidth == DefaultWindowWidth
            && WindowHeight == DefaultWindowHeight
            && StretchMode == DisplayStretchMode.CanvasItems
            && Aspect == DisplayStretchAspect.Keep
            && PixelPerfect
            && VSync
            && UiScale == DefaultUiScale;

    /// <summary>
    /// Запоминает реальный размер окна в оконном режиме: перетаскивание рамки, maximize или
    /// изменение размера оконным менеджером. Полноэкранные режимы и минимизированное окно
    /// (нулевой/крошечный размер) игнорируются — иначе размер монитора затёр бы выбор игрока.
    /// </summary>
    /// <param name="width">Ширина окна, px (как сообщает движок).</param>
    /// <param name="height">Высота окна, px (как сообщает движок).</param>
    /// <returns><see langword="true"/>, если сохранённый размер изменился.</returns>
    public bool CaptureWindowedSize(int width, int height)
    {
        if (WindowMode != DisplayWindowMode.Windowed)
        {
            return false;
        }

        if (width < DisplayResolutions.MinWidth || height < DisplayResolutions.MinHeight)
        {
            return false;
        }

        int clampedWidth = Math.Clamp(width, DisplayResolutions.MinWidth, DisplayResolutions.MaxWidth);
        int clampedHeight = Math.Clamp(height, DisplayResolutions.MinHeight, DisplayResolutions.MaxHeight);
        if (clampedWidth == WindowWidth && clampedHeight == WindowHeight)
        {
            return false;
        }

        WindowWidth = clampedWidth;
        WindowHeight = clampedHeight;
        return true;
    }

    /// <summary>Возвращает глубокую копию настроек экрана.</summary>
    public DisplaySettings Clone() => new()
    {
        Version = Version,
        WindowMode = WindowMode,
        WindowWidth = WindowWidth,
        WindowHeight = WindowHeight,
        StretchMode = StretchMode,
        Aspect = Aspect,
        PixelPerfect = PixelPerfect,
        VSync = VSync,
        UiScale = UiScale,
    };

    /// <summary>Копирует все поля из других настроек экрана.</summary>
    /// <param name="other">Источник копирования.</param>
    public void CopyFrom(DisplaySettings other)
    {
        ArgumentNullException.ThrowIfNull(other);
        Version = other.Version;
        WindowMode = other.WindowMode;
        WindowWidth = other.WindowWidth;
        WindowHeight = other.WindowHeight;
        StretchMode = other.StretchMode;
        Aspect = other.Aspect;
        PixelPerfect = other.PixelPerfect;
        VSync = other.VSync;
        UiScale = other.UiScale;
    }

    /// <summary>
    /// Приводит значения к допустимым диапазонам: неизвестные enum/версия сбрасываются,
    /// размеры и масштаб интерфейса зажимаются, чтобы битый JSON не ломал запуск.
    /// </summary>
    public void Normalize()
    {
        Version = CurrentVersion;
        if (!Enum.IsDefined(WindowMode))
        {
            WindowMode = DisplayWindowMode.Windowed;
        }

        if (!Enum.IsDefined(StretchMode))
        {
            StretchMode = DisplayStretchMode.CanvasItems;
        }

        if (!Enum.IsDefined(Aspect))
        {
            Aspect = DisplayStretchAspect.Keep;
        }

        WindowWidth = Math.Clamp(WindowWidth, DisplayResolutions.MinWidth, DisplayResolutions.MaxWidth);
        WindowHeight = Math.Clamp(WindowHeight, DisplayResolutions.MinHeight, DisplayResolutions.MaxHeight);
        UiScale = Math.Clamp(UiScale, MinUiScale, MaxUiScale);
    }

    /// <summary>Следующий режим окна по кругу (шаг +1/−1).</summary>
    /// <param name="step">Шаг переключения.</param>
    public void CycleWindowMode(int step)
        => WindowMode = Cycle(WindowModeCycle, WindowMode, step, DisplayWindowMode.Windowed);

    /// <summary>Следующий режим растяжения по кругу.</summary>
    /// <param name="step">Шаг переключения.</param>
    public void CycleStretchMode(int step)
        => StretchMode = Cycle(StretchModeCycle, StretchMode, step, DisplayStretchMode.CanvasItems);

    /// <summary>Следующий аспект растяжения по кругу.</summary>
    /// <param name="step">Шаг переключения.</param>
    public void CycleAspect(int step)
        => Aspect = Cycle(AspectCycle, Aspect, step, DisplayStretchAspect.Keep);

    /// <summary>Следующее разрешение из каталога по кругу; текущее вне каталога — ближайшее.</summary>
    /// <param name="step">Шаг переключения (+1 — крупнее, −1 — мельче).</param>
    public void CycleResolution(int step)
    {
        int index = DisplayResolutions.IndexOf(WindowWidth, WindowHeight);
        if (index < 0)
        {
            index = DisplayResolutions.NearestIndex(WindowWidth, WindowHeight);
        }

        int count = DisplayResolutions.All.Count;
        index = ((index + step) % count + count) % count;
        DisplayResolution resolution = DisplayResolutions.All[index];
        WindowWidth = resolution.Width;
        WindowHeight = resolution.Height;
    }

    /// <summary>
    /// Переключает полноэкранный режим: из оконного или borderless состояния — в
    /// <see cref="DisplayWindowMode.Fullscreen"/>, из любого полноэкранного — обратно в
    /// <see cref="DisplayWindowMode.Windowed"/>.
    /// </summary>
    public void ToggleFullscreen()
    {
        bool active = IsFullscreen || IsBorderless;
        WindowMode = active ? DisplayWindowMode.Windowed : DisplayWindowMode.Fullscreen;
        Normalize();
    }

    /// <summary>Сериализует настройки экрана в отформатированный JSON (camelCase, инвариантная культура).</summary>
    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    /// <summary>Разбирает JSON настроек экрана; при ошибке возвращает false и настройки по умолчанию.</summary>
    /// <remarks>
    /// Разбор терпимый: строки вместо чисел, имена enum вместо номеров и прочие вольности
    /// читаются, а диапазоны зажимает <see cref="Normalize"/>. Логика — в
    /// <see cref="DisplaySettingsMigration"/>, чтобы то же спасение работало внутри <c>settings.json</c>.
    /// </remarks>
    /// <param name="json">Текст JSON.</param>
    /// <param name="settings">Результат (нормализованный) либо новые настройки при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out DisplaySettings settings)
        => DisplaySettingsMigration.TryFromDisplayJson(json, out settings);

    private static TEnum Cycle<TEnum>(IReadOnlyList<TEnum> cycle, TEnum current, int step, TEnum fallback)
        where TEnum : struct, Enum
    {
        int index = -1;
        for (int i = 0; i < cycle.Count; i++)
        {
            if (EqualityComparer<TEnum>.Default.Equals(cycle[i], current))
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            for (int i = 0; i < cycle.Count; i++)
            {
                if (EqualityComparer<TEnum>.Default.Equals(cycle[i], fallback))
                {
                    index = i;
                    break;
                }
            }
        }

        int count = cycle.Count;
        index = ((index + step) % count + count) % count;
        return cycle[index];
    }
}