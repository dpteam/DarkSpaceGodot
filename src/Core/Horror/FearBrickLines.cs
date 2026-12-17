using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Horror;

/// <summary>Шаблон реплики или данных для «кирпичного» события.</summary>
public sealed class FearBrickLineTemplate
{
    /// <summary>Вид реплики.</summary>
    public FearBrickLineKind Kind { get; init; }

    /// <summary>Стабильный слаг шаблона.</summary>
    public string Slug { get; init; } = string.Empty;

    /// <summary>Минимальная стадия страха для показа шаблона.</summary>
    public FearLevel MinLevel { get; init; } = FearLevel.Calm;

    /// <summary>Подходит ли шаблон для мягкого/цензурного режима.</summary>
    public bool SoftSafe { get; init; } = true;

    /// <summary>Текст шаблона; поддерживает плейсхолдер <c>{count}</c>.</summary>
    public string Text { get; init; } = string.Empty;
}

/// <summary>
/// Каталог оригинальных шаблонов реплик, субтитров, TTS, дневника, СМИ, реакций и достижений
/// для модуля «Страх и кирпичи».
/// </summary>
/// <remarks>
/// Тексты цензурные и без шок-контента. Отсылка к «Футураме» используется как шутка и
/// лор-крючок (<see cref="FuturamaLoreHook"/>), чужой контент и реплики не копируются.
/// </remarks>
public static class FearBrickLines
{
    /// <summary>Идентификатор первого достижения за «кирпичный» эпизод.</summary>
    public const string AchievementFirstId = "fear_bricks_first";

    /// <summary>Идентификатор достижения за паническую серию.</summary>
    public const string AchievementPanicMasonryId = "fear_bricks_panic_masonry";

    /// <summary>Лор-крючок-шутка с отсылкой к «Футураме» (оригинальная формулировка).</summary>
    public const string FuturamaLoreHook =
        "Отсылка к «Футураме»: в будущем стройматериал — тоже валюта. Шутка и лор-крючок, все тексты оригинальные.";

    private static readonly FearBrickLineTemplate[] Templates = BuildTemplates();

    /// <summary>Все шаблоны в фиксированном порядке.</summary>
    public static IReadOnlyList<FearBrickLineTemplate> All => Templates;

    /// <summary>Возвращает шаблоны указанного вида.</summary>
    /// <param name="kind">Вид реплики.</param>
    public static List<FearBrickLineTemplate> ForKind(FearBrickLineKind kind)
    {
        var result = new List<FearBrickLineTemplate>();
        for (int i = 0; i < Templates.Length; i++)
        {
            if (Templates[i].Kind == kind)
            {
                result.Add(Templates[i]);
            }
        }

        return result;
    }

    /// <summary>Детерминированно выбирает текст шаблона по виду, стадии, режиму и сиду.</summary>
    /// <param name="kind">Вид реплики.</param>
    /// <param name="level">Стадия страха.</param>
    /// <param name="soft">Мягкий/цензурный режим.</param>
    /// <param name="seed">Детерминированный сид.</param>
    public static string PickTemplate(FearBrickLineKind kind, FearLevel level, bool soft, ulong seed)
    {
        var candidates = new List<FearBrickLineTemplate>();
        for (int i = 0; i < Templates.Length; i++)
        {
            FearBrickLineTemplate template = Templates[i];
            if (template.Kind != kind || template.MinLevel > level)
            {
                continue;
            }

            if (soft && !template.SoftSafe)
            {
                continue;
            }

            candidates.Add(template);
        }

        if (candidates.Count == 0)
        {
            for (int i = 0; i < Templates.Length; i++)
            {
                if (Templates[i].Kind == kind)
                {
                    candidates.Add(Templates[i]);
                }
            }
        }

        if (candidates.Count == 0)
        {
            return string.Empty;
        }

        int index = (int)(FearBrickSeeds.Mix(seed) % (ulong)candidates.Count);
        return candidates[index].Text;
    }

