using System;

namespace DarkSpace.Core.UI;

/// <summary>Визуальный фильтр фоторежима (применяется экранным шейдером без внешних ассетов).</summary>
public enum PhotoFilter
{
    /// <summary>Без фильтра: чистый кадр игры.</summary>
    Normal = 0,

    /// <summary>Пикселизация, квантование цвета и дизеринг в духе PS1.</summary>
    Ps1 = 1,

    /// <summary>Чёрно-белый кадр с лёгким холодным оттенком.</summary>
    Mono = 2,

    /// <summary>Тёплая сепия.</summary>
    Sepia = 3,

    /// <summary>Скан-линии и лёгкий CRT-сдвиг каналов.</summary>
    Crt = 4,
}

/// <summary>Точка съёмки фоторежима.</summary>
public enum PhotoCameraView
{
    /// <summary>Вид из кабины: свободный обзор из текущей позиции глаза.</summary>
    Cockpit = 0,

    /// <summary>Внешний вид: орбита камеры вокруг процедурной модели корабля.</summary>
    External = 1,
}

/// <summary>Именованные константы и каталог фильтров фоторежима (без Godot-типов).</summary>
public static class PhotoModeCatalog
{
    /// <summary>Минимальный вертикальный FOV фоторежима (максимальное приближение).</summary>
    public const float MinFov = 20.0f;

    /// <summary>Максимальный вертикальный FOV фоторежима (максимальный обзор).</summary>
    public const float MaxFov = 110.0f;

    /// <summary>FOV по умолчанию, если камера ещё не отдала текущее значение.</summary>
    public const float DefaultFov = 78.0f;

    /// <summary>Предел наклона камеры по тангажу, радианы (80°).</summary>
    public const float MaxPitchRadians = 1.3962634f;

    /// <summary>Чувствительность мыши: радиан на пиксель относительного движения.</summary>
    public const float MouseSensitivity = 0.0028f;

    /// <summary>Скорость обзора клавишами/стиком, радиан в секунду.</summary>
    public const float LookSpeedRadiansPerSecond = 1.9f;

    /// <summary>Скорость сглаживания обзора (чем больше — тем быстрее догоняет цель).</summary>
    public const float LookSmoothing = 16.0f;

    /// <summary>Множитель FOV на один шаг колеса/кнопки зума (внутрь — меньше FOV).</summary>
    public const float ZoomStepFactor = 0.88f;

    /// <summary>Скорость изменения FOV триггерами/клавишами зума, градусов в секунду.</summary>
    public const float ZoomDegreesPerSecond = 42.0f;

    /// <summary>Скорость сглаживания FOV.</summary>
    public const float FovSmoothing = 12.0f;

    /// <summary>Длительность вспышки подтверждения скриншота, секунды.</summary>
    public const float FlashSeconds = 0.32f;

    /// <summary>Длительность показа сообщения о скриншоте, секунды.</summary>
    public const float ToastSeconds = 2.8f;

    /// <summary>Папка для скриншотов в пользовательских данных Godot.</summary>
    public const string ScreenshotDirectory = "user://screenshots";

    /// <summary>Префикс имени файла скриншота.</summary>
    public const string ScreenshotPrefix = "darkspace";

    /// <summary>Расширение файлов скриншотов.</summary>
    public const string ScreenshotExtension = ".png";

    /// <summary>Число фильтров в каталоге.</summary>
    public static int FilterCount => Enum.GetValues<PhotoFilter>().Length;

    /// <summary>Возвращает фильтр по индексу с заворачиванием в диапазон каталога.</summary>
    /// <param name="index">Индекс фильтра (может быть отрицательным).</param>
    public static PhotoFilter FilterAt(int index)
    {
        int count = FilterCount;
        int wrapped = ((index % count) + count) % count;
        return (PhotoFilter)wrapped;
    }

