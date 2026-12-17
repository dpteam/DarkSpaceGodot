using System;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Audio.Tts;
using DarkSpace.Core.Utils;
using DarkSpace.UI.Menus;
using Godot;

namespace DarkSpace.Gameplay.Audio;

/// <summary>
/// Тестовый «болтун» для вкладки «ГОЛОС» (кнопка <c>ЗАБОЛТАЙ</c> / <c>ЗАТКНИСЬ</c>):
/// периодически произносит короткие фразы-заполнители, фразы Маркова и случайные
/// наборы игровых слов с небольшими паузами, используя текущие настройки голоса
/// (режим, язык, голос, скорость, высота, громкость). Работает в главном меню и паузе,
/// где нет сцены полёта, поэтому содержит собственный экземпляр <see cref="TtsService"/>.
/// </summary>
/// <remarks>
/// Громкость теста приглушена (<see cref="ChatterVolumeScale"/>) относительно обычной
/// озвучки; субтитры не показываются. Голосовые настройки опрашиваются каждый кадр:
/// при смене режима/языка/голоса текущая реплика останавливается и следующая звучит
/// уже новым голосом. Глобальный выключатель озвучки игнорируется — это явный тест.
/// </remarks>
public partial class TtsChatterBox : Node
{
    /// <summary>Множитель громкости тестовой болтовни относительно настроек голоса.</summary>
    public const float ChatterVolumeScale = 0.6f;

    /// <summary>Задержка перед первой/следующей репликой после запуска или смены голоса, с.</summary>
    public const double StartDelaySeconds = 0.18;

    private const double RouteChangeDelaySeconds = 0.12;
    private const ulong ChatterSeedRoot = 0x4348415454455200UL; // "CHATTER" + NUL
    private const ulong ChatterWorldSeed = 0x4348415457455200UL; // "CHATWER" + NUL

    private TtsService? _service;
    private VoiceChatterStream? _stream;
    private TtsSettings? _lastRawSettings;
    private bool _active;
    private bool _speechSeen;
    private double _pauseLeft;
    private double _pendingPause;
    private int _runCounter;
    private int _phraseCounter;

    /// <summary>Идёт ли сейчас тестовая болтовня.</summary>
    public bool IsActive => _active;

    /// <summary>Последняя отправленная в озвучку фраза (для подсказки/QA).</summary>
    public string LastPhrase { get; private set; } = string.Empty;

    /// <summary>Сколько реплик отправлено за текущий запуск (для QA).</summary>
    public int PhraseCount => _phraseCounter;

    /// <summary>Звучит ли прямо сейчас фраза.</summary>
    public bool IsSpeaking => _service?.IsSpeaking ?? false;

    /// <summary>Включает болтовню и сразу применяет текущие настройки голоса.</summary>
    /// <param name="settings">Пользовательские настройки (не <see langword="null"/>).</param>
    public void Start(GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (_active)
        {
            return;
        }

        _runCounter++;
        ulong seed = SeedHelper.Combine(ChatterSeedRoot, (ulong)_runCounter);
        _stream = new VoiceChatterStream(seed, cultureIndex: _runCounter % 16);
        _active = true;
        _speechSeen = false;
        _phraseCounter = 0;
        LastPhrase = string.Empty;
        _pendingPause = 0.0;
        _pauseLeft = StartDelaySeconds;
        EnsureService();
        ApplySettings(settings);
    }

    /// <summary>Останавливает болтовню, глушит текущую реплику и возвращает обычную громкость шины голоса.</summary>
    public void Stop()
    {
        if (!_active && _service is null)
        {
            return;
        }

        bool wasActive = _active;
        _active = false;
        _speechSeen = false;
        _pauseLeft = 0.0;
        _pendingPause = 0.0;
        _stream = null;
        _service?.StopSpeech();
        if (wasActive)
        {
            RestoreVoiceBusVolume();
        }
    }