    /// <summary>
    /// Собирает полный нарративный пакет события: субтитр, TTS, тост, дневник, СМИ,
    /// реакции питомца/напарника, достижение, звук и визуальный эффект.
    /// </summary>
    /// <param name="level">Стадия страха.</param>
    /// <param name="cause">Причина всплеска.</param>
    /// <param name="soft">Мягкий/цензурный режим.</param>
    /// <param name="seed">Базовый сид тика.</param>
    /// <param name="brickCount">Число кирпичей во всплеске.</param>
    /// <param name="firstEpisode">Первый ли это эпизод игрока.</param>
    /// <param name="panicSeries">Идёт ли паническая серия.</param>
    public static FearBrickNarrative Compose(
        FearLevel level,
        BrickSpawnCause cause,
        bool soft,
        ulong seed,
        int brickCount,
        bool firstEpisode,
        bool panicSeries)
    {
        int safeCount = brickCount < 0 ? 0 : brickCount;
        string countText = safeCount.ToString(CultureInfo.InvariantCulture);
        ulong lineRoot = FearBrickSeeds.ForPurpose(seed, FearBrickSeeds.PurposeLines);

        string subtitle = Resolve(FearBrickLineKind.Subtitle, level, cause, soft, lineRoot, countText, panicSeries);
        string tts = Resolve(FearBrickLineKind.Tts, level, cause, soft, lineRoot, countText, panicSeries);
        string toast = Resolve(FearBrickLineKind.Toast, level, cause, soft, lineRoot, countText, panicSeries);
        string diary = Resolve(FearBrickLineKind.Diary, level, cause, soft, lineRoot, countText, panicSeries);
        string media = Resolve(FearBrickLineKind.Media, level, cause, soft, lineRoot, countText, panicSeries);
        string pet = Resolve(FearBrickLineKind.PetReaction, level, cause, soft, lineRoot, countText, panicSeries);
        string coop = Resolve(FearBrickLineKind.CoopReaction, level, cause, soft, lineRoot, countText, panicSeries);
        string sound = Resolve(FearBrickLineKind.SoundCue, level, cause, soft, lineRoot, countText, panicSeries);
        string visual = Resolve(FearBrickLineKind.VisualCue, level, cause, soft, lineRoot, countText, panicSeries);

        string achievementId = string.Empty;
        string achievementText = string.Empty;
        if (firstEpisode)
        {
            achievementId = AchievementFirstId;
            achievementText = PickTemplate(FearBrickLineKind.Achievement, level, soft, lineRoot ^ 0x51UL);
        }
        else if (panicSeries)
        {
            achievementId = AchievementPanicMasonryId;
            achievementText = PickTemplate(
                FearBrickLineKind.Achievement,
                level,
                soft,
                lineRoot ^ 0xA7UL);
        }

        return new FearBrickNarrative
        {
            Censored = soft,
            Subtitle = subtitle,
            TtsText = tts,
            Toast = toast,
            DiaryEntry = diary,
            MediaHeadline = media,
            PetReaction = pet,
            CoopReaction = coop,
            AchievementId = achievementId,
            AchievementText = achievementText,
            SoundCue = sound,
            VisualCue = visual,
            LoreHook = FuturamaLoreHook,
        };
    }

    private static string Resolve(
        FearBrickLineKind kind,
        FearLevel level,
        BrickSpawnCause cause,
        bool soft,
        ulong lineRoot,
        string countText,
        bool panicSeries)
    {
        ulong kindSeed = FearBrickSeeds.ForPurpose(lineRoot, (ulong)kind + 17UL);
        if (kind == FearBrickLineKind.Subtitle)
        {
            if (panicSeries)
            {
                kindSeed = FearBrickSeeds.ForPurpose(kindSeed, FearBrickSeeds.PurposeBurst);
            }
            else if (cause == BrickSpawnCause.PanicBurst)
            {
                kindSeed = FearBrickSeeds.ForPurpose(kindSeed, FearBrickSeeds.PurposeEpisode);
            }
        }

        string template = PickTemplate(kind, level, soft, kindSeed);
        return template.Replace("{count}", countText, StringComparison.Ordinal);
    }