    /// <summary>Переключает фильтр на <paramref name="step"/> позиций по кругу.</summary>
    /// <param name="current">Текущий фильтр.</param>
    /// <param name="step">Шаг переключения (1 — следующий, −1 — предыдущий).</param>
    public static PhotoFilter CycleFilter(PhotoFilter current, int step)
        => FilterAt((int)current + step);

    /// <summary>Русское название фильтра для панели подсказок.</summary>
    /// <param name="filter">Фильтр.</param>
    public static string FilterTitle(PhotoFilter filter) => filter switch
    {
        PhotoFilter.Normal => "ОБЫЧНЫЙ",
        PhotoFilter.Ps1 => "PS1",
        PhotoFilter.Mono => "Ч/Б",
        PhotoFilter.Sepia => "СЕПИЯ",
        PhotoFilter.Crt => "CRT",
        _ => "ОБЫЧНЫЙ",
    };

    /// <summary>Название точки съёмки для панели подсказок.</summary>
    /// <param name="view">Точка съёмки.</param>
    public static string ViewTitle(PhotoCameraView view) => view == PhotoCameraView.External ? "ВНЕШНИЙ" : "КАБИНА";

    /// <summary>
    /// Строит безопасное уникальное имя файла скриншота: <c>darkspace_&lt;метка&gt;.png</c>,
    /// при совпадении добавляет суффикс <c>_2</c>, <c>_3</c> и так далее.
    /// </summary>
    /// <param name="timestamp">Метка даты/времени от UI-слоя (ядро не читает системные часы).</param>
    /// <param name="exists">Проверка занятости имени; <see langword="null"/> — имя считается свободным.</param>
    /// <returns>Имя файла без пути.</returns>
    public static string BuildScreenshotFileName(string? timestamp, Func<string, bool>? exists = null)
    {
        string safe = SanitizeTimestamp(timestamp);
        string stem = $"{ScreenshotPrefix}_{safe}";
        string candidate = stem + ScreenshotExtension;
        int suffix = 2;
        while (exists is not null && exists(candidate))
        {
            candidate = $"{stem}_{suffix}{ScreenshotExtension}";
            suffix++;
            if (suffix > 9999)
            {
                break;
            }
        }

        return candidate;
    }

    private static string SanitizeTimestamp(string? timestamp)
    {
        if (string.IsNullOrWhiteSpace(timestamp))
        {
            return "shot";
        }

        Span<char> buffer = stackalloc char[timestamp.Length];
        int length = 0;
        foreach (char ch in timestamp)
        {
            if (char.IsLetterOrDigit(ch) || ch is '_' or '-')
            {
                buffer[length++] = ch;
            }
            else if (ch is ' ' or ':' or '.')
            {
                buffer[length++] = '_';
            }

            if (length >= 64)
            {
                break;
            }
        }

        return length == 0 ? "shot" : new string(buffer[..length]);
    }
}

/// <summary>
/// Чистая детерминированная модель фоторежима: свободный обзор (yaw/pitch с плавным
/// сглаживанием), зум/FOV, фильтр, видимость панели/сетки, точка съёмки, вспышка и
/// сообщение о скриншоте. Без Godot-типов и системного времени — пригодна для unit-тестов.
/// </summary>
public sealed class PhotoModeModel
{
    private float _toastRemaining;

    /// <summary>Открыт ли фоторежим.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Продолжается ли симуляция в сети (текст панели и семантика заморозки).</summary>
    public bool Networked { get; private set; }

    /// <summary>Текущий угол обзора по горизонтали (yaw), радианы; положительный — вправо.</summary>
    public float Yaw { get; private set; }

    /// <summary>Текущий угол обзора по вертикали (pitch), радианы; положительный — вверх.</summary>
    public float Pitch { get; private set; }

    /// <summary>Целевой yaw (к нему плавно подтягивается <see cref="Yaw"/>).</summary>
    public float TargetYaw { get; private set; }

    /// <summary>Целевой pitch (к нему плавно подтягивается <see cref="Pitch"/>).</summary>
    public float TargetPitch { get; private set; }

