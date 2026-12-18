using System;
using System.Collections.Generic;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Audio.Tts;
using DarkSpace.Core.Language;
using DarkSpace.Core.Utils;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Menus;
using Godot;

namespace DarkSpace.Gameplay.Audio;

/// <summary>
/// Сервис озвучки бортового компьютера: системный TTS платформы, процедурный формантный
/// синтез и инопланетный голос расы, плюс субтитры и антиспам-очередь.
/// </summary>
/// <remarks>
/// <para>
/// Узел создаётся сценой полёта (не autoload) и живёт в слое HUD. Системный режим использует
/// <c>DisplayServer.TtsSpeak</c>; если голоса нужного языка нет или движок недоступен (headless,
/// Linux без речевых библиотек), фраза синтезируется процедурно тем же текстом. Процедурный
/// режим всегда доступен: PCM считается в <c>DarkSpace.Core.Audio.Tts</c> и играет на дочерней
/// шине <c>Voice</c>, поэтому общая громкость и Mute работают как у остального звука.
/// </para>
/// <para>
/// Очередь и приоритеты — в чистом ядре (<see cref="TtsAnnouncementQueue"/>): сервис только
/// переводит сообщения в звук/субтитр, останавливает предыдущую фразу и считает длительность.
/// В headless субтитры и очередь продолжают работать, а плеер не создаётся.
/// </para>
/// </remarks>
public partial class TtsService : Node
{
    /// <summary>Имя дочерней шины голоса.</summary>
    public const string VoiceBusName = "Voice";

    private const string LogCategory = "TTS";
    private const string FallbackBusName = "Master";
    private const int SystemVolumeMax = 100;
    private const double MinEstimatedSeconds = 0.9;
    private const double SecondsPerCharacter = 0.062;
    private const int MaxSubtitleChars = 42;
    private const int MaxSubtitleCharsLarge = 34;

    private readonly List<TtsSystemVoice> _systemVoices = new();
    private readonly TtsAnnouncementQueue _queue = new();
    private readonly Dictionary<string, VoiceProfile> _profiles = new(StringComparer.Ordinal);

    private TtsSettings _settings = new();
    private SubtitleOverlay? _subtitles;
    private AudioStreamPlayer? _player;
    private AlienLanguage? _alienLanguage;
    private AlienVoiceProfile? _alienVoice;
    private TtsAnnouncement? _current;
    private TtsAnnouncement? _last;
    private double _clock;
    private double _currentLeft;
    private ulong _worldSeed;
    private long _utteranceSequence;
    private long _activeUtterance;
    private bool _systemVoicesLoaded;
    private bool _systemCallbacksReady;
    private bool _audioAvailable;
    private bool _headless;
    private bool _suppressed;
    private bool _currentUsesSystem;
    private int _voiceBusIndex = -1;
    private Callable _endedCallable;
    private Callable _canceledCallable;

    /// <summary>Включена ли озвучка настройками.</summary>
    public bool Enabled => _settings.Enabled;

    /// <summary>Сколько фраз отправлено в звук (для QA).</summary>
    public int SpokenCount { get; private set; }

    /// <summary>Сколько фраз синтезировано процедурно (включая фолбэк системного режима).</summary>
    public int ProceduralCount { get; private set; }

    /// <summary>Сколько фраз отдано системному движку.</summary>
    public int SystemCount { get; private set; }

    /// <summary>Сколько фраз системного режима ушло в процедурный фолбэк.</summary>
    public int FallbackCount { get; private set; }

    /// <summary>Сколько фраз ждёт в очереди.</summary>
    public int QueuedCount => _queue.Count;

    /// <summary>Звучит ли фраза или в очереди есть ожидающие (для тестового «болтуна»).</summary>
    public bool IsSpeaking => _current is not null || _queue.Count > 0;