    private static void RestoreVoiceBusVolume()
    {
        int index = AudioServer.GetBusIndex(TtsService.VoiceBusName);
        GameSettings? settings = SettingsStore.Current;
        if (index < 0 || settings is null)
        {
            return;
        }

        TtsSettings tts = settings.Tts;
        bool silent = settings.Muted || tts.Volume <= 0.001f;
        AudioServer.SetBusMute(index, silent);
        AudioServer.SetBusVolumeDb(index, Mathf.LinearToDb(Mathf.Clamp(tts.Volume, 0f, 1f)));
    }

    /// <summary>Применяет настройки голоса к тестовому синтезу (приглушённая громкость, без субтитров).</summary>
    /// <param name="settings">Пользовательские настройки (не <see langword="null"/>).</param>
    public void ApplySettings(GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        GameSettings source = settings.Clone();
        TtsSettings raw = settings.Tts?.Clone() ?? new TtsSettings();
        raw.Normalize();
        bool routeChanged = _lastRawSettings is null
            || raw.Mode != _lastRawSettings.Mode
            || raw.Language != _lastRawSettings.Language
            || !string.Equals(raw.VoiceId, _lastRawSettings.VoiceId, StringComparison.Ordinal);
        _lastRawSettings = raw;

        TtsSettings tts = source.Tts;
        tts.Enabled = true;
        tts.SubtitlesEnabled = false;
        tts.Volume = Mathf.Clamp(tts.Volume * ChatterVolumeScale, 0f, 1f);
        // Тест всегда говорит глобальным голосом с вкладки «ГОЛОС», а не переопределением категории.
        TtsCategorySettings category = tts.GetCategory(TtsCategory.FlightImportant);
        category.Enabled = true;
        category.VoiceMode = TtsVoiceMode.Auto;
        category.VoiceId = string.Empty;
        source.Tts = tts;
        source.Normalize();

        EnsureService();
        _service!.Configure(source, ChatterWorldSeed, null);
        if (_active && routeChanged)
        {
            // TtsService остановил текущую фразу из-за смены голоса — не ждём старую паузу.
            _speechSeen = false;
            _pendingPause = 0.0;
            _pauseLeft = RouteChangeDelaySeconds;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_active)
        {
            return;
        }

        if (!double.IsFinite(delta) || delta < 0.0)
        {
            return;
        }

        double dt = Math.Min(delta, 0.1);
        GameSettings? current = SettingsStore.Current;
        if (current is not null)
        {
            TtsSettings raw = current.Tts.Clone();
            raw.Normalize();
            if (_lastRawSettings is null || !raw.ValueEquals(_lastRawSettings))
            {
                ApplySettings(current);
            }
        }

        EnsureService();
        _service!.Update(dt);
        if (_service.IsSpeaking)
        {
            _speechSeen = true;
            return;
        }

        if (_speechSeen)
        {
            _speechSeen = false;
            _pauseLeft = _pendingPause;
        }

        if (_pauseLeft > 0.0)
        {
            _pauseLeft -= dt;
            if (_pauseLeft > 0.0)
            {
                return;
            }

            _pauseLeft = 0.0;
        }

        if (_stream is null)
        {
            return;
        }

        VoiceChatterPhrase phrase = _stream.NextPhrase();
        _phraseCounter++;
        LastPhrase = phrase.Text;
        _pendingPause = phrase.PauseAfterSeconds;
        string key = $"chatter-{_runCounter}-{_phraseCounter}";
        _service.Announce(new TtsAnnouncement(
            key,
            phrase.Text,
            TtsPriority.Important,
            null,
            TtsCategory.FlightImportant));
    }

    /// <inheritdoc />
    public override void _ExitTree() => Stop();

    private void EnsureService()
    {
        if (_service is not null)
        {
            return;
        }

        _service = new TtsService { Name = "ChatterTts" };
        AddChild(_service);
        _lastRawSettings = null;
    }
}