    private static FearBrickLineTemplate[] BuildTemplates()
    {
        var list = new List<FearBrickLineTemplate>();

        Add(list, FearBrickLineKind.Subtitle, "subtitle_clatter", FearLevel.Terrified, true,
            "Пилот не выдержал: со звоном выпал строительный материал.");
        Add(list, FearBrickLineKind.Subtitle, "subtitle_factory", FearLevel.Terrified, true,
            "Страх достиг критической отметки. Внутренний кирпичный завод запущен.");
        Add(list, FearBrickLineKind.Subtitle, "subtitle_many", FearLevel.Panic, false,
            "В радиусе поражения обнаружены кирпичи. Много кирпичей. Очень много.");
        Add(list, FearBrickLineKind.Subtitle, "subtitle_soft", FearLevel.Terrified, true,
            "Пилот нервно уронил кирпич. Один. Вполне приличный кирпич.");
        Add(list, FearBrickLineKind.Subtitle, "subtitle_series", FearLevel.Panic, true,
            "Серия продолжается: стройматериалы идут потоком.");

        Add(list, FearBrickLineKind.Tts, "tts_breath", FearLevel.Terrified, true,
            "Дыхание сбито. Обнаружен несанкционированный выброс стройматериалов.");
        Add(list, FearBrickLineKind.Tts, "tts_soft", FearLevel.Terrified, true,
            "Пилот слегка нервничает. Рекомендуется подышать и перестать ронять кирпичи.");
        Add(list, FearBrickLineKind.Tts, "tts_count", FearLevel.Panic, true,
            "Количество выпавших кирпичей: {count}.");

        Add(list, FearBrickLineKind.Toast, "toast_count", FearLevel.Terrified, true,
            "Кирпичи: +{count}");
        Add(list, FearBrickLineKind.Toast, "toast_soft", FearLevel.Terrified, true,
            "Стройматериал засчитан: {count} шт.");

        Add(list, FearBrickLineKind.Diary, "diary_source", FearLevel.Terrified, true,
            "Дневник пилота: сегодня я открыл в себе источник стройматериалов. "
            + "Архитектор в шоке, прораб в восторге, кирпичи в наличии.");
        Add(list, FearBrickLineKind.Diary, "diary_futurama", FearLevel.Terrified, true,
            "Дневник пилота: в одной старой фантастической комедии будущее уже наступило. "
            + "У меня оно наступило в виде кирпичей. Шутка, конечно.");
        Add(list, FearBrickLineKind.Diary, "diary_soft", FearLevel.Terrified, true,
            "Дневник пилота: небольшое происшествие со стройматериалом. Считаю, что это художественно.");

        Add(list, FearBrickLineKind.Media, "media_headline", FearLevel.Terrified, true,
            "ЖЁЛТАЯ ПРЕССА: «Пилот открыл месторождение кирпичей прямо на рабочем месте».");
        Add(list, FearBrickLineKind.Media, "media_soft", FearLevel.Terrified, true,
            "Вечерний выпуск: «Строительный бум в кабине: эксперт советует дышать глубже».");
        Add(list, FearBrickLineKind.Media, "media_panic", FearLevel.Panic, true,
            "СРОЧНО: «Каменщик-любитель поставил рекорд по производству кирпичей за смену».");

        Add(list, FearBrickLineKind.PetReaction, "pet_sniff", FearLevel.Terrified, true,
            "Питомец принюхивается: пахнет строительством и лёгкой паникой.");
        Add(list, FearBrickLineKind.PetReaction, "pet_step_back", FearLevel.Panic, true,
            "Питомец обеспокоенно смотрит на кучу кирпичей и тихо пятится.");
        Add(list, FearBrickLineKind.PetReaction, "pet_soft", FearLevel.Terrified, true,
            "Питомец недоумённо склоняет голову: хозяин опять что-то уронил.");

        Add(list, FearBrickLineKind.CoopReaction, "coop_ok", FearLevel.Terrified, true,
            "Напарник: «Ты в порядке? Стройматериалы лучше складывать в трюм».");
        Add(list, FearBrickLineKind.CoopReaction, "coop_cement", FearLevel.Terrified, true,
            "Напарник предлагает скинуться на цемент и забыть этот инцидент.");
        Add(list, FearBrickLineKind.CoopReaction, "coop_panic", FearLevel.Panic, true,
            "Напарник: «Дыши глубже! Кирпичи идут потоком, но мы справимся».");

        Add(list, FearBrickLineKind.Achievement, "ach_first", FearLevel.Terrified, true,
            "Первый кирпич: испугаться до стройматериала — тоже опыт.");
        Add(list, FearBrickLineKind.Achievement, "ach_masonry", FearLevel.Panic, true,
            "Каменщик паники: страх превратил пилота в передвижной склад стройматериалов.");
        Add(list, FearBrickLineKind.Achievement, "ach_soft", FearLevel.Terrified, true,
            "Первое кирпичное происшествие: кирпич засчитан, паника задокументирована.");

        Add(list, FearBrickLineKind.SoundCue, "sfx_drop", FearLevel.Terrified, true,
            "brick_drop_clatter");
        Add(list, FearBrickLineKind.SoundCue, "sfx_burst", FearLevel.Panic, true,
            "brick_burst_clink");

        Add(list, FearBrickLineKind.VisualCue, "vfx_dust", FearLevel.Terrified, true,
            "brick_burst_dust");
        Add(list, FearBrickLineKind.VisualCue, "vfx_puff", FearLevel.Panic, true,
            "brick_puff_small");

        return list.ToArray();
    }

    private static void Add(
        List<FearBrickLineTemplate> list,
        FearBrickLineKind kind,
        string slug,
        FearLevel minLevel,
        bool softSafe,
        string text)
    {
        list.Add(new FearBrickLineTemplate
        {
            Kind = kind,
            Slug = slug,
            MinLevel = minLevel,
            SoftSafe = softSafe,
            Text = text,
        });
    }
}