    /// <summary>Немедленно останавливает текущую фразу и очищает очередь.</summary>
    public void StopSpeech()
    {
        StopCurrent();
        _queue.Clear();
        _currentLeft = 0.0;
        _activeUtterance = 0;
    }

    /// <summary>Текст последней произнесённой фразы (для QA и headless-лога).</summary>
    public string LastSpokenText => _last?.Text ?? string.Empty;

    /// <summary>Режим последней фразы: <c>system</c>, <c>procedural</c> или <c>alien</c>.</summary>
    public string LastMode { get; private set; } = "none";

    /// <summary>Есть ли системный TTS с хотя бы одним голосом.</summary>
    public bool SystemTtsAvailable => !_headless && LoadSystemVoices() && _systemVoices.Count > 0;

    /// <summary>Доступен ли звуковой вывод (в headless — нет, субтитры работают).</summary>
    public bool AudioOutputAvailable => _audioAvailable;

    /// <summary>Сколько голосов системного движка найдено (для логов).</summary>
    public int SystemVoiceCount => _systemVoices.Count;

    /// <inheritdoc />
    public override void _Ready()
    {
        _headless = IsHeadless();
        _audioAvailable = !_headless && AudioDirector.Instance is { IsAvailable: true };
        if (_audioAvailable)
        {
            _player = new AudioStreamPlayer
            {
                Name = "TtsVoicePlayer",
                Bus = EnsureVoiceBus(),
                VolumeDb = 0f,
                PitchScale = 1f,
            };
            AddChild(_player);
        }
    }

    /// <summary>Применяет настройки, мир и оверлей субтитров; вызывается из сцены полёта.</summary>
    /// <param name="settings">Пользовательские настройки (не <see langword="null"/>).</param>
    /// <param name="worldSeed">Мировой сид для процедурных голосов.</param>
    /// <param name="subtitles">Оверлей субтитров или <see langword="null"/>.</param>
    public void Configure(GameSettings settings, ulong worldSeed, SubtitleOverlay? subtitles)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _subtitles = subtitles;
        if (_worldSeed != worldSeed)
        {
            _profiles.Clear();
            _alienLanguage = null;
            _alienVoice = null;
        }

