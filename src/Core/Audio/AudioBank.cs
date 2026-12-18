using System;

namespace DarkSpace.Core.Audio;

/// <summary>Единая точка входа к процедурным рецептам банка (без Godot-типов).</summary>
public static class AudioBank
{
    /// <summary>Рендерит UI-кью.</summary>
    /// <param name="cue">Кью.</param>
    /// <param name="variant">Вариант (для <see cref="UiCue.Type"/> — 0..3).</param>
    public static PcmBuffer RenderUi(UiCue cue, int variant = 0) => UiSynth.Render(cue, variant);

    /// <summary>Рендерит «голосовой» блип диалога NPC (тембр по виду NPC, вариант 0..3).</summary>
    /// <param name="kind">Тембр.</param>
    /// <param name="variant">Вариант 0..3.</param>
    public static PcmBuffer RenderVoiceBlip(VoiceBlipKind kind, int variant = 0)
        => UiSynth.RenderVoiceBlip(kind, variant);

    /// <summary>Рендерит все 4 варианта терминального тика <see cref="UiCue.Type"/>.</summary>
    public static PcmBuffer[] RenderTypeVariants()
    {
        var result = new PcmBuffer[UiSynth.TypeVariantCount];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = UiSynth.Render(UiCue.Type, i);
        }

        return result;
    }

    /// <summary>Рендерит луп эмбиента меню (48 с, stereo 44100).</summary>
    /// <param name="seed">Сид мира/планеты (0 — корневой).</param>
    public static PcmBuffer RenderMenuAmbience(ulong seed = 0) => MenuSynth.MenuAmbience(seed);

    /// <summary>Рендерит короткий превью-луп эмбиента меню (8 с) для быстрого старта, пока полный луп считается в фоне.</summary>
    /// <param name="seed">Сид мира/планеты (0 — корневой).</param>
    public static PcmBuffer RenderMenuPreview(ulong seed = 0) => MenuSynth.MenuAmbience(seed, MenuPreviewSeconds);

    /// <summary>Длительность превью-лупа меню, с.</summary>
    public const float MenuPreviewSeconds = 8f;

    /// <summary>Рендерит absorb-стем портала.</summary>
    /// <param name="absorbSeconds">Длительность поглощения, с.</param>
    public static PcmBuffer RenderPortalAbsorb(float absorbSeconds = PortalSynth.DefaultAbsorbSeconds)
        => PortalSynth.Absorb(absorbSeconds);

    /// <summary>Рендерит бесшовный hold-луп портала (2 с).</summary>
    public static PcmBuffer RenderPortalHold() => PortalSynth.HoldLoop();

    /// <summary>Рендерит impact портала.</summary>
    public static PcmBuffer RenderPortalImpact() => PortalSynth.Impact();

    /// <summary>Рендерит release-стем портала (R + хвост 1.6 с).</summary>
    /// <param name="releaseSeconds">Длительность раскрытия, с.</param>
    public static PcmBuffer RenderPortalRelease(float releaseSeconds = PortalSynth.DefaultReleaseSeconds)
        => PortalSynth.Release(releaseSeconds);

    /// <summary>Рендерит луп космического эмбиента (48 с, stereo 44100, RMS −44 dBFS).</summary>
    /// <param name="seed">Сид мира (0 — корневой).</param>
    public static PcmBuffer RenderSpaceLoop(ulong seed = 0) => SpaceSynth.AmbienceLoop(seed);

    /// <summary>Рендерит одноразовое космическое событие (вистлер/хор/треск).</summary>
    /// <param name="cue">Тип события.</param>
    /// <param name="variant">Номер варианта (0..).</param>
    public static PcmBuffer RenderSpaceEvent(SfxCue cue, int variant = 0)
    {
        ulong seed = AudioSeeds.SpaceEvent(cue.ToString().ToLowerInvariant(), (ulong)variant);
        return cue switch
        {
            SfxCue.PlasmaWhistler => SpaceSynth.Whistler(seed),
            SfxCue.PlasmaChorus => SpaceSynth.ChorusBurst(seed),
            SfxCue.PlasmaCrackle => SpaceSynth.CrackleBurst(seed),
            _ => SpaceSynth.Whistler(seed),
        };
    }

    /// <summary>Рендерит луп гула кабины (8 с, 32000, stereo).</summary>
    public static PcmBuffer RenderCockpitHum() => FlightSynth.CockpitHumLoop();

    /// <summary>Рендерит якорь лупа тяги двигателя (4 с, 32000, stereo).</summary>
    /// <param name="thrust01">Уровень тяги 0..1.</param>
    public static PcmBuffer RenderEngineThrust(float thrust01) => FlightSynth.EngineThrustLoop(thrust01);

    /// <summary>Рендерит короткий звук станционного хаба/караоке (шаги, двери, отклики, аплодисменты).</summary>
    /// <param name="cue">Звук <see cref="HubCue"/>.</param>
    /// <param name="variant">Вариант тембра (для <see cref="HubCue.StepTile"/> — 0..3).</param>
    public static PcmBuffer RenderHub(HubCue cue, int variant = 0) => HubSynth.Render(cue, variant);

    /// <summary>Рендерит бесшовный 4-тактовый луп аккомпанемента песни караоке.</summary>
    /// <param name="songIndex">Индекс песни (нормализуется).</param>
    public static PcmBuffer RenderKaraokeLoop(int songIndex) => KaraokeSynth.SongLoop(songIndex);

    /// <summary>Рендерит бесшовный луп трека встроенного музыкального проигрывателя.</summary>
    /// <param name="track">Трек каталога.</param>
    /// <param name="seed">Дополнительный сид (0 — корневой сид каталога).</param>
    public static PcmBuffer RenderMusic(MusicTrackId track, ulong seed = 0) => MusicSynth.Render(track, seed);

    /// <summary>Проверяет, что кью относится к терминальным тикам с вариантами.</summary>
    /// <param name="cue">Кью.</param>
    public static bool HasVariants(UiCue cue) => cue == UiCue.Type;

    /// <summary>Число вариантов кью (1, если вариантов нет).</summary>
    /// <param name="cue">Кью.</param>
    public static int VariantCount(UiCue cue) => cue == UiCue.Type ? UiSynth.TypeVariantCount : 1;
}
