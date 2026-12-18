using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Input;
using DarkSpace.Core.UI;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Пользовательские настройки игры (экран, звук, графика меню, PS1-постобработка и визуальные
/// эффекты, управление, качество мира, озвучка, режим СДВГ, HUD, музыкальный проигрыватель) с
/// культурно-независимой JSON-сериализацией (файл <c>user://settings.json</c>).
/// </summary>
/// <remarks>
/// Чистая модель без Godot: IO выполняет <c>SettingsStore</c> в UI-слое, а unit-тесты
/// проверяют округление, клампы и round-trip JSON.
/// </remarks>
public sealed class GameSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Включено ли вращение планеты на фоне меню.</summary>
    public bool SpinEnabled { get; set; } = true;

    /// <summary>Включены ли звёзды на фоне меню.</summary>
    public bool StarsEnabled { get; set; } = true;

    /// <summary>Включён ли PS1-постэффект (<c>Ps1Overlay</c>).</summary>
    public bool Ps1Enabled { get; set; } = true;

    /// <summary>
    /// Совместимый фасад старого поля <c>fullscreen</c>: <see langword="true"/> соответствует
    /// <see cref="DisplayWindowMode.Fullscreen"/>, <see langword="false"/> — оконному режиму.
    /// Полные настройки экрана живут в <see cref="Display"/>.
    /// </summary>
    /// <remarks>
    /// Поле объявлено раньше <see cref="Display"/>, поэтому в JSON <c>fullscreen</c> идёт первым:
    /// старые файлы без секции <c>display</c> мигрируют через сеттер, а новые значения секции
    /// применяются следом и имеют приоритет.
    /// </remarks>
    public bool Fullscreen
    {
        get => Display is not null
            && Display.WindowMode is DisplayWindowMode.Fullscreen or DisplayWindowMode.ExclusiveFullscreen;
        set
        {
            Display ??= new DisplaySettings();
            Display.WindowMode = value ? DisplayWindowMode.Fullscreen : DisplayWindowMode.Windowed;
        }
    }

    /// <summary>
    /// Настройки экрана: режим окна (окно/borderless/полный экран), разрешение, режим и аспект
    /// растяжения 640×480, пиксель-перфект масштаб, VSync и масштаб интерфейса. Старый
    /// <c>settings.json</c> без секции <c>display</c> получает значения по умолчанию.
    /// </summary>
    public DisplaySettings Display { get; set; } = new();

    /// <summary>Общая громкость (0..1), по умолчанию 0.85.</summary>
    public float MasterVolume { get; set; } = AudioMixMath.DefaultMasterVolume;

    /// <summary>Громкость музыки/меню (0..1), по умолчанию 0.65.</summary>
    public float MusicVolume { get; set; } = AudioMixMath.DefaultMusicVolume;

    /// <summary>Громкость эмбиента (0..1), по умолчанию 0.70.</summary>
    public float AmbienceVolume { get; set; } = AudioMixMath.DefaultAmbienceVolume;

    /// <summary>Громкость эффектов/портала (0..1), по умолчанию 0.85.</summary>
    public float EffectsVolume { get; set; } = AudioMixMath.DefaultEffectsVolume;

    /// <summary>Громкость интерфейса (0..1), по умолчанию 0.80.</summary>
    public float UiVolume { get; set; } = AudioMixMath.DefaultUiVolume;

    /// <summary>Глобальное «молчание» (Mute).</summary>
    public bool Muted { get; set; }

    /// <summary>Включены ли редкие космические плазменные события (вистлер/хор/треск).</summary>
    public bool SpacePlasma { get; set; } = true;

    private MusicSettings? _music;

    /// <summary>
    /// Встроенный музыкальный проигрыватель: включён ли он, выбранный трек, play/pause,
    /// авто-выбор по контексту и кроссфейд. Старый <c>settings.json</c> без секции <c>music</c>
    /// получает дефолты (проигрыватель включён, играет трек меню).
    /// </summary>
    public MusicSettings Music
    {
        get => _music ??= new MusicSettings();
        set => _music = value;
    }

    /// <summary>
    /// Ключ звукового профиля (<see cref="SoundProfileCatalog"/>): <c>classic</c>, <c>retro</c>,
    /// <c>8bit</c>, <c>quiet</c> либо секретный <c>secretTts</c> («все звуки — TTS-буквы»).
    /// </summary>
    /// <remarks>
    /// В JSON пишется строкой, а не числом enum: файл остаётся читаемым и правка ключа вручную
    /// включает профиль без читов. Старый <c>settings.json</c> без поля получает «Классику»,
    /// неизвестное значение нормализуется в <c>classic</c>.
    /// </remarks>
    public string SoundProfile { get; set; } = SoundProfileCatalog.DefaultKey;

    /// <summary>
    /// «Режим СДВГ» — отключаемое ведение за ручки (подсказки «куда идти / куда лететь»,
    /// стрелки и следующий шаг в хабе и полёте). По умолчанию включён; старые <c>settings.json</c>
    /// без поля получают <see langword="true"/>.
    /// </summary>
    public bool AdhdMode { get; set; } = true;

    /// <summary>Настройки управления (чувствительность, мёртвые зоны, подсказки, вибрация, удержание).</summary>
    public ControlsSettings Controls { get; set; } = new();

    /// <summary>
    /// Настройки качества мира и генерации (пресет, скорость генерации, Land LOD, детализация
    /// объектов/атмосфер/террейна, лимиты). Старый <c>settings.json</c> без секции даёт Auto-пресет.
    /// </summary>
    public WorldQualitySettings WorldQuality { get; set; } = new();

    /// <summary>
    /// Озвучка бортового компьютера и субтитры: режим (системный/процедурный/инопланетный),
    /// язык, голос, громкость, скорость/высота, «только важное». Старый <c>settings.json</c>
    /// без секции получает дефолты (озвучка включена, процедурный режим).
    /// </summary>
    public TtsSettings Tts { get; set; } = new();

    /// <summary>
    /// Визуальные эффекты, экран и интерфейс: независимые PS1-переключатели (дизеринг, палитра,
    /// скан-линии, Z-глубина, дрожание вершин, фильтрация текстур, изгиб CRT/экрана, виньетка),
    /// пост-эффекты, камера (тряска/вспышки/виньетка урона), FOV, сглаживание, vsync, масштаб HUD
    /// и фон субтитров. Старый <c>settings.json</c> без секции получает дефолты, совпадающие
    /// с прежним видом игры.
    /// </summary>
    public VisualEffectsSettings VisualEffects { get; set; } = new();

    private HudSettings? _hud;

    /// <summary>
    /// Настройки HUD: минимальный режим «одна строка», авто-скрытие ambient-подсказок и чата,
    /// выключатели трекера заданий, карточки станции, новостей/бегущей строки, прозрачность и
    /// масштаб. Старый <c>settings.json</c> без секции <c>hud</c> получает дефолты, а прежний
    /// масштаб HUD из <see cref="VisualEffects"/> переносится один раз.
    /// </summary>
    /// <remarks>
    /// Внутреннее поле <see langword="null"/> означает «секции в файле не было»: только так можно
    /// отличить старый файл от нового с дефолтными значениями и выполнить миграцию масштаба.
    /// </remarks>
    public HudSettings Hud
    {
        get => _hud ??= new HudSettings();
        set => _hud = value;
    }

    /// <summary>
    /// Настройки экранного тач-оверлея (масштаб, прозрачность, мёртвая зона, левая рука, видимость
    /// кнопок). <see langword="null"/> — секция <c>touchControls</c> в файле отсутствует, и оверлей
    /// берёт авто-значение по платформе: на тач-устройстве включён, на ПК выключен. Как только
    /// пользователь трогает переключатель, секция появляется и хранит его выбор.
    /// </summary>
    public TouchControlsSettings? TouchControls { get; set; }

    /// <summary>Возвращает копию настроек.</summary>
    public GameSettings Clone() => new()
    {
        SpinEnabled = SpinEnabled,
        StarsEnabled = StarsEnabled,
        Ps1Enabled = Ps1Enabled,
        Display = Display?.Clone() ?? new DisplaySettings(),
        MasterVolume = MasterVolume,
        MusicVolume = MusicVolume,
        AmbienceVolume = AmbienceVolume,
        EffectsVolume = EffectsVolume,
        UiVolume = UiVolume,
        Muted = Muted,
        SpacePlasma = SpacePlasma,
Music = _music?.Clone() ?? new MusicSettings(),
        SoundProfile = SoundProfile,
        AdhdMode = AdhdMode,
        Controls = Controls?.Clone() ?? new ControlsSettings(),
        WorldQuality = WorldQuality?.Clone() ?? new WorldQualitySettings(),
        Tts = Tts?.Clone() ?? new TtsSettings(),
        VisualEffects = VisualEffects?.Clone() ?? new VisualEffectsSettings(),
        Hud = _hud?.Clone() ?? new HudSettings(),
        TouchControls = TouchControls?.Clone(),
    };

    /// <summary>Приводит все значения к допустимым диапазонам (NaN/∞ заменяются дефолтами).</summary>
    public void Normalize()
    {
        MasterVolume = ClampVolume(MasterVolume, AudioMixMath.DefaultMasterVolume);
        MusicVolume = ClampVolume(MusicVolume, AudioMixMath.DefaultMusicVolume);
        AmbienceVolume = ClampVolume(AmbienceVolume, AudioMixMath.DefaultAmbienceVolume);
        EffectsVolume = ClampVolume(EffectsVolume, AudioMixMath.DefaultEffectsVolume);
        UiVolume = ClampVolume(UiVolume, AudioMixMath.DefaultUiVolume);
        Music.Normalize();
        Display ??= new DisplaySettings();
        Display.Normalize();
        Controls ??= new ControlsSettings();
        Controls.Normalize();
        WorldQuality ??= new WorldQualitySettings();
        WorldQuality.Normalize();
        SoundProfile = SoundProfileCatalog.Canonicalize(SoundProfile);
        Tts ??= new TtsSettings();
        Tts.Normalize();
        VisualEffects ??= new VisualEffectsSettings();
        VisualEffects.Normalize();
        Hud.Normalize();

        // Обратная совместимость: секция эффектов по-прежнему выставляет масштаб в движок,
        // поэтому хранит зеркало значения раздела HUD (один источник истины — Hud.ScalePercent).
        VisualEffects.HudScalePercent = Hud.ScalePercent;
        TouchControls?.Normalize();
    }

    /// <summary>Громкость указанной группы (0..1).</summary>
    /// <param name="group">Группа громкости.</param>
    public float GetVolume(AudioGroup group) => group switch
    {
        AudioGroup.Master => MasterVolume,
        AudioGroup.Music => MusicVolume,
        AudioGroup.Ambience => AmbienceVolume,
        AudioGroup.Effects => EffectsVolume,
        AudioGroup.Ui => UiVolume,
        _ => MasterVolume,
    };

    /// <summary>Устанавливает громкость группы с клампом в [0; 1].</summary>
    /// <param name="group">Группа громкости.</param>
    /// <param name="value">Новое значение.</param>
    public void SetVolume(AudioGroup group, float value)
    {
        float fallback = AudioMixMath.DefaultVolume(group);
        float clamped = ClampVolume(value, fallback);
        switch (group)
        {
            case AudioGroup.Master:
                MasterVolume = clamped;
                break;
            case AudioGroup.Music:
                MusicVolume = clamped;
                break;
            case AudioGroup.Ambience:
                AmbienceVolume = clamped;
                break;
            case AudioGroup.Effects:
                EffectsVolume = clamped;
                break;
            case AudioGroup.Ui:
                UiVolume = clamped;
                break;
        }
    }

    /// <summary>Сериализует настройки в отформатированный JSON (camelCase, инвариантная культура).</summary>
    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    /// <summary>Разбирает JSON настроек; при ошибке возвращает false и настройки по умолчанию.</summary>
    /// <remarks>
    /// Даже если файл повреждён (например, строка вместо числа в громкости), секция
    /// <c>display</c> восстанавливается отдельно терпимым разбором
    /// <see cref="DisplaySettingsMigration"/>: иначе одно битое поле сбрасывало бы окно
    /// на дефолты при каждом запуске.
    /// </remarks>
    /// <param name="json">Текст JSON.</param>
    /// <param name="settings">Результат (нормализованный) либо новые настройки по умолчанию при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран целиком.</returns>
    public static bool TryFromJson(string? json, out GameSettings settings)
    {
        settings = new GameSettings();
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            GameSettings? parsed = JsonSerializer.Deserialize<GameSettings>(json, JsonOptions);
            if (parsed == null)
            {
                settings = CreateWithSalvagedDisplay(json);
                return false;
            }

            // Миграция: старый файл не имел секции hud, а масштаб HUD хранил в visualEffects.
            // Запоминаем его до Normalize (тот зеркалит значение раздела HUD в секцию эффектов).
            bool hadHudSection = parsed._hud is not null;
            int legacyHudScale = parsed.VisualEffects is { } visualEffects
                ? visualEffects.HudScalePercent
                : HudSettings.DefaultScalePercent;
            parsed.Normalize();
            if (!hadHudSection)
            {
                HudSettings hud = parsed.Hud;
                hud.ScalePercent = legacyHudScale;
                hud.Normalize();
                if (parsed.VisualEffects is { } normalizedEffects)
                {
                    normalizedEffects.HudScalePercent = hud.ScalePercent;
                }
            }

            settings = parsed;
            return true;
        }
        catch (JsonException)
        {
            settings = CreateWithSalvagedDisplay(json);
            return false;
        }
        catch (NotSupportedException)
        {
            settings = CreateWithSalvagedDisplay(json);
            return false;
        }
    }

    private static GameSettings CreateWithSalvagedDisplay(string json)
    {
        var settings = new GameSettings
        {
            Display = DisplaySettingsMigration.FromSettingsJson(json),
        };
        settings.Normalize();
        return settings;
    }

    private static float ClampVolume(float value, float fallback)
    {
        if (!float.IsFinite(value))
        {
            return fallback;
        }

        return Math.Clamp(value, 0f, 1f);
    }
}