    /// <summary>Текущий вертикальный FOV, градусы.</summary>
    public float Fov { get; private set; } = PhotoModeCatalog.DefaultFov;

    /// <summary>Целевой FOV, градусы.</summary>
    public float TargetFov { get; private set; } = PhotoModeCatalog.DefaultFov;

    /// <summary>Базовый FOV, с которого открылся фоторежим (для сброса/подсказки).</summary>
    public float BaseFov { get; private set; } = PhotoModeCatalog.DefaultFov;

    /// <summary>Активный фильтр.</summary>
    public PhotoFilter Filter { get; private set; } = PhotoFilter.Normal;

    /// <summary>Точка съёмки (кабина/внешний вид).</summary>
    public PhotoCameraView CameraView { get; private set; } = PhotoCameraView.Cockpit;

    /// <summary>Показана ли минимальная PS1-панель подсказок (H скрывает для чистого кадра).</summary>
    public bool ShowPanel { get; private set; } = true;

    /// <summary>Показана ли сетка третей (правило третей).</summary>
    public bool ShowGrid { get; private set; }

    /// <summary>Сила вспышки подтверждения 0..1.</summary>
    public float Flash { get; private set; }

    /// <summary>Текст последнего сообщения о скриншоте (пусто, если не показывается).</summary>
    public string ToastText { get; private set; } = string.Empty;

    /// <summary>Успешно ли завершился последний скриншот.</summary>
    public bool ToastSuccess { get; private set; }

    /// <summary>Показывается ли сейчас сообщение о скриншоте.</summary>
    public bool ToastVisible => _toastRemaining > 0f && ToastText.Length > 0;

    /// <summary>Оставшееся время сообщения 0..1 (для затухания отрисовки).</summary>
    public float ToastRemaining01 => Math.Clamp(_toastRemaining / PhotoModeCatalog.ToastSeconds, 0f, 1f);

    /// <summary>
    /// Открывает фоторежим: сбрасывает обзор, сетку, вспышку и сообщение, ставит FOV из камеры.
    /// Выбранный ранее фильтр сохраняется.
    /// </summary>
    /// <param name="initialFov">Текущий FOV камеры (градусы); некорректное значение заменяется дефолтом.</param>
    /// <param name="networked">Продолжается ли симуляция (сетевой полёт).</param>
    public void Open(float initialFov, bool networked = false)
    {
        IsOpen = true;
        Networked = networked;
        Yaw = 0f;
        Pitch = 0f;
        TargetYaw = 0f;
        TargetPitch = 0f;
        BaseFov = ClampFov(initialFov);
        Fov = BaseFov;
        TargetFov = BaseFov;
        CameraView = PhotoCameraView.Cockpit;
        ShowPanel = true;
        ShowGrid = false;
        Flash = 0f;
        ClearToast();
    }

    /// <summary>Закрывает фоторежим и сбрасывает временные эффекты (фильтр запоминается).</summary>
    public void Close()
    {
        IsOpen = false;
        Yaw = 0f;
        Pitch = 0f;
        TargetYaw = 0f;
        TargetPitch = 0f;
        CameraView = PhotoCameraView.Cockpit;
        ShowPanel = true;
        ShowGrid = false;
        Flash = 0f;
        ClearToast();
    }

    /// <summary>Добавляет относительное движение мыши (пиксели): вправо — yaw+, вниз — pitch−.</summary>
    /// <param name="deltaX">Смещение по X (вправо &gt; 0).</param>
    /// <param name="deltaY">Смещение по Y (вниз &gt; 0).</param>
    /// <param name="sensitivity">Множитель чувствительности (1 по умолчанию).</param>
    public void AddLookDelta(float deltaX, float deltaY, float sensitivity = 1f)
    {
        if (!IsOpen || !float.IsFinite(deltaX) || !float.IsFinite(deltaY) || !float.IsFinite(sensitivity))
        {
            return;
        }

        float scale = PhotoModeCatalog.MouseSensitivity * Math.Clamp(sensitivity, 0.1f, 4f);
        SetLookTarget(TargetYaw + (deltaX * scale), TargetPitch - (deltaY * scale));
    }

