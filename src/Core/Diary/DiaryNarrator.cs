using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Diary;

/// <summary>Готовый текст автозаписи: заголовок, текст, теги, настроение и важность.</summary>
/// <param name="Title">Заголовок.</param>
/// <param name="Text">Текст записи.</param>
/// <param name="Tags">Теги.</param>
/// <param name="Mood">Настроение.</param>
/// <param name="Importance">Важность.</param>
/// <param name="Tone">Тон, которым написан текст.</param>
/// <param name="Seed">Сид, по которому выбран вариант шаблона.</param>
public sealed record DiaryNarration(
    string Title,
    string Text,
    IReadOnlyList<string> Tags,
    DiaryMood Mood,
    DiaryImportance Importance,
    DiaryTone Tone,
    ulong Seed);

/// <summary>
/// Рассказчик дневника: превращает событие мира в заголовок и текст выбранным тоном.
/// </summary>
/// <remarks>
/// <para>
/// Вариант шаблона, дополнительная шутка и её наличие выбираются детерминированно от
/// <c>(worldSeed, seed события, игровая секунда, тон)</c>: нет глобального ГПСЧ,
/// системных часов, глобальных идентификаторов и строковых хешей платформы. Один и тот же
/// мир и то же событие всегда дают одинаковый текст.
/// </para>
/// <para>
/// Юмор направлен на ситуацию, космос, фракции, Архитектора, пиратов и самого рассказчика.
/// Тексты проходят <see cref="DiarySafety"/>, поэтому управляющие символы, личные пути,
/// почта и токены в запись не попадают.
/// </para>
/// </remarks>
public sealed class DiaryNarrator
{
    /// <summary>Вероятность добавить короткую шутку к тексту.</summary>
    public const double FlavorChance = 0.55;

    /// <summary>
    /// Формирует текст автозаписи по событию и тону.
    /// </summary>
    /// <param name="evt">Событие мира.</param>
    /// <param name="tone">Тон дневника.</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="variantIndex">Номер варианта (−1 — выбрать детерминированно).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="evt"/> равен <see langword="null"/>.</exception>
    public DiaryNarration Narrate(DiaryEvent evt, DiaryTone tone, ulong worldSeed, int variantIndex = -1)
    {
        ArgumentNullException.ThrowIfNull(evt);
        DiaryEvent normalized = evt.Normalized();
        normalized.Validate();

        DiaryEventProfile profile = DiaryTemplateLibrary.Profile(normalized.Kind);
        IReadOnlyList<string> titles = DiaryTemplateLibrary.TitlePatterns(tone);
        IReadOnlyList<string> texts = DiaryTemplateLibrary.TextPatterns(tone);
        IReadOnlyList<string> flavors = DiaryTemplateLibrary.FlavorPatterns(tone);

        ulong root = DiarySeeds.Root(worldSeed);
        ulong seed = normalized.ResolveSeed(worldSeed);
        int variant = variantIndex >= 0 ? variantIndex : 0;
        if (variantIndex < 0)
        {
            variant = DiarySeeds.Range(
                DiarySeeds.For(root, DiarySeedPurpose.NarratorVariant, seed, normalized.GameSecond, (int)(uint)tone),
                0,
                titles.Count);
        }

        DiaryTemplateValues values = BuildValues(normalized, profile);
        string title = DiaryTemplateLibrary.Apply(titles[variant % titles.Count], values);
        int textIndex = DiarySeeds.Range(
            DiarySeeds.For(root, DiarySeedPurpose.NarratorVariant, seed, normalized.GameSecond, 1_000 + (int)(uint)tone),
            0,
            texts.Count);
        string text = DiaryTemplateLibrary.Apply(texts[textIndex], values);

        ulong flavorHash = DiarySeeds.For(
            root,
            DiarySeedPurpose.NarratorFlavor,
            seed,
            normalized.GameSecond,
            (int)(uint)tone);
        if (DiarySeeds.Ratio(flavorHash) < FlavorChance)
        {
            int flavorIndex = DiarySeeds.Range(flavorHash, 0, flavors.Count);
            string flavor = DiaryTemplateLibrary.Apply(flavors[flavorIndex], values);
            text = text + " " + flavor;
        }

        title = DiarySafety.Sanitize(title, DiaryEntry.MaxTitleLength);
        text = DiarySafety.Sanitize(text, DiaryEntry.MaxTextLength);
        if (title.Length == 0)
        {
            title = DiarySafety.Sanitize(DiaryTemplateLibrary.CapitalizeFirst(profile.Subject), DiaryEntry.MaxTitleLength);
        }

        if (text.Length == 0)
        {
            text = title;
        }

        return new DiaryNarration(
            title,
            text,
            MergeTags(normalized.Tags, profile.Tags),
            profile.Mood,
            normalized.ImportanceHint,
            tone,
            seed);
    }

    /// <summary>Собирает значения подстановки из события и профиля.</summary>
    /// <param name="evt">Событие (нормализованное).</param>
    /// <param name="profile">Профиль типа события.</param>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    public static DiaryTemplateValues BuildValues(DiaryEvent evt, DiaryEventProfile profile)
    {
        ArgumentNullException.ThrowIfNull(evt);
        ArgumentNullException.ThrowIfNull(profile);

        DiaryPlace place = evt.Place ?? DiaryPlace.Empty;
        string participant = evt.Participants.Count > 0 ? evt.Participants[0] : "очевидец";
        string subject = evt.Subject.Length > 0 ? evt.Subject : profile.Subject;
        string item = evt.ItemName.Length > 0 ? evt.ItemName : subject;
        string system = place.HasSystem
            ? (place.SystemName.Length > 0 ? place.SystemName : "система " + place.SystemIndex)
            : "эта система";
        string planet = place.HasPlanet
            ? (place.PlanetName.Length > 0 ? place.PlanetName : "планета " + place.PlanetIndex)
            : "эта планета";

        return new DiaryTemplateValues(
            subject,
            place.FormatShort(),
            place.FormatFull(),
            system,
            planet,
            participant,
            item,
            DiaryTemplateLibrary.FormatNumber(evt.NumberA),
            DiaryText.FormatDate(evt.GameSecond));
    }

    private static IReadOnlyList<string> MergeTags(IReadOnlyList<string> eventTags, IReadOnlyList<string> profileTags)
    {
        var all = new List<string>(eventTags.Count + profileTags.Count);
        for (int i = 0; i < profileTags.Count; i++)
        {
            all.Add(profileTags[i]);
        }

        for (int i = 0; i < eventTags.Count; i++)
        {
            all.Add(eventTags[i]);
        }

        return DiaryEntry.NormalizeList(all, DiaryEntry.MaxTags, DiaryEntry.MaxTagLength);
    }
}