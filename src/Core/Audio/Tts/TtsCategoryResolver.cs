using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Audio.Tts;

/// <summary>Итоговый голосовой маршрут для одной категории TTS-событий.</summary>
/// <param name="Enabled">Озвучивать ли категорию (с учётом глобального <see cref="TtsSettings.Enabled"/>).</param>
/// <param name="Mode">Эффективный режим синтеза после разрешения <see cref="TtsVoiceMode.Auto"/>.</param>
/// <param name="VoiceId">Эффективный идентификатор голоса/пресета (переопределение категории или глобальный).</param>
public readonly record struct TtsVoiceRoute(bool Enabled, TtsMode Mode, string VoiceId);

/// <summary>
/// Разрешение расширенных настроек TTS по категориям: включена ли категория, какой режим
/// синтеза и какой голос/пресет использовать, с фолбэком на глобальные значения.
/// </summary>
/// <remarks>
/// Логика чистая и детерминированная: не знает о движке и платформе. Фактические фолбэки
/// синтеза (нет системных голосов → процедурный, сбой инопланетного языка → процедурный)
/// выполняет <c>TtsService</c>, используя <see cref="TtsVoiceRoute"/> как план.
/// </remarks>
public static class TtsCategoryResolver
{
    /// <summary>Озвучивается ли категория с учётом глобального выключателя и флага категории.</summary>
    /// <param name="settings">Настройки TTS (не <see langword="null"/>).</param>
    /// <param name="category">Категория события.</param>
    public static bool IsEnabled(TtsSettings settings, TtsCategory category)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.Enabled)
        {
            return false;
        }

        return !TtsCategoryCatalog.IsDefined(category) || settings.GetCategory(category).Enabled;
    }

    /// <summary>Эффективный режим категории: переопределение категории или глобальный <see cref="TtsSettings.Mode"/>.</summary>
    /// <param name="settings">Настройки TTS (не <see langword="null"/>).</param>
    /// <param name="category">Категория события.</param>
    public static TtsMode ResolveMode(TtsSettings settings, TtsCategory category)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!TtsCategoryCatalog.IsDefined(category))
        {
            return settings.Mode;
        }

        return settings.GetCategory(category).VoiceMode switch
        {
            TtsVoiceMode.System => TtsMode.System,
            TtsVoiceMode.Procedural => TtsMode.Procedural,
            TtsVoiceMode.Alien => TtsMode.Alien,
            _ => settings.Mode,
        };
    }

    /// <summary>
    /// Эффективный идентификатор голоса: непустое переопределение категории, иначе глобальный
    /// <see cref="TtsSettings.VoiceId"/>.
    /// </summary>
    /// <param name="settings">Настройки TTS (не <see langword="null"/>).</param>
    /// <param name="category">Категория события.</param>
    public static string ResolveVoiceId(TtsSettings settings, TtsCategory category)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (TtsCategoryCatalog.IsDefined(category))
        {
            string overrideId = TtsCategorySettings.NormalizeVoiceId(settings.GetCategory(category).VoiceId);
            if (overrideId.Length > 0)
            {
                return overrideId;
            }
        }

        string global = TtsCategorySettings.NormalizeVoiceId(settings.VoiceId);
        return global.Length > 0 ? global : "ship_ai";
    }

    /// <summary>Собирает полный голосовой маршрут категории (включённость, режим, голос).</summary>
    /// <param name="settings">Настройки TTS (не <see langword="null"/>).</param>
    /// <param name="category">Категория события.</param>
    public static TtsVoiceRoute Resolve(TtsSettings settings, TtsCategory category)
        => new(IsEnabled(settings, category), ResolveMode(settings, category), ResolveVoiceId(settings, category));

    /// <summary>
    /// Профиль процедурного голоса для категории: пресет из <see cref="VoicePresetCatalog"/>
    /// по эффективному <c>VoiceId</c> или детерминированный процедурный голос от сида мира.
    /// </summary>
    /// <param name="settings">Настройки TTS (не <see langword="null"/>).</param>
    /// <param name="category">Категория события.</param>
    /// <param name="worldSeed">Мировой сид для процедурного голоса.</param>
    public static VoiceProfile ResolveProceduralProfile(TtsSettings settings, TtsCategory category, ulong worldSeed)
    {
        string voiceId = ResolveVoiceId(settings, category);
        VoiceProfile? preset = VoicePresetCatalog.Find(voiceId);
        if (preset is not null)
        {
            return preset;
        }

        return VoicePresetCatalog.CreateProcedural(SeedHelper.Derive(worldSeed, "tts.voice." + voiceId), voiceId);
    }

    /// <summary>
    /// Сравнивает настройки категорий (включённость, тип голоса, переопределение голоса) двух
    /// наборов настроек. Неизвестные ключи и неканонический порядок игнорируются.
    /// </summary>
    /// <param name="left">Первый набор или <see langword="null"/>.</param>
    /// <param name="right">Второй набор или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если все категории каталога совпадают.</returns>
    public static bool CategoriesEqual(TtsSettings? left, TtsSettings? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        for (int i = 0; i < TtsCategoryCatalog.Count; i++)
        {
            TtsCategory category = TtsCategoryCatalog.All[i].Category;
            TtsCategorySettings a = left.GetCategory(category);
            TtsCategorySettings b = right.GetCategory(category);
            if (a.Enabled != b.Enabled
                || a.VoiceMode != b.VoiceMode
                || !string.Equals(a.VoiceId, b.VoiceId, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }
}