    /// <summary>
    /// Добавляет ввод обзора от клавиш/стика: <paramref name="x"/> вправо &gt; 0,
    /// <paramref name="y"/> вниз &gt; 0 (экранные координаты).
    /// </summary>
    /// <param name="x">Горизонтальная ось −1..1.</param>
    /// <param name="y">Вертикальная ось −1..1 (вниз положительно).</param>
    /// <param name="deltaSeconds">Шаг времени, секунды.</param>
    public void ApplyLookAxis(float x, float y, float deltaSeconds)
    {
        if (!IsOpen || !float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(deltaSeconds) || deltaSeconds <= 0f)
        {
            return;
        }

        float step = PhotoModeCatalog.LookSpeedRadiansPerSecond * MathF.Min(deltaSeconds, 0.1f);
        SetLookTarget(TargetYaw + (Math.Clamp(x, -1f, 1f) * step), TargetPitch - (Math.Clamp(y, -1f, 1f) * step));
    }

    /// <summary>Задаёт целевые углы обзора с ограничением pitch и заворачиванием yaw.</summary>
    /// <param name="yaw">Целевой yaw, радианы.</param>
    /// <param name="pitch">Целевой pitch, радианы.</param>
    public void SetLookTarget(float yaw, float pitch)
    {
        if (!IsOpen || !float.IsFinite(yaw) || !float.IsFinite(pitch))
        {
            return;
        }

        TargetYaw = WrapAngle(yaw);
        TargetPitch = Math.Clamp(pitch, -PhotoModeCatalog.MaxPitchRadians, PhotoModeCatalog.MaxPitchRadians);
    }

    /// <summary>Мгновенно ставит обзор в ноль (сброс взгляда).</summary>
    public void ResetLook()
    {
        Yaw = 0f;
        Pitch = 0f;
        TargetYaw = 0f;
        TargetPitch = 0f;
    }

    /// <summary>Зум колесом/ступенями: положительные шаги приближают кадр (FOV меньше).</summary>
    /// <param name="steps">Число шагов колеса (может быть отрицательным).</param>
    public void ZoomBySteps(int steps)
    {
        if (!IsOpen || steps == 0)
        {
            return;
        }

        float factor = MathF.Pow(PhotoModeCatalog.ZoomStepFactor, steps);
        TargetFov = ClampFov(TargetFov * factor);
    }

    /// <summary>Плавный зум триггерами/клавишами: положительное направление приближает.</summary>
    /// <param name="direction">Направление −1..1 (вперёд = приближение).</param>
    /// <param name="deltaSeconds">Шаг времени, секунды.</param>
    public void AdjustZoom(float direction, float deltaSeconds)
    {
        if (!IsOpen || !float.IsFinite(direction) || !float.IsFinite(deltaSeconds) || deltaSeconds <= 0f)
        {
            return;
        }

        float delta = Math.Clamp(direction, -1f, 1f) * PhotoModeCatalog.ZoomDegreesPerSecond * MathF.Min(deltaSeconds, 0.1f);
        TargetFov = ClampFov(TargetFov - delta);
    }

    /// <summary>Переключает фильтр по кругу.</summary>
    /// <param name="step">Шаг (1 — следующий, −1 — предыдущий).</param>
    public void CycleFilter(int step = 1)
    {
        if (!IsOpen)
        {
            return;
        }

        Filter = PhotoModeCatalog.CycleFilter(Filter, step);
    }

    /// <summary>Выбирает фильтр напрямую (некорректное значение игнорируется).</summary>
    /// <param name="filter">Фильтр из каталога.</param>
    public void SetFilter(PhotoFilter filter)
    {
        if (!IsOpen || !Enum.IsDefined(filter))
        {
            return;
        }

        Filter = filter;
    }