        _worldSeed = worldSeed;
        ApplySettings(settings);
    }

    /// <summary>Меняет мировой сид (новая смена) и сбрасывает инопланетный язык.</summary>
    /// <param name="worldSeed">Новый мировой сид.</param>
    public void SetWorldSeed(ulong worldSeed)
    {
        if (_worldSeed == worldSeed)
        {
            return;
        }

        _worldSeed = worldSeed;
        _alienLanguage = null;
        _alienVoice = null;
        _profiles.Clear();
    }

    /// <summary>Перечитывает секцию TTS из настроек (после закрытия панели настроек).</summary>
    /// <param name="settings">Пользовательские настройки (не <see langword="null"/>).</param>
    public void ApplySettings(GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        TtsSettings next = settings.Tts?.Clone() ?? new TtsSettings();
        next.Normalize();
        bool voiceChanged = next.Mode != _settings.Mode
            || next.Language != _settings.Language
            || !string.Equals(next.VoiceId, _settings.VoiceId, StringComparison.Ordinal);
        bool categoriesChanged = !TtsCategoryResolver.CategoriesEqual(next, _settings);
        _settings = next;
        _queue.ImportantOnly = next.ImportantOnly;
        for (int i = 0; i < TtsCategoryCatalog.Count; i++)
        {
            TtsCategory category = TtsCategoryCatalog.All[i].Category;
            _queue.SetCategoryEnabled(category, TtsCategoryResolver.IsEnabled(next, category));
        }

        if (voiceChanged || categoriesChanged)
        {
            StopCurrent();
            _queue.Clear();
            _alienLanguage = null;
            _alienVoice = null;
            _profiles.Clear();
        }

        ApplyBusVolume(settings);
        if (!next.Enabled)
        {
            StopCurrent();
            _queue.Clear();
            _subtitles?.Clear();
        }
    }

    /// <summary>Ставит фразу в очередь озвучки с учётом приоритета и антиспама.</summary>
    /// <param name="announcement">Фраза; пустой текст игнорируется.</param>
    public void Announce(TtsAnnouncement? announcement)
    {
        if (announcement is null || !_settings.Enabled || _suppressed)
        {
            return;
        }

        // Выключенная категория не попадает ни в очередь, ни в звук, ни в субтитры.
        if (!TtsCategoryResolver.IsEnabled(_settings, announcement.Category))
        {
            return;
        }

        string text = TtsNoticePolicy.Sanitize(announcement.Text);
        if (text.Length == 0)
        {
            return;
        }

        var sanitized = announcement with { Text = text };
        if (!_queue.TryEnqueue(sanitized, _clock))
        {
            return;
        }

        if (_current is not null && TtsAnnouncementQueue.ShouldInterrupt(_current, sanitized))
        {
            StopCurrent();
        }
    }

    /// <summary>Включает режим перегрузки: флейвор не озвучивается (посадка, бой, критический режим).</summary>
    /// <param name="overloaded">Перегружен ли HUD/полёт.</param>
    public void SetOverloaded(bool overloaded) => _queue.Overloaded = overloaded;

    /// <summary>Глушит озвучку и очищает очередь на время модалки/паузы/фоторежима.</summary>
    /// <param name="suppressed">Скрыть ли озвучку и субтитры.</param>
    public void SetSuppressed(bool suppressed)
    {
        if (_suppressed == suppressed)
        {
            return;
        }

        _suppressed = suppressed;
        if (_subtitles is not null)
        {
            _subtitles.Suppressed = suppressed;
        }

        if (suppressed)
        {
            StopCurrent();
            _queue.Clear();
        }
    }

    /// <summary>Продвигает очередь и таймер субтитра; вызывается раз в кадр сценой полёта.</summary>
    /// <param name="delta">Кадровое время, с.</param>
    public void Update(double delta)
    {
        if (!double.IsFinite(delta) || delta < 0.0)
        {
            return;
        }

        if (!_settings.Enabled || _suppressed)
        {
            return;
        }

        _clock += Math.Min(delta, 0.25);
        if (_current is not null)
        {
            _currentLeft -= Math.Min(delta, 0.25);
            if (_currentLeft <= 0.0)
            {
                CompleteCurrent();
            }
        }

        if (_current is null && _queue.TryDequeue(out TtsAnnouncement? next) && next is not null)
        {
            Start(next);
        }
    }

    private void Start(TtsAnnouncement announcement)
    {
        _current = announcement;
        _queue.MarkPlayed(announcement, _clock);
        _last = announcement;
        SpokenCount++;
        double seconds;
        string? alienLine = null;
        TtsVoiceRoute route = TtsCategoryResolver.Resolve(_settings, announcement.Category);
        TtsMode mode = route.Mode;
        if (mode == TtsMode.Alien
            && TryStartAlien(announcement, out double alienSeconds, out string? alienOriginal))
        {
            LastMode = "alien";
            seconds = alienSeconds;
            alienLine = _settings.ShowAlienOriginal ? alienOriginal : null;
        }
        else if (mode == TtsMode.System && TryStartSystem(announcement, route.VoiceId, out double systemSeconds))
        {
            LastMode = "system";
            seconds = systemSeconds;
        }
        else
        {
            if (mode == TtsMode.System)
            {
                FallbackCount++;
            }

            LastMode = "procedural";
            seconds = StartProcedural(announcement, ResolveProceduralProfile(route.VoiceId));
        }

        _currentLeft = Math.Max(0.35, seconds);
        ShowSubtitle(announcement, seconds, alienLine);
        Achievements.Apply(svc => svc.RecordTtsLineHeard(1, Achievements.LastGameSecond));
        Log.Info(
            LogCategory,
            $"озвучка [{LastMode}]: «{announcement.Text}» ({seconds:0.0} с, очередь {_queue.Count}).");
    }

    private bool TryStartSystem(TtsAnnouncement announcement, string preferredVoiceId, out double seconds)
    {
        seconds = EstimateSeconds(announcement.Text);
        _currentUsesSystem = false;
        if (!SystemTtsAvailable)
        {
            return false;
        }

        string? voiceId = TtsVoiceSelector.Select(
            _systemVoices,
            _settings.Language,
            preferredVoiceId,
            out TtsVoiceMatch match);
        if (string.IsNullOrEmpty(voiceId))
        {
            return false;
        }

        GameSettings? settings = SettingsStore.Current;
        float master = settings?.MasterVolume ?? 1f;
        float volume = _settings.Volume * Math.Clamp(master, 0f, 1f) * SystemVolumeMax;
        bool muted = settings?.Muted ?? false;
        if (muted || volume <= 0.5f)
        {
            // Немой системный голос не слышен; субтитр всё равно покажем.
            seconds = EstimateSeconds(announcement.Text);
            return true;
        }

        try
        {
            EnsureSystemCallbacks();
            _utteranceSequence++;
            _activeUtterance = _utteranceSequence;
            DisplayServer.TtsSpeak(
                announcement.Text,
                voiceId,
                Math.Clamp((int)MathF.Round(volume), 0, SystemVolumeMax),
                _settings.Pitch,
                _settings.Rate,
                _activeUtterance,
                interrupt: true);
            _currentUsesSystem = true;
            SystemCount++;
            if (match == TtsVoiceMatch.FallbackOther)
            {
                Log.Info(
                    LogCategory,
                    $"системный голос языка {TtsVoiceSelector.LanguageCode(_settings.Language)} "
                    + $"не найден — используется {voiceId}.");
            }

            return true;
        }
        catch (Exception ex)
        {
            Log.Warning(LogCategory, $"системный TTS недоступен: {ex.Message}");
            _currentUsesSystem = false;
            return false;
        }
    }

    private double StartProcedural(TtsAnnouncement announcement, VoiceProfile profile)
    {
        _currentUsesSystem = false;
        try
        {
            ulong seed = SeedHelper.Derive(TtsSeeds.Prosody(_worldSeed), announcement.Key);
            SpeechResult result = SpeechSynth.Render(SpeechRequest.FromText(announcement.Text, profile, seed));
            ProceduralCount++;
            if (_audioAvailable && _player is not null)
            {
                _player.Stop();
                _player.Stream = CreateStream(result.Audio);
                _player.Bus = EnsureVoiceBus();
                _player.VolumeDb = 0f;
                _player.PitchScale = 1f;
                _player.Play();
            }

            return result.DurationSeconds + 0.18;
        }
        catch (Exception ex)
        {
            Log.Warning(LogCategory, $"процедурный синтез не удался: {ex.Message}");
            return EstimateSeconds(announcement.Text);
        }
    }

    private bool TryStartAlien(TtsAnnouncement announcement, out double seconds, out string? alienText)
    {
        seconds = EstimateSeconds(announcement.Text);
        alienText = null;
        if (!EnsureAlienLanguage())
        {
            return false;
        }

        if (!AlienTtsSpeech.TryBuild(_alienLanguage, announcement.Text, out AlienTtsSpeechResult? speech) || speech is null)
        {
            return false;
        }

        alienText = speech.AlienText;
        try
        {
            VoiceProfile profile = AlienTtsSpeech.ToVoiceProfile(_alienVoice!);
            SpeechResult result = SpeechSynth.Render(new SpeechRequest
            {
                Phonemes = speech.Phonemes,
                Language = SpeechLanguage.PhonemeCodes,
                Profile = profile,
                Intonation = speech.Question ? IntonationMode.Question : IntonationMode.Statement,
                Seed = SeedHelper.Derive(speech.Seed, "tts.alien." + announcement.Key),
            });
            ProceduralCount++;
            if (_audioAvailable && _player is not null)
            {
                _player.Stop();
                _player.Stream = CreateStream(result.Audio);
                _player.Bus = EnsureVoiceBus();
                _player.VolumeDb = 0f;
                _player.Play();
            }

            seconds = result.DurationSeconds + 0.18;
            return true;
        }
        catch (Exception ex)
        {
            Log.Warning(LogCategory, $"инопланетный синтез не удался: {ex.Message}");
            return false;
        }
    }

    private bool EnsureAlienLanguage()
    {
        if (_alienLanguage is not null && _alienVoice is not null)
        {
            return true;
        }

        try
        {
            ulong languageSeed = SeedHelper.Derive(_worldSeed, "tts.alien.language");
            _alienLanguage = AlienLanguage.Generate(_worldSeed, languageSeed);
            _alienVoice = _alienLanguage.Voice;
            return true;
        }
        catch (Exception ex)
        {
            Log.Warning(LogCategory, $"инопланетный язык не сгенерирован: {ex.Message}");
            return false;
        }
    }

    private void ShowSubtitle(TtsAnnouncement announcement, double seconds, string? alienLine)
    {
        if (_subtitles is null || !_settings.SubtitlesEnabled || _suppressed)
        {
            return;
        }

        if (!TtsCategoryResolver.IsEnabled(_settings, announcement.Category))
        {
            return;
        }

        int chars = _settings.SubtitleSize == TtsSubtitleSize.Large ? MaxSubtitleCharsLarge : MaxSubtitleChars;
        TtsSubtitle subtitle = TtsSubtitleFormatter.Format(announcement.Text, chars, TtsSubtitleFormatter.DefaultMaxLines);
        _subtitles.Show(subtitle, (float)Math.Max(0.6, seconds), _settings.SubtitleSize, alienLine);
    }

    private void CompleteCurrent()
    {
        if (_currentUsesSystem)
        {
            try
            {
                DisplayServer.TtsStop();
            }
            catch (Exception)
            {
                // Движок мог уже остановить речь сам — это не ошибка.
            }
        }

        _currentUsesSystem = false;
        _currentLeft = 0.0;
        _current = null;
        _activeUtterance = 0;
    }

    private void StopCurrent()
    {
        if (_player is not null)
        {
            _player.Stop();
        }

        if (_currentUsesSystem)
        {
            try
            {
                DisplayServer.TtsStop();
            }
            catch (Exception)
            {
                // Системный TTS не реализован на платформе.
            }
        }

        _currentUsesSystem = false;
        _current = null;
        _currentLeft = 0.0;
        _activeUtterance = 0;
        _subtitles?.Clear();
    }

    private VoiceProfile ResolveProceduralProfile(string voiceId)
    {
        string id = string.IsNullOrWhiteSpace(voiceId) ? _settings.VoiceId : voiceId.Trim();
        if (string.IsNullOrWhiteSpace(id))
        {
            id = "ship_ai";
        }

        if (_profiles.TryGetValue(id, out VoiceProfile? cached))
        {
            return cached;
        }

        VoiceProfile? preset = VoicePresetCatalog.Find(id);
        VoiceProfile profile = preset
            ?? VoicePresetCatalog.CreateProcedural(SeedHelper.Derive(_worldSeed, "tts.voice." + id), id);
        _profiles[id] = profile;
        return profile;
    }

    private bool LoadSystemVoices()
    {
        if (_systemVoicesLoaded)
        {
            return _systemVoices.Count > 0;
        }

        _systemVoicesLoaded = true;
        try
        {
            Godot.Collections.Array<Godot.Collections.Dictionary> voices = DisplayServer.TtsGetVoices();
            foreach (Godot.Collections.Dictionary voice in voices)
            {
                string id = voice.TryGetValue("id", out Variant idValue) ? idValue.AsString() : string.Empty;
                string language = voice.TryGetValue("language", out Variant languageValue)
                    ? languageValue.AsString()
                    : string.Empty;
                string name = voice.TryGetValue("name", out Variant nameValue) ? nameValue.AsString() : string.Empty;
                if (id.Length > 0 && language.Length > 0)
                {
                    _systemVoices.Add(new TtsSystemVoice(id, language, name));
                }
            }

            Log.Info(LogCategory, $"системных голосов найдено: {_systemVoices.Count}.");
        }
        catch (Exception ex)
        {
            Log.Warning(LogCategory, $"перечисление системных голосов недоступно: {ex.Message}");
        }

        return _systemVoices.Count > 0;
    }

    private void EnsureSystemCallbacks()
    {
        if (_systemCallbacksReady)
        {
            return;
        }

        _systemCallbacksReady = true;
        _endedCallable = Callable.From<int>(OnUtteranceEnded);
        _canceledCallable = Callable.From<int>(OnUtteranceCanceled);
        DisplayServer.TtsSetUtteranceCallback(DisplayServer.TtsUtteranceEvent.Ended, _endedCallable);
        DisplayServer.TtsSetUtteranceCallback(DisplayServer.TtsUtteranceEvent.Canceled, _canceledCallable);
    }

    private void OnUtteranceEnded(int utteranceId)
    {
        if (_currentUsesSystem && utteranceId == _activeUtterance)
        {
            CompleteCurrent();
        }
    }

    private void OnUtteranceCanceled(int utteranceId)
    {
        if (_currentUsesSystem && utteranceId == _activeUtterance)
        {
            CompleteCurrent();
        }
    }

    private string EnsureVoiceBus()
    {
        int index = AudioServer.GetBusIndex(VoiceBusName);
        if (index < 0)
        {
            try
            {
                index = AudioServer.BusCount;
                AudioServer.AddBus(index);
                AudioServer.SetBusName(index, VoiceBusName);
                AudioServer.SetBusSend(index, FallbackBusName);
                Log.Info(LogCategory, $"создана шина {VoiceBusName}.");
            }
            catch (Exception ex)
            {
                Log.Warning(LogCategory, $"шина {VoiceBusName} недоступна: {ex.Message}; используется {FallbackBusName}.");
                index = AudioServer.GetBusIndex(FallbackBusName);
            }
        }

        _voiceBusIndex = index;
        return index >= 0 ? AudioServer.GetBusName(index) : FallbackBusName;
    }

    private void ApplyBusVolume(GameSettings settings)
    {
        if (_voiceBusIndex < 0)
        {
            _voiceBusIndex = AudioServer.GetBusIndex(VoiceBusName);
        }

        if (_voiceBusIndex < 0)
        {
            return;
        }

        bool silent = settings.Muted || _settings.Volume <= 0.001f;
        AudioServer.SetBusMute(_voiceBusIndex, silent);
        AudioServer.SetBusVolumeDb(_voiceBusIndex, Mathf.LinearToDb(Math.Clamp(_settings.Volume, 0f, 1f)));
    }

    private static AudioStreamWav CreateStream(PcmBuffer buffer) => new()
    {
        Format = AudioStreamWav.FormatEnum.Format16Bits,
        MixRate = buffer.SampleRate,
        Stereo = buffer.IsStereo,
        Data = PcmEncoder.Encode16Le(buffer),
    };

    private double EstimateSeconds(string text)
    {
        double rate = Math.Clamp(_settings.Rate, 0.5, 2.0);
        return Math.Max(MinEstimatedSeconds, (text.Length * SecondsPerCharacter) / rate + 0.35);
    }

    private static bool IsHeadless()
        => string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase)
            || OS.HasFeature("headless");
}
