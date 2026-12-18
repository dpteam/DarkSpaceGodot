using System;

namespace DarkSpace.Core.Audio;

/// <summary>
/// Профильный синтез коротких звуков: единая точка, где <see cref="SoundProfile"/> влияет на
/// UI-кью, голосовые блипы NPC, звуки хаба и космические SFX.
/// </summary>
/// <remarks>
/// <para>
/// Для тональных профилей сначала считается обычный рецепт <see cref="AudioBank"/>, затем
/// <see cref="SoundProfileShaper"/> применяет тембр. Для секретного профиля
/// (<see cref="SoundProfile.LetterVoice"/>) рецепт заменяется буквенным голосом
/// <see cref="SoundLetterVoice"/>: каждая кью произносится как 1–4 буквы своего имени.
/// </para>
/// <para>
/// Покрытие намеренно ограничено короткими кью: длинные лупы (эмбиент меню/космоса, кабина,
/// двигатель, портал, караоке) остаются в исходном синтезе — их пересчёт при смене профиля стоил
/// бы десятки секунд CPU. Ограничение зафиксировано в <c>docs/audio-sound-profiles.md</c>.
/// </para>
/// <para>
/// Все функции чистые и детерминированные: одинаковые аргументы дают побайтно одинаковый PCM,
/// сиды берутся из <see cref="AudioSeeds"/>, внешние ассеты не используются.
/// </para>
/// </remarks>
public static class SoundProfileSynth
{
    /// <summary>Рендерит UI-кью под профилем.</summary>
    /// <param name="profile">Профиль звука.</param>
    /// <param name="cue">UI-кью.</param>
    /// <param name="variant">Вариант (для <see cref="UiCue.Type"/> — 0..3).</param>
    public static PcmBuffer RenderUi(SoundProfile profile, UiCue cue, int variant = 0)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.LetterVoice)
        {
            return RenderLetters(profile, "ui", cue.ToString(), UiLetterCount(cue), variant);
        }

        return SoundProfileShaper.Apply(AudioBank.RenderUi(cue, variant), profile);
    }

    /// <summary>Рендерит «голосовой» блип NPC под профилем.</summary>
    /// <param name="profile">Профиль звука.</param>
    /// <param name="kind">Тембр (вид NPC).</param>
    /// <param name="variant">Вариант 0..3.</param>
    public static PcmBuffer RenderVoiceBlip(SoundProfile profile, VoiceBlipKind kind, int variant = 0)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.LetterVoice)
        {
            return RenderLetters(profile, "voice", kind.ToString(), 2, variant);
        }

        return SoundProfileShaper.Apply(AudioBank.RenderVoiceBlip(kind, variant), profile);
    }

    /// <summary>Рендерит звук хаба/караоке под профилем.</summary>
    /// <param name="profile">Профиль звука.</param>
    /// <param name="cue">Звук хаба.</param>
    /// <param name="variant">Вариант тембра.</param>
    public static PcmBuffer RenderHub(SoundProfile profile, HubCue cue, int variant = 0)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.LetterVoice)
        {
            return RenderLetters(profile, "hub", cue.ToString(), 2, variant);
        }

        return SoundProfileShaper.Apply(AudioBank.RenderHub(cue, variant), profile);
    }

    /// <summary>Рендерит короткое космическое SFX под профилем.</summary>
    /// <param name="profile">Профиль звука.</param>
    /// <param name="cue">Тип события.</param>
    /// <param name="variant">Номер варианта.</param>
    public static PcmBuffer RenderSpaceEvent(SoundProfile profile, SfxCue cue, int variant = 0)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.LetterVoice)
        {
            return RenderLetters(profile, "sfx", cue.ToString(), 2, variant);
        }

        return SoundProfileShaper.Apply(AudioBank.RenderSpaceEvent(cue, variant), profile);
    }

    /// <summary>
    /// Фонемная строка, которой секретный профиль озвучивает UI-кью (для тестов и диагностики).
    /// </summary>
    /// <param name="cue">UI-кью.</param>
    /// <returns>Строка слогов вида <c>k ə _l ə</c>.</returns>
    public static string LetterPhonemesFor(UiCue cue)
        => SoundLetterVoice.SpellPhonemes(cue.ToString(), UiLetterCount(cue));

    /// <summary>Сколько букв имени кью произносится: частые звуки — короче.</summary>
    /// <param name="cue">UI-кью.</param>
    /// <returns>Число букв 1..3.</returns>
    public static int UiLetterCount(UiCue cue) => cue switch
    {
        UiCue.Hover or UiCue.Type or UiCue.Slider => 1,
        UiCue.Click or UiCue.Back or UiCue.ToggleOn or UiCue.ToggleOff
            or UiCue.PanelOpen or UiCue.PanelClose => 2,
        _ => 3,
    };

    private static PcmBuffer RenderLetters(
        SoundProfile profile,
        string group,
        string word,
        int letters,
        int variant)
    {
        ulong index = variant < 0 ? 0UL : (ulong)variant;
        ulong seed = AudioSeeds.Ui($"{group}_{word.ToLowerInvariant()}", index);
        PcmBuffer spoken = SoundLetterVoice.Speak(word, seed, letters);
        return SoundProfileShaper.Apply(spoken, profile);
    }
}