    /// <summary>Переключает видимость минимальной панели подсказок.</summary>
    public void TogglePanel()
    {
        if (IsOpen)
        {
            ShowPanel = !ShowPanel;
        }
    }

    /// <summary>Переключает сетку третей.</summary>
    public void ToggleGrid()
    {
        if (IsOpen)
        {
            ShowGrid = !ShowGrid;
        }
    }

    /// <summary>Переключает точку съёмки «кабина/внешний»; обзор сбрасывается в ноль.</summary>
    public void ToggleCameraView()
    {
        if (!IsOpen)
        {
            return;
        }

        CameraView = CameraView == PhotoCameraView.Cockpit ? PhotoCameraView.External : PhotoCameraView.Cockpit;
        ResetLook();
    }

    /// <summary>Показывает вспышку и сообщение о результате скриншота.</summary>
    /// <param name="success">Сохранён ли файл.</param>
    /// <param name="text">Текст сообщения для панели.</param>
    public void ShowResult(bool success, string? text)
    {
        ToastText = string.IsNullOrWhiteSpace(text) ? (success ? "СКРИНШОТ СОХРАНЁН" : "НЕ УДАЛОСЬ СОХРАНИТЬ СКРИНШОТ") : text.Trim();
        ToastSuccess = success;
        _toastRemaining = PhotoModeCatalog.ToastSeconds;
        Flash = success ? 1f : 0f;
    }

    /// <summary>Сбрасывает сообщение и вспышку.</summary>
    public void ClearToast()
    {
        ToastText = string.Empty;
        ToastSuccess = false;
        _toastRemaining = 0f;
    }

    /// <summary>
    /// Продвигает модель на <paramref name="deltaSeconds"/>: плавно подтягивает обзор и FOV
    /// к целевым значениям, гасит вспышку и сообщение. Детерминирована при одинаковых входах.
    /// </summary>
    /// <param name="deltaSeconds">Шаг времени, секунды; отрицательные/NaN трактуются как 0.</param>
    public void Advance(float deltaSeconds)
    {
        float dt = float.IsFinite(deltaSeconds) && deltaSeconds > 0f ? deltaSeconds : 0f;

        float lookAlpha = 1f - MathF.Exp(-PhotoModeCatalog.LookSmoothing * dt);
        Yaw = WrapAngle(Yaw + (ShortestDelta(Yaw, TargetYaw) * lookAlpha));
        Pitch += (TargetPitch - Pitch) * lookAlpha;
        if (MathF.Abs(ShortestDelta(Yaw, TargetYaw)) < 1e-4f)
        {
            Yaw = TargetYaw;
        }

        if (MathF.Abs(TargetPitch - Pitch) < 1e-4f)
        {
            Pitch = TargetPitch;
        }

        float fovAlpha = 1f - MathF.Exp(-PhotoModeCatalog.FovSmoothing * dt);
        Fov += (TargetFov - Fov) * fovAlpha;
        if (MathF.Abs(TargetFov - Fov) < 0.01f)
        {
            Fov = TargetFov;
        }

        if (Flash > 0f)
        {
            Flash = MathF.Max(0f, Flash - (dt / PhotoModeCatalog.FlashSeconds));
        }

        if (_toastRemaining > 0f)
        {
            _toastRemaining = MathF.Max(0f, _toastRemaining - dt);
            if (_toastRemaining <= 0f)
            {
                ClearToast();
            }
        }
    }

    private static float ClampFov(float fov)
        => float.IsFinite(fov) ? Math.Clamp(fov, PhotoModeCatalog.MinFov, PhotoModeCatalog.MaxFov) : PhotoModeCatalog.DefaultFov;

    private static float WrapAngle(float angle)
    {
        const float pi = MathF.PI;
        const float tau = MathF.PI * 2f;
        float wrapped = (angle + pi) % tau;
        if (wrapped < 0f)
        {
            wrapped += tau;
        }

        return wrapped - pi;
    }

    private static float ShortestDelta(float from, float to) => WrapAngle(to - from);
}
